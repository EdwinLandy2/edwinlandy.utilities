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

namespace EdwinLandy.Utilities.Encryption;

/// <summary>
/// A readable <see cref="CryptoStream"/> that encrypts data from an underlying unencrypted stream
/// using a stream-compatible <see cref="SymmetricEncryptionCredential"/>.
/// </summary>
public sealed class SymmetricEncryptorStream : CryptoStream
{
    /// <summary>
    /// Initializes a new <see cref="SymmetricEncryptorStream"/>.
    /// </summary>
    /// <param name="unencryptedStream">The source plaintext stream.</param>
    /// <param name="credential">The symmetric encryption credential.</param>
    /// <param name="leaveOpen">Whether to leave <paramref name="unencryptedStream"/> open when disposed.</param>
    public SymmetricEncryptorStream(
        Stream unencryptedStream,
        SymmetricEncryptionCredential credential,
        bool leaveOpen = false)
        : base(
            unencryptedStream ?? throw new ArgumentNullException(nameof(unencryptedStream)),
            (credential ?? throw new ArgumentNullException(nameof(credential))).GetEncryptor(),
            CryptoStreamMode.Read,
            leaveOpen)
    {
    }

    /// <summary>
    /// Copies the encrypted contents of this stream to <paramref name="outStream"/>.
    /// </summary>
    public void Encrypt(Stream outStream, int bufferSize = 81920)
    {
        ArgumentNullException.ThrowIfNull(outStream);
        CopyTo(outStream, bufferSize);
    }

    /// <summary>
    /// Asynchronously copies the encrypted contents of this stream to <paramref name="outStream"/>.
    /// </summary>
    public Task EncryptAsync(Stream outStream, int bufferSize = 81920, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(outStream);
        return CopyToAsync(outStream, bufferSize, cancellationToken);
    }

    /// <summary>
    /// Reads and returns all encrypted bytes from this stream.
    /// </summary>
    public byte[] EncryptToBytes(int bufferSize = 81920)
    {
        using MemoryStream ms = new();
        CopyTo(ms, bufferSize);
        return ms.ToArray();
    }

    /// <summary>
    /// Asynchronously reads and returns all encrypted bytes from this stream.
    /// </summary>
    public async Task<byte[]> EncryptToBytesAsync(int bufferSize = 81920, CancellationToken cancellationToken = default)
    {
        using MemoryStream ms = new();
        await CopyToAsync(ms, bufferSize, cancellationToken).ConfigureAwait(false);
        return ms.ToArray();
    }
}

/// <summary>
/// A readable <see cref="CryptoStream"/> that decrypts data from an underlying encrypted stream
/// using a stream-compatible <see cref="SymmetricEncryptionCredential"/>.
/// </summary>
public sealed class SymmetricDecryptorStream : CryptoStream
{
    /// <summary>
    /// Initializes a new <see cref="SymmetricDecryptorStream"/>.
    /// </summary>
    /// <param name="encryptedStream">The source ciphertext stream.</param>
    /// <param name="credential">The symmetric encryption credential.</param>
    /// <param name="leaveOpen">Whether to leave <paramref name="encryptedStream"/> open when disposed.</param>
    public SymmetricDecryptorStream(
        Stream encryptedStream,
        SymmetricEncryptionCredential credential,
        bool leaveOpen = false)
        : base(
            encryptedStream ?? throw new ArgumentNullException(nameof(encryptedStream)),
            (credential ?? throw new ArgumentNullException(nameof(credential))).GetDecryptor(),
            CryptoStreamMode.Read,
            leaveOpen)
    {
    }

    /// <summary>
    /// Reads and returns all decrypted bytes from this stream.
    /// </summary>
    public byte[] DecryptToBytes()
    {
        using MemoryStream ms = new();
        CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// Asynchronously reads and returns all decrypted bytes from this stream.
    /// </summary>
    public async Task<byte[]> DecryptToBytesAsync(CancellationToken cancellationToken = default)
    {
        using MemoryStream ms = new();
        await CopyToAsync(ms, cancellationToken).ConfigureAwait(false);
        return ms.ToArray();
    }
}

/// <summary>
/// High-level helpers for symmetric encryption and decryption across streams, byte buffers, strings, and envelopes.
/// </summary>
public static class SymmetricEncryption
{
    /// <summary>
    /// Encrypts <paramref name="unencryptedStream"/> into <paramref name="outStream"/> using a stream-compatible credential.
    /// </summary>
    public static void EncryptToStream(Stream unencryptedStream, Stream outStream, SymmetricEncryptionCredential credential)
    {
        ArgumentNullException.ThrowIfNull(outStream);

        using SymmetricEncryptorStream encryptorStream = new(unencryptedStream, credential, leaveOpen: true);
        encryptorStream.CopyTo(outStream);
    }

