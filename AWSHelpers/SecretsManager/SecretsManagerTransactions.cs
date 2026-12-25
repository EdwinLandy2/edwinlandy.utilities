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

using Amazon.Runtime;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;

namespace EdwinLandy.Utilities.AWS.SecretsManager;

/// <summary>
/// Base class for AWS Secrets Manager transactions.
/// </summary>
public abstract class SecretsManagerTransaction<TRequest, TResponse>
    : AwsTransaction<TRequest, TResponse, IAmazonSecretsManager>
    where TRequest : AmazonWebServiceRequest
    where TResponse : AmazonWebServiceResponse
{
    /// <summary>
    /// Initializes a Secrets Manager transaction creating its own <see cref="AmazonSecretsManagerClient"/>.
    /// </summary>
    protected SecretsManagerTransaction(AwsClientConfig config)
        : base(
            new AmazonSecretsManagerClient(
                (config ?? throw new ArgumentNullException(nameof(config))).Credential.GetAwsCredentials(),
                config.Region),
            ownsClient: true)
    {
    }

    /// <summary>
    /// Initializes a Secrets Manager transaction using a caller-supplied <see cref="IAmazonSecretsManager"/> client.
    /// </summary>
    protected SecretsManagerTransaction(IAmazonSecretsManager client)
        : base(client, ownsClient: false)
    {
    }
}

/// <summary>
/// Retrieves the value of a secret from AWS Secrets Manager.
/// </summary>
public sealed class GetSecretValueTransaction : SecretsManagerTransaction<GetSecretValueRequest, GetSecretValueResponse>
{
    /// <summary>
    /// Initializes a new <see cref="GetSecretValueTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public GetSecretValueTransaction(
        string secretId,
        AwsClientConfig config,
        string? versionId = null,
        string? versionStage = null)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretId);
        Request = CreateRequest(secretId, versionId, versionStage);
    }

    /// <summary>
    /// Initializes a new <see cref="GetSecretValueTransaction"/> using an injected <see cref="IAmazonSecretsManager"/> client.
    /// </summary>
    public GetSecretValueTransaction(
        string secretId,
        IAmazonSecretsManager client,
        string? versionId = null,
        string? versionStage = null)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretId);
        Request = CreateRequest(secretId, versionId, versionStage);
    }

    /// <inheritdoc />
    public override async Task<GetSecretValueResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.GetSecretValueAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }

    private static GetSecretValueRequest CreateRequest(string secretId, string? versionId, string? versionStage) =>
        new()
        {
            SecretId = secretId,
            VersionId = versionId,
            VersionStage = versionStage,
        };
}

/// <summary>
/// Creates a new secret in AWS Secrets Manager.
/// </summary>
public sealed class CreateSecretTransaction : SecretsManagerTransaction<CreateSecretRequest, CreateSecretResponse>
{
    /// <summary>
    /// Initializes a new <see cref="CreateSecretTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public CreateSecretTransaction(
        string name,
        string secretString,
        AwsClientConfig config,
        string? kmsKeyId = null)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(secretString);
        Request = CreateRequest(name, secretString, kmsKeyId);
    }

    /// <summary>
    /// Initializes a new <see cref="CreateSecretTransaction"/> using an injected <see cref="IAmazonSecretsManager"/> client.
    /// </summary>
    public CreateSecretTransaction(
        string name,
        string secretString,
        IAmazonSecretsManager client,
        string? kmsKeyId = null)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(secretString);
        Request = CreateRequest(name, secretString, kmsKeyId);
    }

    /// <inheritdoc />
    public override async Task<CreateSecretResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.CreateSecretAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }

    private static CreateSecretRequest CreateRequest(string name, string secretString, string? kmsKeyId) =>
        new()
        {
            Name = name,
            SecretString = secretString,
            KmsKeyId = kmsKeyId,
        };
}

/// <summary>
/// Stores a new version value for an existing secret in AWS Secrets Manager.
/// </summary>
public sealed class PutSecretValueTransaction : SecretsManagerTransaction<PutSecretValueRequest, PutSecretValueResponse>
{
    /// <summary>
    /// Initializes a new <see cref="PutSecretValueTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public PutSecretValueTransaction(string secretId, string secretString, AwsClientConfig config)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretId);
        ArgumentNullException.ThrowIfNull(secretString);
        Request = new PutSecretValueRequest { SecretId = secretId, SecretString = secretString };
    }

    /// <summary>
    /// Initializes a new <see cref="PutSecretValueTransaction"/> using an injected <see cref="IAmazonSecretsManager"/> client.
    /// </summary>
    public PutSecretValueTransaction(string secretId, string secretString, IAmazonSecretsManager client)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretId);
        ArgumentNullException.ThrowIfNull(secretString);
        Request = new PutSecretValueRequest { SecretId = secretId, SecretString = secretString };
    }

    /// <inheritdoc />
    public override async Task<PutSecretValueResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.PutSecretValueAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }
}

