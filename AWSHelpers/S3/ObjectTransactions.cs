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
using EdwinLandy.Utilities.Encryption;
using EdwinLandy.Utilities.Serialization;

namespace EdwinLandy.Utilities.AWS.S3;

/// <summary>
/// Uploads an object to Amazon S3, optionally performing client-side symmetric encryption.
/// </summary>
public sealed class PutObjectTransaction : S3Transaction<PutObjectRequest, PutObjectResponse>
{
    internal const string OvertKeyParametersMetadataKey = "overtkeyparameters";
    internal const string IvMetadataKey = "iv";
    internal const string AuthTagMetadataKey = "authtag";

    private readonly SymmetricEncryptionCredential? _encryptionCredential;
    private readonly string? _cachingDirectory;

    /// <summary>
    /// Gets the destination S3 bucket name.
    /// </summary>
    public string BucketName { get; }

    /// <summary>
    /// Gets the destination S3 object key.
    /// </summary>
    public string ObjectKey { get; }

    /// <summary>
    /// Gets whether this transaction encrypts the payload prior to upload.
    /// </summary>
    public bool EncryptedTransaction { get; }

    /// <summary>
    /// Gets the source stream to upload.
    /// </summary>
    public Stream RequestStream { get; }

    /// <summary>
    /// Initializes an unencrypted S3 object upload using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public PutObjectTransaction(string bucketName, string objectKey, Stream inputStream, AwsClientConfig config)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);
        ArgumentNullException.ThrowIfNull(inputStream);

