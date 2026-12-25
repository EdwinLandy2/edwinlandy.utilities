// Copyright (C) 2014-2026 Edwin Landy
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>.

using System.Security.Cryptography;
using System.Text;
using EdwinLandy.Utilities.Encryption;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Paddings;
using Org.BouncyCastle.Crypto.Parameters;

namespace EdwinLandy.Utilities.Encryption.Tests;

/// <summary>
/// Cross-verifies <see cref="EdwinLandy.Utilities.Encryption"/> against BouncyCastle and validates
/// modern AES-256-GCM AEAD, key rotation, and PRNG behavior.
/// </summary>
[TestClass]
public sealed class EncryptionTesting
{
    [TestMethod]
    public void Test_KeyGeneration_MatchesBouncyCastle_Sha1()
    {
        SymmetricEncryptionSecretKeyPassword secret1 = new("TestPassword", 1, Prng.GetRandomBytes());
        SymmetricEncryptionCredential cred1 = new(
            secret1,
            keyIterations: 1123,
            algorithm: EncryptionAlgorithm.Aes256Cbc,
            hashAlgorithm: HashAlgorithmName.SHA1);
        byte[] derivedKey1 = cred1.DeriveKey();

        Pkcs5S2ParametersGenerator bcKeyDer = new();
        bcKeyDer.Init(secret1.Password, cred1.OvertParameters.Salt, cred1.OvertParameters.KeyIterations);
        KeyParameter bcParam = (KeyParameter)bcKeyDer.GenerateDerivedParameters("AES256", 256);
        byte[] bcKey1 = bcParam.GetKey();

        CollectionAssert.AreEqual(bcKey1, derivedKey1);

        SymmetricEncryptionSecretKeyPassword secret2 = new("TestPassword", 1, Prng.GetRandomBytes());
        SymmetricEncryptionCredential cred2 = new(secret2, cred1.OvertParameters, cred1.IV);
        byte[] derivedKey2 = cred2.DeriveKey();

        CollectionAssert.AreNotEqual(bcKey1, derivedKey2);
    }

    [TestMethod]
    public void Test_KeyGeneration_MatchesBouncyCastle_Sha256()
    {
        SymmetricEncryptionSecretKeyPassword secret = new("ModernPassword", 1, Prng.GetRandomBytes());
        SymmetricEncryptionCredential cred = new(
            secret,
            keyIterations: 2048,
            algorithm: EncryptionAlgorithm.Aes256Gcm,
            hashAlgorithm: HashAlgorithmName.SHA256);
        byte[] derivedKey = cred.DeriveKey();

        Pkcs5S2ParametersGenerator bcKeyDer = new(new Sha256Digest());
        bcKeyDer.Init(secret.Password, cred.OvertParameters.Salt, cred.OvertParameters.KeyIterations);
        KeyParameter bcParam = (KeyParameter)bcKeyDer.GenerateDerivedParameters("AES256", 256);

        CollectionAssert.AreEqual(bcParam.GetKey(), derivedKey);
    }

    [TestMethod]
    public void Test_SymmetricEncryptorDecryptor_Aes256Cbc_MatchesBouncyCastle()
    {
        const string unencryptedString = "This is a test. If I am encrypted and decrypted properly, you will be able to read me.";
        byte[] unencryptedBytes = Encoding.UTF8.GetBytes(unencryptedString);

        SymmetricEncryptionSecretKeyPassword secret = new("TestPassword", 1, Prng.GetRandomBytes());
        SymmetricEncryptionCredential cred = new(
            secret,
            keyIterations: 2000,
            algorithm: EncryptionAlgorithm.Aes256Cbc,
            hashAlgorithm: HashAlgorithmName.SHA256);

        byte[] encryptedBytes;
        using (MemoryStream unencryptedStream = new(unencryptedBytes))
        using (SymmetricEncryptorStream encryptor = new(unencryptedStream, cred))
        {
            encryptedBytes = encryptor.EncryptToBytes();
        }

        // Cross-verify ciphertext byte-for-byte with BouncyCastle AES-256-CBC + PKCS7
        KeyParameter keyParam = new(cred.DeriveKey());
        ParametersWithIV parameters = new(keyParam, cred.IV);
        PaddedBufferedBlockCipher cipher = new(new CbcBlockCipher(new AesEngine()), new Pkcs7Padding());
        cipher.Init(forEncryption: true, parameters);

        byte[] bcEncryptedBytes = new byte[cipher.GetOutputSize(unencryptedBytes.Length)];
        int len = cipher.ProcessBytes(unencryptedBytes, 0, unencryptedBytes.Length, bcEncryptedBytes, 0);
        len += cipher.DoFinal(bcEncryptedBytes, len);

        CollectionAssert.AreEqual(bcEncryptedBytes[..len], encryptedBytes);

        // Decrypt BouncyCastle ciphertext using SymmetricDecryptorStream
        byte[] decryptedBytes;
        using (MemoryStream encryptedStream = new(bcEncryptedBytes[..len]))
        using (SymmetricDecryptorStream decryptor = new(encryptedStream, cred))
        {
            decryptedBytes = decryptor.DecryptToBytes();
        }

        Assert.AreEqual(unencryptedString, Encoding.UTF8.GetString(decryptedBytes));
    }