/// <summary>
/// Deletes a secret from AWS Secrets Manager.
/// </summary>
public sealed class DeleteSecretTransaction : SecretsManagerTransaction<DeleteSecretRequest, DeleteSecretResponse>
{
    /// <summary>
    /// Initializes a new <see cref="DeleteSecretTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public DeleteSecretTransaction(
        string secretId,
        AwsClientConfig config,
        bool forceDeleteWithoutRecovery = false,
        int? recoveryWindowInDays = null)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretId);
        Request = CreateRequest(secretId, forceDeleteWithoutRecovery, recoveryWindowInDays);
    }

    /// <summary>
    /// Initializes a new <see cref="DeleteSecretTransaction"/> using an injected <see cref="IAmazonSecretsManager"/> client.
    /// </summary>
    public DeleteSecretTransaction(
        string secretId,
        IAmazonSecretsManager client,
        bool forceDeleteWithoutRecovery = false,
        int? recoveryWindowInDays = null)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretId);
        Request = CreateRequest(secretId, forceDeleteWithoutRecovery, recoveryWindowInDays);
    }

    /// <inheritdoc />
    public override async Task<DeleteSecretResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.DeleteSecretAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }

    private static DeleteSecretRequest CreateRequest(
        string secretId,
        bool forceDeleteWithoutRecovery,
        int? recoveryWindowInDays)
    {
        DeleteSecretRequest request = new() { SecretId = secretId };
        if (forceDeleteWithoutRecovery)
        {
            request.ForceDeleteWithoutRecovery = true;
        }
        else if (recoveryWindowInDays is int days)
        {
            request.RecoveryWindowInDays = days;
        }

        return request;
    }
}

/// <summary>
/// Lists secrets in AWS Secrets Manager, optionally filtered by a name prefix.
/// </summary>
public sealed class ListSecretsTransaction : SecretsManagerTransaction<ListSecretsRequest, ListSecretsResponse>
{
    /// <summary>
    /// Initializes a new <see cref="ListSecretsTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public ListSecretsTransaction(AwsClientConfig config, string? namePrefix = null)
        : base(config)
    {
        Request = CreateRequest(namePrefix);
    }

    /// <summary>
    /// Initializes a new <see cref="ListSecretsTransaction"/> using an injected <see cref="IAmazonSecretsManager"/> client.
    /// </summary>
    public ListSecretsTransaction(IAmazonSecretsManager client, string? namePrefix = null)
        : base(client)
    {
        Request = CreateRequest(namePrefix);
    }

    /// <inheritdoc />
    public override async Task<ListSecretsResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.ListSecretsAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }

    private static ListSecretsRequest CreateRequest(string? namePrefix)
    {
        ListSecretsRequest request = new();
        if (!string.IsNullOrWhiteSpace(namePrefix))
        {
            request.Filters =
            [
                new Filter
                {
                    Key = FilterNameStringType.Name,
                    Values = [namePrefix],
                },
            ];
        }

        return request;
    }
}

/// <summary>
/// Lists all version IDs associated with a secret in AWS Secrets Manager.
/// </summary>
public sealed class ListSecretVersionIdsTransaction
    : SecretsManagerTransaction<ListSecretVersionIdsRequest, ListSecretVersionIdsResponse>
{
    /// <summary>
    /// Initializes a new <see cref="ListSecretVersionIdsTransaction"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public ListSecretVersionIdsTransaction(
        string secretId,
        AwsClientConfig config,
        bool includeDeprecated = true)
        : base(config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretId);
        Request = new ListSecretVersionIdsRequest { SecretId = secretId, IncludeDeprecated = includeDeprecated };
    }

    /// <summary>
    /// Initializes a new <see cref="ListSecretVersionIdsTransaction"/> using an injected <see cref="IAmazonSecretsManager"/> client.
    /// </summary>
    public ListSecretVersionIdsTransaction(
        string secretId,
        IAmazonSecretsManager client,
        bool includeDeprecated = true)
        : base(client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretId);
        Request = new ListSecretVersionIdsRequest { SecretId = secretId, IncludeDeprecated = includeDeprecated };
    }

    /// <inheritdoc />
    public override async Task<ListSecretVersionIdsResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.ListSecretVersionIdsAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }
}