        BucketName = bucketName;
        ObjectKey = objectKey;
        RequestStream = inputStream;
        EncryptedTransaction = false;
        Request = new PutObjectRequest { BucketName = bucketName, Key = objectKey };
    }

    /// <summary>
    /// Initializes an unencrypted S3 object upload using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public PutObjectTransaction(string bucketName, string objectKey, Stream inputStream, IAmazonS3 client)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);
        ArgumentNullException.ThrowIfNull(inputStream);

        BucketName = bucketName;
        ObjectKey = objectKey;
        RequestStream = inputStream;
        EncryptedTransaction = false;
        Request = new PutObjectRequest { BucketName = bucketName, Key = objectKey };
    }

    /// <summary>
    /// Initializes an encrypted S3 object upload using an <see cref="AwsClientConfig"/>.
    /// </summary>
    /// <param name="bucketName">The bucket to store the object in.</param>
    /// <param name="objectKey">The object's key.</param>
    /// <param name="unencryptedStream">The plaintext stream to encrypt and upload.</param>
    /// <param name="encryptionCredential">The symmetric encryption credential to use.</param>
    /// <param name="config">AWS client configuration.</param>
    /// <param name="cachingDirectory">
    /// Optional directory for staging large encrypted streams to disk; pass <see langword="null"/> to buffer in memory.
    /// </param>
    public PutObjectTransaction(
        string bucketName,
        string objectKey,
        Stream unencryptedStream,
        SymmetricEncryptionCredential encryptionCredential,
        AwsClientConfig config,
        string? cachingDirectory = null)
        : this(bucketName, objectKey, unencryptedStream, config)
    {
        ArgumentNullException.ThrowIfNull(encryptionCredential);

        EncryptedTransaction = true;
        _encryptionCredential = encryptionCredential;
        _cachingDirectory = cachingDirectory;
        ConfigureEncryptionMetadata(encryptionCredential);
    }

    /// <summary>
    /// Initializes an encrypted S3 object upload using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public PutObjectTransaction(
        string bucketName,
        string objectKey,
        Stream unencryptedStream,
        SymmetricEncryptionCredential encryptionCredential,
        IAmazonS3 client,
        string? cachingDirectory = null)
        : this(bucketName, objectKey, unencryptedStream, client)
    {
        ArgumentNullException.ThrowIfNull(encryptionCredential);

        EncryptedTransaction = true;
        _encryptionCredential = encryptionCredential;
        _cachingDirectory = cachingDirectory;
        ConfigureEncryptionMetadata(encryptionCredential);
    }

    private void ConfigureEncryptionMetadata(SymmetricEncryptionCredential credential)
    {
        Request.ContentType = "application/octet-stream";
        Request.Metadata.Add(
            OvertKeyParametersMetadataKey,
            Json<SymmetricEncryptionOvertKeyParameters>.GetBase64String(credential.OvertParameters));
        Request.Metadata.Add(IvMetadataKey, Convert.ToBase64String(credential.IV));
    }

    /// <inheritdoc />
    public override async Task<PutObjectResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!EncryptedTransaction || _encryptionCredential is null)
        {
            Request.InputStream = RequestStream;
            Response = await Client.PutObjectAsync(Request, cancellationToken).ConfigureAwait(false);
            return Response;
        }

        if (_encryptionCredential.OvertParameters.Algorithm == EncryptionAlgorithm.Aes256Gcm)
        {
            using MemoryStream plaintextBuffer = new();
            await RequestStream.CopyToAsync(plaintextBuffer, cancellationToken).ConfigureAwait(false);

            SymmetricEncryptionEnvelope envelope = SymmetricEncryption.GetEncryptionEnvelope(
                plaintextBuffer.ToArray(),
                _encryptionCredential);

            if (envelope.AuthenticationTag is not null)
            {
                Request.Metadata.Add(AuthTagMetadataKey, Convert.ToBase64String(envelope.AuthenticationTag));
            }

            if (_cachingDirectory is null)
            {
                using MemoryStream cipherStream = new(envelope.EncryptedData, writable: false);
                Request.InputStream = cipherStream;
                Response = await Client.PutObjectAsync(Request, cancellationToken).ConfigureAwait(false);
                return Response;
            }

            return await PutViaTempFileAsync(
                async (fs, ct) => await fs.WriteAsync(envelope.EncryptedData, ct).ConfigureAwait(false),
                cancellationToken).ConfigureAwait(false);
        }

        // Stream-compatible algorithm (AES-256-CBC)
        if (_cachingDirectory is null)
        {
            using MemoryStream ms = new();
            await using (SymmetricEncryptorStream encryptStream = new(RequestStream, _encryptionCredential, leaveOpen: true))
            {
                await encryptStream.CopyToAsync(ms, cancellationToken).ConfigureAwait(false);
            }

            ms.Position = 0;
            Request.InputStream = ms;
            Response = await Client.PutObjectAsync(Request, cancellationToken).ConfigureAwait(false);
            return Response;
        }

        return await PutViaTempFileAsync(
            async (fs, ct) =>
            {
                await using SymmetricEncryptorStream encryptStream = new(RequestStream, _encryptionCredential, leaveOpen: true);
                await encryptStream.CopyToAsync(fs, bufferSize: 81920, ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<PutObjectResponse> PutViaTempFileAsync(
        Func<FileStream, CancellationToken, Task> writeCiphertextAsync,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_cachingDirectory!);
        string tempFullPath = Path.Combine(_cachingDirectory!, Path.GetRandomFileName());

        try
        {
            await using (FileStream fs = new(tempFullPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await writeCiphertextAsync(fs, cancellationToken).ConfigureAwait(false);
            }

            Request.FilePath = tempFullPath;
            Response = await Client.PutObjectAsync(Request, cancellationToken).ConfigureAwait(false);
            return Response;
        }
        finally
        {
            if (File.Exists(tempFullPath))
            {
                File.Delete(tempFullPath);
            }
        }
    }
}

/// <summary>
/// Downloads an object from Amazon S3, optionally performing client-side symmetric decryption.
/// </summary>
public sealed class GetObjectTransaction : S3Transaction<GetObjectRequest, GetObjectResponse>, IAsyncDisposable
{
    private readonly IReadOnlyList<SymmetricEncryptionSecretKeyPassword>? _passwordList;
    private bool _disposed;

    /// <summary>
    /// Gets whether this transaction decrypts the downloaded object stream.
    /// </summary>
    public bool EncryptedTransaction { get; }

    /// <summary>
    /// Gets the readable response stream (decrypted if <see cref="EncryptedTransaction"/> is <see langword="true"/>).
    /// </summary>
    public Stream? ResponseStream { get; private set; }

    /// <summary>
    /// Initializes an unencrypted S3 object download using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public GetObjectTransaction(string bucketName, string objectKey, AwsClientConfig config, string? versionId = null)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);

        EncryptedTransaction = false;
        Request = new GetObjectRequest { BucketName = bucketName, Key = objectKey, VersionId = versionId };
    }

    /// <summary>
    /// Initializes an unencrypted S3 object download using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public GetObjectTransaction(string bucketName, string objectKey, IAmazonS3 client, string? versionId = null)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);

        EncryptedTransaction = false;
        Request = new GetObjectRequest { BucketName = bucketName, Key = objectKey, VersionId = versionId };
    }

    /// <summary>
    /// Initializes an encrypted S3 object download using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public GetObjectTransaction(
        string bucketName,
        string objectKey,
        IEnumerable<SymmetricEncryptionSecretKeyPassword> passwordList,
        AwsClientConfig config,
        string? versionId = null)
        : this(bucketName, objectKey, config, versionId)
    {
        ArgumentNullException.ThrowIfNull(passwordList);

        EncryptedTransaction = true;
        _passwordList = [.. passwordList];
    }

    /// <summary>
    /// Initializes an encrypted S3 object download using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public GetObjectTransaction(
        string bucketName,
        string objectKey,
        IEnumerable<SymmetricEncryptionSecretKeyPassword> passwordList,
        IAmazonS3 client,
        string? versionId = null)
        : this(bucketName, objectKey, client, versionId)
    {
        ArgumentNullException.ThrowIfNull(passwordList);

        EncryptedTransaction = true;
        _passwordList = [.. passwordList];
    }

    /// <inheritdoc />
    public override async Task<GetObjectResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.GetObjectAsync(Request, cancellationToken).ConfigureAwait(false);

        if (!EncryptedTransaction || _passwordList is null)
        {
            ResponseStream = Response.ResponseStream;
            return Response;
        }

        string? overtBase64 = GetMetadataValue(Response.Metadata, PutObjectTransaction.OvertKeyParametersMetadataKey);
        string? ivBase64 = GetMetadataValue(Response.Metadata, PutObjectTransaction.IvMetadataKey);

        if (string.IsNullOrWhiteSpace(overtBase64) || string.IsNullOrWhiteSpace(ivBase64))
        {
            throw new InvalidOperationException("S3 object is missing required encryption metadata ('overtkeyparameters' and/or 'iv').");
        }

        SymmetricEncryptionOvertKeyParameters overtParams =
            Json<SymmetricEncryptionOvertKeyParameters>.FromBase64String(overtBase64);
        byte[] iv = Convert.FromBase64String(ivBase64);

        if (overtParams.Algorithm == EncryptionAlgorithm.Aes256Gcm)
        {
            string? tagBase64 = GetMetadataValue(Response.Metadata, PutObjectTransaction.AuthTagMetadataKey);
            byte[]? tag = string.IsNullOrWhiteSpace(tagBase64) ? null : Convert.FromBase64String(tagBase64);

            using MemoryStream cipherBuffer = new();
            await Response.ResponseStream.CopyToAsync(cipherBuffer, cancellationToken).ConfigureAwait(false);

            SymmetricEncryptionEnvelope envelope = new()
            {
                EncryptedData = cipherBuffer.ToArray(),
                KeyParameters = overtParams,
                IV = iv,
                AuthenticationTag = tag,
            };

            byte[] plaintext = SymmetricEncryption.GetDecryptedBytes(envelope, _passwordList);
            ResponseStream = new MemoryStream(plaintext, writable: false);
            return Response;
        }

        SymmetricEncryptionCredential cred = new(_passwordList, overtParams, iv);
        ResponseStream = new SymmetricDecryptorStream(Response.ResponseStream, cred);
        return Response;
    }

    private static string? GetMetadataValue(MetadataCollection metadata, string key) =>
        metadata[key] ?? metadata[$"x-amz-meta-{key}"];

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                ResponseStream?.Dispose();
                Response?.Dispose();
            }

            _disposed = true;
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            if (ResponseStream is not null)
            {
                await ResponseStream.DisposeAsync().ConfigureAwait(false);
            }

            Response?.Dispose();
            _disposed = true;
        }

        base.Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Deletes an object (or specific object version) from Amazon S3.