    [TestMethod]
    public void Test_SymmetricEncryptionEnvelope_Aes256Gcm_SupportsKeyRotationAndDetectsTampering()
    {
        const string plaintext = "Secret message protected with AES-256-GCM authenticated encryption.";
        SymmetricEncryptionSecretKeyPassword passwordV1 = new("PrimaryKey", 1, Prng.GetRandomBytes(32));
        SymmetricEncryptionSecretKeyPassword passwordV2 = new("PrimaryKey", 2, Prng.GetRandomBytes(32));

        SymmetricEncryptionCredential credV1 = new(passwordV1, keyIterations: 10_000, EncryptionAlgorithm.Aes256Gcm);
        SymmetricEncryptionEnvelope envelope = SymmetricEncryption.GetEncryptionEnvelope(plaintext, credV1);

        Assert.IsNotNull(envelope.AuthenticationTag);
        Assert.AreEqual(AesGcm.TagByteSizes.MaxSize, envelope.AuthenticationTag.Length);

        // Decrypt using a rotated password ring containing both v1 and v2
        string decrypted = SymmetricEncryption.DecryptToString(envelope, [passwordV2, passwordV1]);
        Assert.AreEqual(plaintext, decrypted);

        // Tampering with a single ciphertext byte must fail GCM authentication
        byte[] tamperedCiphertext = [.. envelope.EncryptedData];
        tamperedCiphertext[0] ^= 0xFF;
        SymmetricEncryptionEnvelope tamperedEnvelope = new()
        {
            EncryptedData = tamperedCiphertext,
            IV = envelope.IV,
            KeyParameters = envelope.KeyParameters,
            AuthenticationTag = envelope.AuthenticationTag,
        };

        Assert.ThrowsExactly<AuthenticationTagMismatchException>(
            () => SymmetricEncryption.GetDecryptedBytes(tamperedEnvelope, [passwordV1, passwordV2]));
    }

    [TestMethod]
    public void Test_MissingPasswordInList_ThrowsSecretKeyPasswordNotFoundException()
    {
        SymmetricEncryptionSecretKeyPassword passwordV1 = new("AppKey", 1, Prng.GetRandomBytes(32));
        SymmetricEncryptionSecretKeyPassword passwordV2 = new("AppKey", 2, Prng.GetRandomBytes(32));
        SymmetricEncryptionCredential credV1 = new(passwordV1, keyIterations: 1000, EncryptionAlgorithm.Aes256Gcm);
        SymmetricEncryptionEnvelope envelope = SymmetricEncryption.GetEncryptionEnvelope("hello", credV1);

        SecretKeyPasswordNotFoundException ex = Assert.ThrowsExactly<SecretKeyPasswordNotFoundException>(
            () => SymmetricEncryption.GetDecryptedBytes(envelope, [passwordV2]));

        Assert.AreEqual(passwordV1.Id, ex.PasswordId);
    }

    [TestMethod]
    public void Test_Prng_GeneratesExpectedLengthsAndPrintableCharacters()
    {
        byte[] exact = Prng.GetRandomBytes(24);
        Assert.HasCount(24, exact);

        byte[] ranged = Prng.GetRandomBytes(16, 32);
        Assert.IsInRange(16, 32, ranged.Length);

        string base64 = Prng.GetRandomBase64Password(16, 16);
        byte[] decoded = Convert.FromBase64String(base64);
        Assert.HasCount(16, decoded);

        string printable = Prng.GetRandomPrintablePassword(128);
        Assert.AreEqual(128, printable.Length);
        foreach (char c in printable)
        {
            Assert.IsInRange((char)33, (char)126, c);
        }
    }
}
