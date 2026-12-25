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
using System.Text.Json.Serialization;

namespace EdwinLandy.Utilities.Encryption;

/// <summary>
/// Holds symmetric encryption key derivation parameters, secret key password, and initialization vector (IV / nonce)
/// to facilitate key creation and password rotation.
/// </summary>
public sealed class SymmetricEncryptionCredential
{
    /// <summary>
    /// Default OWASP-recommended PBKDF2 iteration count for HMAC-SHA256.
    /// </summary>
    public const int DefaultKeyIterations = 600_000;

    /// <summary>
    /// Gets the non-secret key derivation parameters (password ID, salt, iteration count, algorithm, and hash).
    /// </summary>
    public SymmetricEncryptionOvertKeyParameters OvertParameters { get; }

    /// <summary>
    /// Gets the secret password used with PBKDF2 to derive the symmetric encryption key.
    /// </summary>
    public SymmetricEncryptionSecretKeyPassword SecretPassword { get; }

    /// <summary>
    /// Gets the initialization vector (for CBC) or nonce (for GCM).
    /// </summary>
    public byte[] IV { get; }

    /// <summary>
    /// Derives and returns the symmetric encryption key using PBKDF2.
    /// </summary>
    public byte[] DeriveKey() =>
        Rfc2898DeriveBytes.Pbkdf2(
            SecretPassword.Password,
            OvertParameters.Salt,
            OvertParameters.KeyIterations,
            OvertParameters.GetHashAlgorithmName(),
            OvertParameters.KeySize / 8);

    /// <summary>
    /// Initializes a credential by resolving the matching secret password from <paramref name="listOfSecrets"/>.
    /// </summary>
    /// <param name="listOfSecrets">Candidate secret passwords (supporting key rotation).</param>
    /// <param name="overtKeyParameters">The stored non-secret key derivation parameters.</param>
    /// <param name="iv">The initialization vector or nonce.</param>
    public SymmetricEncryptionCredential(
        IEnumerable<SymmetricEncryptionSecretKeyPassword> listOfSecrets,
        SymmetricEncryptionOvertKeyParameters overtKeyParameters,
        byte[] iv)
    {
        ArgumentNullException.ThrowIfNull(listOfSecrets);
        ArgumentNullException.ThrowIfNull(overtKeyParameters);
        ArgumentNullException.ThrowIfNull(iv);

        SymmetricEncryptionSecretKeyPassword password = listOfSecrets.FirstOrDefault(
            p => p.Id.Equals(overtKeyParameters.PasswordId))
            ?? throw new SecretKeyPasswordNotFoundException(overtKeyParameters.PasswordId);

        OvertParameters = overtKeyParameters;
        SecretPassword = password;
        IV = [.. iv];
    }

    /// <summary>
    /// Initializes a credential from a single secret password, overt key parameters, and IV/nonce.
    /// </summary>
    /// <param name="secret">The secret password matching <paramref name="overt"/>.</param>
    /// <param name="overt">The non-secret key derivation parameters.</param>
    /// <param name="iv">The initialization vector or nonce.</param>
    public SymmetricEncryptionCredential(
        SymmetricEncryptionSecretKeyPassword secret,
        SymmetricEncryptionOvertKeyParameters overt,
        byte[] iv)
        : this([secret ?? throw new ArgumentNullException(nameof(secret))], overt, iv)
    {
    }

    /// <summary>
    /// Creates a new set of encryption credentials from a secret password, automatically generating
    /// a cryptographically strong random salt and IV/nonce.
    /// </summary>
    /// <param name="secretPassword">The secret password used to derive the encryption key.</param>
    /// <param name="keyIterations">The PBKDF2 iteration count.</param>
    /// <param name="algorithm">The symmetric encryption algorithm to use.</param>
    /// <param name="hashAlgorithm">The PBKDF2 hash algorithm (defaults to SHA-256).</param>
    public SymmetricEncryptionCredential(
        SymmetricEncryptionSecretKeyPassword secretPassword,
        int keyIterations = DefaultKeyIterations,
        EncryptionAlgorithm algorithm = EncryptionAlgorithm.Aes256Gcm,
        HashAlgorithmName? hashAlgorithm = null)
    {
        ArgumentNullException.ThrowIfNull(secretPassword);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(keyIterations, 0);

        SecretPassword = secretPassword;
        OvertParameters = new SymmetricEncryptionOvertKeyParameters(
            secretPassword.Id,
            Prng.GetRandomBytes(),
            keyIterations,
            algorithm,
            (hashAlgorithm ?? HashAlgorithmName.SHA256).Name!);

        IV = Prng.GetRandomBytes(OvertParameters.IvSize);
    }