    /// <summary>
    /// Asynchronously encrypts <paramref name="unencryptedStream"/> into <paramref name="outStream"/>.
    /// </summary>
    public static async Task EncryptToStreamAsync(
        Stream unencryptedStream,
        Stream outStream,
        SymmetricEncryptionCredential credential,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(outStream);

        await using SymmetricEncryptorStream encryptorStream = new(unencryptedStream, credential, leaveOpen: true);
        await encryptorStream.CopyToAsync(outStream, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Encrypts all bytes from <paramref name="unencryptedStream"/> and returns the ciphertext bytes.
    /// </summary>
    public static byte[] GetEncryptedBytes(Stream unencryptedStream, SymmetricEncryptionCredential credential)
    {
        using SymmetricEncryptorStream encryptor = new(unencryptedStream, credential, leaveOpen: true);
        return encryptor.EncryptToBytes();
    }

    /// <summary>
    /// Asynchronously encrypts all bytes from <paramref name="unencryptedStream"/> and returns the ciphertext bytes.
    /// </summary>
    public static async Task<byte[]> GetEncryptedBytesAsync(
        Stream unencryptedStream,
        SymmetricEncryptionCredential credential,
        CancellationToken cancellationToken = default)
    {
        await using SymmetricEncryptorStream encryptor = new(unencryptedStream, credential, leaveOpen: true);
        return await encryptor.EncryptToBytesAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Encrypts a UTF-8 string using a stream-compatible credential.
    /// </summary>
    public static byte[] GetEncryptedBytes(string unencryptedValue, SymmetricEncryptionCredential credential)
    {
        ArgumentNullException.ThrowIfNull(unencryptedValue);
        return GetEncryptedBytes(Encoding.UTF8.GetBytes(unencryptedValue), credential);
    }

    /// <summary>
    /// Encrypts a byte array using a stream-compatible credential.
    /// </summary>
    public static byte[] GetEncryptedBytes(byte[] unencryptedValue, SymmetricEncryptionCredential credential)
    {
        ArgumentNullException.ThrowIfNull(unencryptedValue);
        using MemoryStream inStream = new(unencryptedValue, writable: false);
        return GetEncryptedBytes(inStream, credential);
    }

    /// <summary>
    /// Encrypts plaintext bytes and wraps the ciphertext, IV/nonce, optional authentication tag,
    /// and overt key parameters into a self-describing <see cref="SymmetricEncryptionEnvelope"/>.
    /// Supports both <see cref="EncryptionAlgorithm.Aes256Cbc"/> and <see cref="EncryptionAlgorithm.Aes256Gcm"/>.
    /// </summary>
    public static SymmetricEncryptionEnvelope GetEncryptionEnvelope(
        ReadOnlySpan<byte> unencryptedValue,
        SymmetricEncryptionCredential credential)
    {
        ArgumentNullException.ThrowIfNull(credential);

        SymmetricEncryptionOvertKeyParameters keyParameters = new(
            credential.SecretPassword.Id,
            credential.OvertParameters.Salt,
            credential.OvertParameters.KeyIterations,
            credential.OvertParameters.Algorithm,
            credential.OvertParameters.HashAlgorithm);

        switch (credential.OvertParameters.Algorithm)
        {
            case EncryptionAlgorithm.Aes256Cbc:
                return new SymmetricEncryptionEnvelope
                {
                    EncryptedData = GetEncryptedBytes(unencryptedValue.ToArray(), credential),
                    IV = [.. credential.IV],
                    KeyParameters = keyParameters,
                };

            case EncryptionAlgorithm.Aes256Gcm:
                byte[] key = credential.DeriveKey();
                try
                {
                    byte[] ciphertext = new byte[unencryptedValue.Length];
                    byte[] tag = new byte[AesGcm.TagByteSizes.MaxSize];
                    using AesGcm aesGcm = new(key, AesGcm.TagByteSizes.MaxSize);
                    aesGcm.Encrypt(credential.IV, unencryptedValue, ciphertext, tag);

                    return new SymmetricEncryptionEnvelope
                    {
                        EncryptedData = ciphertext,
                        IV = [.. credential.IV],
                        AuthenticationTag = tag,
                        KeyParameters = keyParameters,
                    };
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(key);
                }

            default:
                throw new NotSupportedException($"Encryption algorithm '{credential.OvertParameters.Algorithm}' is not supported.");
        }
    }

    /// <summary>
    /// Encrypts a UTF-8 string into a self-describing <see cref="SymmetricEncryptionEnvelope"/>.
    /// </summary>
    public static SymmetricEncryptionEnvelope GetEncryptionEnvelope(
        string unencryptedValue,
        SymmetricEncryptionCredential credential)
    {
        ArgumentNullException.ThrowIfNull(unencryptedValue);
        return GetEncryptionEnvelope(Encoding.UTF8.GetBytes(unencryptedValue), credential);
    }

    /// <summary>
    /// Decrypts ciphertext bytes using a stream-compatible credential.
    /// </summary>
    public static byte[] GetDecryptedBytes(byte[] encryptedValue, SymmetricEncryptionCredential credential)
    {
        ArgumentNullException.ThrowIfNull(encryptedValue);

        using MemoryStream encryptedStream = new(encryptedValue, writable: false);
        using SymmetricDecryptorStream decryptor = new(encryptedStream, credential);
        return decryptor.DecryptToBytes();
    }

    /// <summary>
    /// Decrypts a Base64-encoded ciphertext string using a stream-compatible credential.
    /// </summary>
    /// <param name="encryptedValue">The Base64-encoded ciphertext.</param>
    /// <param name="credential">The symmetric encryption credential.</param>
    public static byte[] GetDecryptedBytes(string encryptedValue, SymmetricEncryptionCredential credential)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(encryptedValue);
        return GetDecryptedBytes(Convert.FromBase64String(encryptedValue), credential);
    }

    /// <summary>
    /// Decrypts a <see cref="SymmetricEncryptionEnvelope"/> by resolving its password ID from <paramref name="passwordList"/>.
    /// </summary>
    public static byte[] GetDecryptedBytes(
        SymmetricEncryptionEnvelope envelope,
        IEnumerable<SymmetricEncryptionSecretKeyPassword> passwordList)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(passwordList);

        SymmetricEncryptionCredential credential = new(passwordList, envelope.KeyParameters, envelope.IV);

        switch (envelope.KeyParameters.Algorithm)
        {
            case EncryptionAlgorithm.Aes256Cbc:
                return GetDecryptedBytes(envelope.EncryptedData, credential);

            case EncryptionAlgorithm.Aes256Gcm:
                if (envelope.AuthenticationTag is null || envelope.AuthenticationTag.Length == 0)
                {
                    throw new CryptographicException("AES-GCM envelope is missing its authentication tag.");
                }

                byte[] key = credential.DeriveKey();
                try
                {
                    byte[] plaintext = new byte[envelope.EncryptedData.Length];
                    using AesGcm aesGcm = new(key, envelope.AuthenticationTag.Length);
                    aesGcm.Decrypt(envelope.IV, envelope.EncryptedData, envelope.AuthenticationTag, plaintext);
                    return plaintext;
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(key);
                }

            default:
                throw new NotSupportedException($"Encryption algorithm '{envelope.KeyParameters.Algorithm}' is not supported.");
        }
    }

    /// <summary>
    /// Decrypts ciphertext bytes into a UTF-8 string using a stream-compatible credential.
    /// </summary>
    public static string DecryptToString(byte[] encryptedValue, SymmetricEncryptionCredential credential) =>
        Encoding.UTF8.GetString(GetDecryptedBytes(encryptedValue, credential));

    /// <summary>
    /// Decrypts a <see cref="SymmetricEncryptionEnvelope"/> into a UTF-8 string.
    /// </summary>
    public static string DecryptToString(
        SymmetricEncryptionEnvelope envelope,
        IEnumerable<SymmetricEncryptionSecretKeyPassword> passwordList) =>
        Encoding.UTF8.GetString(GetDecryptedBytes(envelope, passwordList));
}