/// </summary>
public sealed class DeleteObjectTransaction : S3Transaction<DeleteObjectRequest, DeleteObjectResponse>
{
    /// <summary>
    /// Initializes a new <see cref="DeleteObjectTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public DeleteObjectTransaction(string bucketName, string objectKey, AwsClientConfig config, string? versionId = null)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);

        Request = new DeleteObjectRequest { BucketName = bucketName, Key = objectKey, VersionId = versionId };
    }

    /// <summary>
    /// Initializes a new <see cref="DeleteObjectTransaction"/> using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public DeleteObjectTransaction(string bucketName, string objectKey, IAmazonS3 client, string? versionId = null)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);

        Request = new DeleteObjectRequest { BucketName = bucketName, Key = objectKey, VersionId = versionId };
    }

    /// <inheritdoc />
    public override async Task<DeleteObjectResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.DeleteObjectAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }
}

/// <summary>
/// Lists object versions matching a prefix in a versioned Amazon S3 bucket.
/// </summary>
public sealed class ListVersionsTransaction : S3Transaction<ListVersionsRequest, ListVersionsResponse>
{
    /// <summary>
    /// Initializes a new <see cref="ListVersionsTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public ListVersionsTransaction(string bucketName, string objectKeyPrefix, AwsClientConfig config)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new ListVersionsRequest { BucketName = bucketName, Prefix = objectKeyPrefix };
    }

    /// <summary>
    /// Initializes a new <see cref="ListVersionsTransaction"/> using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public ListVersionsTransaction(string bucketName, string objectKeyPrefix, IAmazonS3 client)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new ListVersionsRequest { BucketName = bucketName, Prefix = objectKeyPrefix };
    }

    /// <inheritdoc />
    public override async Task<ListVersionsResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.ListVersionsAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }
}