    /// <summary>
    /// Creates an <see cref="ICryptoTransform"/> encryptor for stream-based algorithms (such as <see cref="EncryptionAlgorithm.Aes256Cbc"/>).
    /// </summary>
    public ICryptoTransform GetEncryptor() => CreateTransform(encrypt: true);

    /// <summary>
    /// Creates an <see cref="ICryptoTransform"/> decryptor for stream-based algorithms (such as <see cref="EncryptionAlgorithm.Aes256Cbc"/>).
    /// </summary>
    public ICryptoTransform GetDecryptor() => CreateTransform(encrypt: false);

    private ICryptoTransform CreateTransform(bool encrypt)
    {
        switch (OvertParameters.Algorithm)
        {
            case EncryptionAlgorithm.Aes256Cbc:
                using (Aes aes = Aes.Create())
                {
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.KeySize = OvertParameters.KeySize;
                    aes.Key = DeriveKey();
                    aes.IV = IV;
                    return encrypt ? aes.CreateEncryptor() : aes.CreateDecryptor();
                }

            case EncryptionAlgorithm.Aes256Gcm:
                throw new NotSupportedException(
                    $"{nameof(EncryptionAlgorithm.Aes256Gcm)} is an authenticated block algorithm and does not expose an {nameof(ICryptoTransform)}. " +
                    $"Use {nameof(SymmetricEncryption)}.{nameof(SymmetricEncryption.GetEncryptionEnvelope)} and {nameof(SymmetricEncryption)}.{nameof(SymmetricEncryption.GetDecryptedBytes)} instead.");

            default:
                throw new NotSupportedException($"Encryption algorithm '{OvertParameters.Algorithm}' is not supported.");
        }
    }
}

/// <summary>
/// Represents a versioned secret password used for symmetric key derivation.
/// </summary>
public sealed class SymmetricEncryptionSecretKeyPassword
{
    /// <summary>
    /// Gets the unique name and version identifier for this secret password.
    /// </summary>
    public SymmetricEncryptionSecretKeyPasswordId Id { get; }

    /// <summary>
    /// Gets the raw secret password bytes.
    /// </summary>
    public byte[] Password
    {
        get;
        private set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Length == 0)
            {
                throw new ArgumentException("Secret password cannot be empty.", nameof(value));
            }

            field = value;
        }
    }

    /// <summary>
    /// Initializes a new secret key password with the specified name, version, and raw password bytes.
    /// </summary>
    /// <param name="passwordName">The logical name of the password.</param>
    /// <param name="passwordVersion">The rotation version number.</param>
    /// <param name="password">The secret password bytes.</param>
    public SymmetricEncryptionSecretKeyPassword(string passwordName, int passwordVersion, byte[] password)
        : this(new SymmetricEncryptionSecretKeyPasswordId(passwordName, passwordVersion), password)
    {
    }

    /// <summary>
    /// Initializes a new secret key password with the specified identifier and raw password bytes.
    /// </summary>
    /// <param name="id">The password identifier.</param>
    /// <param name="password">The secret password bytes.</param>
    public SymmetricEncryptionSecretKeyPassword(SymmetricEncryptionSecretKeyPasswordId id, byte[] password)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
        Password = [.. password ?? throw new ArgumentNullException(nameof(password))];
    }

    /// <summary>
    /// Returns the Base64 representation of the secret password bytes.
    /// </summary>
    public string GetBase64Password() => Convert.ToBase64String(Password);

    /// <summary>
    /// Overwrites the in-memory password byte buffer with zeros.
    /// </summary>
    public void Clear() => CryptographicOperations.ZeroMemory(Password);
}

/// <summary>
/// Uniquely identifies a secret key password by logical name and rotation version.
/// </summary>
public sealed record SymmetricEncryptionSecretKeyPasswordId : IComparable<SymmetricEncryptionSecretKeyPasswordId>
{
    /// <summary>
    /// Gets the logical name of the password.
    /// </summary>
    public string Name
    {
        get;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            field = value;
        }
    }

    /// <summary>
    /// Gets the version number of the password.
    /// </summary>
    public int Version { get; init; }

    /// <summary>
    /// Initializes a new <see cref="SymmetricEncryptionSecretKeyPasswordId"/>.
    /// </summary>
    /// <param name="name">The logical password name.</param>
    /// <param name="version">The password version number.</param>
    [JsonConstructor]
    public SymmetricEncryptionSecretKeyPasswordId(string name, int version)
    {
        Name = name;
        Version = version;
    }

    /// <inheritdoc />
    public override string ToString() => $"{Name},{Version}";

    /// <inheritdoc />
    public int CompareTo(SymmetricEncryptionSecretKeyPasswordId? other)
    {
        if (other is null)
        {
            return 1;
        }

        int nameComparison = string.Compare(Name, other.Name, StringComparison.Ordinal);
        return nameComparison != 0 ? nameComparison : Version.CompareTo(other.Version);
    }
}

