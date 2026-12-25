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

namespace EdwinLandy.Utilities.AWS.S3;

/// <summary>
/// Creates an Amazon S3 bucket.
/// </summary>
public sealed class PutBucketTransaction : S3Transaction<PutBucketRequest, PutBucketResponse>
{
    /// <summary>
    /// Initializes a new <see cref="PutBucketTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public PutBucketTransaction(string bucketName, AwsClientConfig config)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new PutBucketRequest { BucketName = bucketName };
    }

    /// <summary>
    /// Initializes a new <see cref="PutBucketTransaction"/> using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public PutBucketTransaction(string bucketName, IAmazonS3 client)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new PutBucketRequest { BucketName = bucketName };
    }

    /// <inheritdoc />
    public override async Task<PutBucketResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.PutBucketAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }
}

/// <summary>
/// Lists objects in an Amazon S3 bucket using ListObjectsV2.
/// </summary>
public sealed class ListObjectsTransaction : S3Transaction<ListObjectsV2Request, ListObjectsV2Response>
{
    /// <summary>
    /// Gets the S3 objects returned by the most recent execution, or an empty list if none.
    /// </summary>
    public IReadOnlyList<S3Object> ReturnedObjects => Response?.S3Objects ?? [];

    /// <summary>
    /// Initializes a new <see cref="ListObjectsTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public ListObjectsTransaction(string bucketName, AwsClientConfig config, string? prefix = null)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new ListObjectsV2Request { BucketName = bucketName, Prefix = prefix };
    }

    /// <summary>
    /// Initializes a new <see cref="ListObjectsTransaction"/> using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public ListObjectsTransaction(string bucketName, IAmazonS3 client, string? prefix = null)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new ListObjectsV2Request { BucketName = bucketName, Prefix = prefix };
    }

    /// <inheritdoc />
    public override async Task<ListObjectsV2Response> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.ListObjectsV2Async(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }
}

/// <summary>
/// Updates the versioning configuration of an Amazon S3 bucket.
/// </summary>
public sealed class PutBucketVersioningTransaction : S3Transaction<PutBucketVersioningRequest, PutBucketVersioningResponse>
{
    /// <summary>
    /// Initializes a new <see cref="PutBucketVersioningTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public PutBucketVersioningTransaction(string bucketName, VersionStatus versioningStatus, AwsClientConfig config)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentNullException.ThrowIfNull(versioningStatus);
        Request = CreateRequest(bucketName, versioningStatus);
    }

    /// <summary>
    /// Initializes a new <see cref="PutBucketVersioningTransaction"/> using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public PutBucketVersioningTransaction(string bucketName, VersionStatus versioningStatus, IAmazonS3 client)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentNullException.ThrowIfNull(versioningStatus);
        Request = CreateRequest(bucketName, versioningStatus);
    }

    /// <inheritdoc />
    public override async Task<PutBucketVersioningResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.PutBucketVersioningAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }

    private static PutBucketVersioningRequest CreateRequest(string bucketName, VersionStatus versioningStatus) =>
        new()
        {
            BucketName = bucketName,
            VersioningConfig = new S3BucketVersioningConfig { Status = versioningStatus },
        };
}

/// <summary>
/// Retrieves the versioning configuration of an Amazon S3 bucket.
/// </summary>
public sealed class GetBucketVersioningTransaction : S3Transaction<GetBucketVersioningRequest, GetBucketVersioningResponse>
{
    /// <summary>
    /// Initializes a new <see cref="GetBucketVersioningTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public GetBucketVersioningTransaction(string bucketName, AwsClientConfig config)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new GetBucketVersioningRequest { BucketName = bucketName };
    }

    /// <summary>
    /// Initializes a new <see cref="GetBucketVersioningTransaction"/> using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public GetBucketVersioningTransaction(string bucketName, IAmazonS3 client)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new GetBucketVersioningRequest { BucketName = bucketName };
    }

    /// <inheritdoc />
    public override async Task<GetBucketVersioningResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.GetBucketVersioningAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }
}

/// <summary>
/// Deletes an Amazon S3 bucket.
/// </summary>
public sealed class DeleteBucketTransaction : S3Transaction<DeleteBucketRequest, DeleteBucketResponse>
{
    /// <summary>
    /// Initializes a new <see cref="DeleteBucketTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public DeleteBucketTransaction(string bucketName, AwsClientConfig config)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new DeleteBucketRequest { BucketName = bucketName };
    }

    /// <summary>
    /// Initializes a new <see cref="DeleteBucketTransaction"/> using an injected <see cref="IAmazonS3"/> client.
    /// </summary>
    public DeleteBucketTransaction(string bucketName, IAmazonS3 client)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        Request = new DeleteBucketRequest { BucketName = bucketName };
    }

    /// <inheritdoc />
    public override async Task<DeleteBucketResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.DeleteBucketAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }
}
