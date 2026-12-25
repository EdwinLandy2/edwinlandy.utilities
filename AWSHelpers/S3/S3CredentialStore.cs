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

using Amazon.S3;
using Amazon.S3.Model;
using EdwinLandy.Utilities.CredentialManagement;
using EdwinLandy.Utilities.Encryption;
using EdwinLandy.Utilities.Serialization;

namespace EdwinLandy.Utilities.AWS.S3;

/// <summary>
/// Amazon S3-backed <see cref="ICredentialStore{T}"/> that stores client-side encrypted, versioned credentials
/// in a versioned S3 bucket.
/// </summary>
/// <typeparam name="T">The credential type managed by this store.</typeparam>
public sealed class S3CredentialStore<T> : ICredentialStore<T>, IDisposable
    where T : Credential
{
    private readonly IAmazonS3 _s3Client;
    private readonly bool _ownsClient;
    private readonly SymmetricEncryptionCredential _encryptionCredential;
    private readonly IReadOnlyList<SymmetricEncryptionSecretKeyPassword> _passwordList;
    private bool _disposed;

    /// <summary>
    /// Gets the name of the S3 bucket used to store credentials.
    /// </summary>
    public string BucketName { get; }

    /// <summary>
    /// Gets whether the backing S3 bucket currently exists and is accessible.
    /// </summary>
    public bool BucketExists { get; private set; }

    private S3CredentialStore(
        string bucketName,
        IReadOnlyList<SymmetricEncryptionSecretKeyPassword> passwordList,
        SymmetricEncryptionCredential encryptionCredential,
        IAmazonS3 s3Client,
        bool ownsClient)
    {
        BucketName = bucketName;
        _passwordList = passwordList;
        _encryptionCredential = encryptionCredential;
        _s3Client = s3Client;
        _ownsClient = ownsClient;
    }

    /// <summary>
    /// Creates and initializes an <see cref="S3CredentialStore{T}"/> using an <see cref="AwsClientConfig"/>,
    /// validating that the bucket (if present) has S3 versioning enabled.
    /// </summary>
    public static Task<S3CredentialStore<T>> CreateAsync(
        string bucketName,
        IEnumerable<SymmetricEncryptionSecretKeyPassword> passwordList,
        SymmetricEncryptionCredential latestCredential,
        AwsClientConfig clientConfig,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(clientConfig);
        AmazonS3Client client = new(clientConfig.Credential.GetAwsCredentials(), clientConfig.Region);
        return CreateInternalAsync(bucketName, passwordList, latestCredential, client, ownsClient: true, cancellationToken);
    }

    /// <summary>
    /// Creates and initializes an <see cref="S3CredentialStore{T}"/> using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public static Task<S3CredentialStore<T>> CreateAsync(
        string bucketName,
        IEnumerable<SymmetricEncryptionSecretKeyPassword> passwordList,
        SymmetricEncryptionCredential latestCredential,
        IAmazonS3 s3Client,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(s3Client);
        return CreateInternalAsync(bucketName, passwordList, latestCredential, s3Client, ownsClient: false, cancellationToken);
    }

    private static async Task<S3CredentialStore<T>> CreateInternalAsync(
        string bucketName,
        IEnumerable<SymmetricEncryptionSecretKeyPassword> passwordList,
        SymmetricEncryptionCredential latestCredential,
        IAmazonS3 s3Client,
        bool ownsClient,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentNullException.ThrowIfNull(passwordList);
        ArgumentNullException.ThrowIfNull(latestCredential);

        S3CredentialStore<T> store = new(bucketName, [.. passwordList], latestCredential, s3Client, ownsClient);

        try
        {
            await store.VerifyBucketAsync(cancellationToken).ConfigureAwait(false);
            return store;
        }
        catch
        {
            store.Dispose();
            throw;
        }
    }

    private async Task VerifyBucketAsync(CancellationToken cancellationToken)
    {
        using GetBucketVersioningTransaction bucketVerTrans = new(BucketName, _s3Client);
        try
        {
            GetBucketVersioningResponse response = await bucketVerTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            BucketExists = true;

            if (response.VersioningConfig?.Status != VersionStatus.Enabled)
            {
                throw new S3CredentialStoreException(
                    "S3CredentialStore requires the S3 bucket to have versioning enabled.",
                    S3CredentialStoreExceptionReason.S3BucketVersioningNotEnabled);
            }
        }
        catch (AmazonS3Exception s3Ex) when (s3Ex.ErrorCode == "NoSuchBucket")
        {
            BucketExists = false;
        }
        catch (AmazonS3Exception s3Ex) when (s3Ex.ErrorCode == "AccessDenied")
        {
            throw new S3CredentialStoreException(
                "Access denied when inspecting S3 credential store bucket.",
                S3CredentialStoreExceptionReason.S3BucketAccessDenied,
                s3Ex);
        }
    }

    /// <summary>
    /// Creates the configured S3 bucket and enables S3 versioning on it.
    /// </summary>
    public async Task CreateBucketAsync(CancellationToken cancellationToken = default)
    {
        if (BucketExists)
        {
            throw new S3CredentialStoreException(
                "Bucket already exists.",
                S3CredentialStoreExceptionReason.S3BucketAlreadyExists);
        }

        using PutBucketTransaction putBucketTrans = new(BucketName, _s3Client);
        using PutBucketVersioningTransaction putVersioningTrans = new(BucketName, VersionStatus.Enabled, _s3Client);

        try
        {
            await putBucketTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            BucketExists = true;
            await putVersioningTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonS3Exception s3Ex) when (s3Ex.ErrorCode is "BucketAlreadyExists" or "BucketAlreadyOwnedByYou")
        {
            throw new S3CredentialStoreException(
                "Cannot create bucket because it already exists.",
                S3CredentialStoreExceptionReason.S3BucketAlreadyExists,
                s3Ex);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListCredentialNamesAsync(CancellationToken cancellationToken = default)
    {
        string prefix = GetTypePrefix();
        HashSet<string> names = new(StringComparer.Ordinal);

        using ListObjectsTransaction listTrans = new(BucketName, _s3Client, prefix);
        ListObjectsV2Response response;
        do
        {
            response = await listTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            foreach (S3Object obj in response.S3Objects ?? [])
            {
                if (obj.Key.StartsWith(prefix, StringComparison.Ordinal) && obj.Key.Length > prefix.Length)
                {
                    names.Add(obj.Key[prefix.Length..]);
                }
            }

            listTrans.Request.ContinuationToken = response.NextContinuationToken;
        }
        while (response.IsTruncated == true);

        return [.. names];
    }

    /// <inheritdoc />
    public async Task<StoredCredential<T>> ReadLatestFromStoreAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await using GetObjectTransaction getTrans = new(BucketName, GetObjectKey(name), _passwordList, _s3Client);

        GetObjectResponse response;
        try
        {
            response = await getTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonS3Exception amazonEx) when (amazonEx.ErrorCode == "NoSuchKey")
        {
            throw new CredentialNotStoredException(name, typeof(T));
        }

        T credential = await Json<T>.FromStreamAsync(getTrans.ResponseStream!, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset lastStored = response.LastModified is DateTime lastModified
            ? new DateTimeOffset(lastModified.ToUniversalTime(), TimeSpan.Zero)
            : DateTimeOffset.UtcNow;

        return new StoredCredential<T>(credential, lastStored);
    }

    /// <inheritdoc />
    public async Task<StoredCredential<T>> ReadVersionFromStoreAsync(
        string name,
        int version,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);

        IReadOnlyList<StoredCredential<T>> versions = await ReadVersionsFromStoreAsync(name, cancellationToken).ConfigureAwait(false);
        return versions.FirstOrDefault(v => v.Credential.Version == version)
            ?? throw new CredentialNotStoredException(name, typeof(T), version);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoredCredential<T>>> ReadVersionsFromStoreAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        string expectedKey = GetObjectKey(name);
        List<S3ObjectVersion> versions = await ListAllVersionsAsync(expectedKey, name, cancellationToken).ConfigureAwait(false);
        List<StoredCredential<T>> results = [];

        foreach (S3ObjectVersion version in versions)
        {
            if (version.IsDeleteMarker == true || !string.Equals(version.Key, expectedKey, StringComparison.Ordinal))
            {
                continue;
            }

            await using GetObjectTransaction getTrans = new(BucketName, version.Key, _passwordList, _s3Client, version.VersionId);
            GetObjectResponse response = await getTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);

            T credential = await Json<T>.FromStreamAsync(getTrans.ResponseStream!, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (string.Equals(credential.Name, name, StringComparison.Ordinal))
            {
                DateTimeOffset lastStored = response.LastModified is DateTime lastModified
                    ? new DateTimeOffset(lastModified.ToUniversalTime(), TimeSpan.Zero)
                    : DateTimeOffset.UtcNow;
                results.Add(new StoredCredential<T>(credential, lastStored));
            }
        }

        if (results.Count == 0)
        {
            throw new CredentialNotStoredException(name, typeof(T));
        }

        return results;
    }

    /// <inheritdoc />
    public async Task RemoveCredentialAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        string expectedKey = GetObjectKey(name);
        List<S3ObjectVersion> versions = await ListAllVersionsAsync(expectedKey, name, cancellationToken).ConfigureAwait(false);

        foreach (S3ObjectVersion version in versions)
        {
            if (string.Equals(version.Key, expectedKey, StringComparison.Ordinal))
            {
                using DeleteObjectTransaction deleteTrans = new(BucketName, expectedKey, _s3Client, version.VersionId);
                await deleteTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc />
    public async Task StoreCredentialAsync(T credential, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(credential);

        using MemoryStream unencryptedStream = new();
        await Json<T>.ToStreamAsync(credential, unencryptedStream, cancellationToken: cancellationToken).ConfigureAwait(false);

        using PutObjectTransaction putTrans = new(
            BucketName,
            GetObjectKey(credential.Name),
            unencryptedStream,
            _encryptionCredential,
            _s3Client);

        putTrans.Request.Metadata.Add("version", credential.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await putTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<S3ObjectVersion>> ListAllVersionsAsync(
        string objectKeyPrefix,
        string credentialName,
        CancellationToken cancellationToken)
    {
        List<S3ObjectVersion> versions = [];
        using ListVersionsTransaction listVerTrans = new(BucketName, objectKeyPrefix, _s3Client);

        ListVersionsResponse response;
        do
        {
            try
            {
                response = await listVerTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (AmazonS3Exception amazonEx) when (amazonEx.ErrorCode == "NoSuchKey")
            {
                throw new CredentialNotStoredException(credentialName, typeof(T));
            }

            if (response.Versions is not null)
            {
                versions.AddRange(response.Versions);
            }

            listVerTrans.Request.KeyMarker = response.NextKeyMarker;
            listVerTrans.Request.VersionIdMarker = response.NextVersionIdMarker;
        }
        while (response.IsTruncated == true);

        return versions;
    }

    private static string GetTypePrefix() => $"{typeof(T).Name}/";

    private static string GetObjectKey(string credentialName) => $"{GetTypePrefix()}{credentialName}";

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_ownsClient)
        {
            _s3Client.Dispose();
        }

        _disposed = true;
    }
}

/// <summary>
/// Categorizes failure reasons thrown by <see cref="S3CredentialStore{T}"/>.
/// </summary>
public enum S3CredentialStoreExceptionReason
{
    /// <summary>The target S3 bucket does not exist.</summary>
    S3BucketDoesNotExist,

    /// <summary>The target S3 bucket already exists.</summary>
    S3BucketAlreadyExists,

    /// <summary>The target S3 bucket does not have versioning enabled.</summary>
    S3BucketVersioningNotEnabled,

    /// <summary>The configured AWS credentials lack permission to access the bucket.</summary>
    S3BucketAccessDenied,
}

/// <summary>
/// Exception thrown by <see cref="S3CredentialStore{T}"/> for bucket configuration or access errors.
/// </summary>
public sealed class S3CredentialStoreException : Exception
{
    /// <summary>
    /// Gets the structured reason for the S3 credential store error.
    /// </summary>
    public S3CredentialStoreExceptionReason Reason { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="S3CredentialStoreException"/>.
    /// </summary>
    public S3CredentialStoreException(
        string message,
        S3CredentialStoreExceptionReason reason,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Reason = reason;
    }
}