/// <summary>
/// Non-secret key derivation parameters stored alongside encrypted payloads so ciphertext can be decrypted
/// after key rotation.
/// </summary>
public sealed class SymmetricEncryptionOvertKeyParameters
{
    /// <summary>
    /// Gets the identifier of the secret password used to derive the key.
    /// </summary>
    public SymmetricEncryptionSecretKeyPasswordId PasswordId { get; }

    /// <summary>
    /// Gets the random salt used during key derivation.
    /// </summary>
    public byte[] Salt { get; }

    /// <summary>
    /// Gets the PBKDF2 iteration count.
    /// </summary>
    public int KeyIterations { get; }

    /// <summary>
    /// Gets the symmetric encryption algorithm.
    /// </summary>
    public EncryptionAlgorithm Algorithm { get; }

    /// <summary>
    /// Gets the PBKDF2 hash algorithm name (for example, <c>SHA256</c>, <c>SHA512</c>, or <c>SHA1</c>).
    /// </summary>
    public string HashAlgorithm { get; }

    /// <summary>
    /// Gets the symmetric key size in bits for <see cref="Algorithm"/>.
    /// </summary>
    [JsonIgnore]
    public int KeySize => Algorithm switch
    {
        EncryptionAlgorithm.Aes256Cbc => 256,
        EncryptionAlgorithm.Aes256Gcm => 256,
        _ => throw new NotSupportedException($"Encryption algorithm '{Algorithm}' is not supported."),
    };

    /// <summary>
    /// Gets the required IV or nonce size in bytes for <see cref="Algorithm"/>.
    /// </summary>
    [JsonIgnore]
    public int IvSize => Algorithm switch
    {
        EncryptionAlgorithm.Aes256Cbc => 16,
        EncryptionAlgorithm.Aes256Gcm => AesGcm.NonceByteSizes.MaxSize,
        _ => throw new NotSupportedException($"Encryption algorithm '{Algorithm}' is not supported."),
    };

    /// <summary>
    /// Initializes a new instance of <see cref="SymmetricEncryptionOvertKeyParameters"/>.
    /// </summary>
    /// <param name="passwordId">The secret password identifier.</param>
    /// <param name="salt">The key derivation salt.</param>
    /// <param name="keyIterations">The PBKDF2 iteration count.</param>
    /// <param name="algorithm">The symmetric encryption algorithm.</param>
    /// <param name="hashAlgorithm">The PBKDF2 hash algorithm name (defaults to <c>SHA256</c>).</param>
    [JsonConstructor]
    public SymmetricEncryptionOvertKeyParameters(
        SymmetricEncryptionSecretKeyPasswordId passwordId,
        byte[] salt,
        int keyIterations,
        EncryptionAlgorithm algorithm = EncryptionAlgorithm.Aes256Gcm,
        string? hashAlgorithm = null)
    {
        ArgumentNullException.ThrowIfNull(passwordId);
        ArgumentNullException.ThrowIfNull(salt);
        if (salt.Length == 0)
        {
            throw new ArgumentException("Salt cannot be empty.", nameof(salt));
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(keyIterations, 0);

        PasswordId = passwordId;
        Salt = [.. salt];
        KeyIterations = keyIterations;
        Algorithm = algorithm;
        HashAlgorithm = string.IsNullOrWhiteSpace(hashAlgorithm) ? HashAlgorithmName.SHA256.Name! : hashAlgorithm;
    }

    /// <summary>
    /// Resolves <see cref="HashAlgorithm"/> to a <see cref="HashAlgorithmName"/>.
    /// </summary>
    public HashAlgorithmName GetHashAlgorithmName() => HashAlgorithmName.FromOid(
        HashAlgorithm.ToUpperInvariant() switch
        {
            "SHA1" => "1.3.14.3.2.26",
            "SHA256" => "2.16.840.1.101.3.4.2.1",
            "SHA384" => "2.16.840.1.101.3.4.2.2",
            "SHA512" => "2.16.840.1.101.3.4.2.3",
            _ => throw new NotSupportedException($"Hash algorithm '{HashAlgorithm}' is not supported."),
        });
}
