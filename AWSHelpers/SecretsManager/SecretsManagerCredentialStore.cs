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

using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using EdwinLandy.Utilities.CredentialManagement;
using EdwinLandy.Utilities.Serialization;

namespace EdwinLandy.Utilities.AWS.SecretsManager;

/// <summary>
/// Configuration options for <see cref="SecretsManagerCredentialStore{T}"/>.
/// </summary>
public sealed record SecretsManagerCredentialStoreOptions
{
    /// <summary>
    /// Gets an optional path prefix prepended before <c>{CredentialType}/{CredentialName}</c>
    /// (for example, <c>myapp/prod</c>).
    /// </summary>
    public string? Prefix { get; init; }

    /// <summary>
    /// Gets an optional AWS KMS key ID, ARN, or alias used when creating new secrets.
    /// When <see langword="null"/>, AWS Secrets Manager uses the account's default KMS key.
    /// </summary>
    public string? KmsKeyId { get; init; }

    /// <summary>
    /// Gets whether <see cref="SecretsManagerCredentialStore{T}.RemoveCredentialAsync"/> deletes secrets
    /// immediately without a recovery window. Defaults to <see langword="false"/>.
    /// </summary>
    public bool ForceDeleteWithoutRecovery { get; init; }

    /// <summary>
    /// Gets an optional recovery window in days (7–30) used when deleting secrets while
    /// <see cref="ForceDeleteWithoutRecovery"/> is <see langword="false"/>.
    /// </summary>
    public int? RecoveryWindowInDays { get; init; }
}

/// <summary>
/// AWS Secrets Manager-backed implementation of <see cref="ICredentialStore{T}"/>.
/// Secrets are stored as JSON under <c>[{Prefix}/]{CredentialType}/{CredentialName}</c> with
/// native AWS Secrets Manager KMS encryption and version history.
/// </summary>
/// <typeparam name="T">The credential type managed by this store.</typeparam>
public sealed class SecretsManagerCredentialStore<T> : ICredentialStore<T>, IDisposable
    where T : Credential
{
    private const string CurrentVersionStage = "AWSCURRENT";

    private readonly IAmazonSecretsManager _client;
    private readonly bool _ownsClient;
    private readonly SecretsManagerCredentialStoreOptions _options;
    private bool _disposed;

    /// <summary>
    /// Gets the full secret name prefix used for credentials of type <typeparamref name="T"/>.
    /// </summary>
    public string SecretPrefix { get; }

    /// <summary>
    /// Initializes a new <see cref="SecretsManagerCredentialStore{T}"/> using an <see cref="AwsClientConfig"/>.
    /// </summary>
    public SecretsManagerCredentialStore(
        AwsClientConfig clientConfig,
        SecretsManagerCredentialStoreOptions? options = null)
        : this(
            new AmazonSecretsManagerClient(
                (clientConfig ?? throw new ArgumentNullException(nameof(clientConfig))).Credential.GetAwsCredentials(),
                clientConfig.Region),
            ownsClient: true,
            options)
    {
    }

    /// <summary>
    /// Initializes a new <see cref="SecretsManagerCredentialStore{T}"/> using an injected <see cref="IAmazonSecretsManager"/> client.
    /// </summary>
    public SecretsManagerCredentialStore(
        IAmazonSecretsManager client,
        SecretsManagerCredentialStoreOptions? options = null)
        : this(client, ownsClient: false, options)
    {
    }

    private SecretsManagerCredentialStore(
        IAmazonSecretsManager client,
        bool ownsClient,
        SecretsManagerCredentialStoreOptions? options)
    {
        ArgumentNullException.ThrowIfNull(client);

        _options = options ?? new SecretsManagerCredentialStoreOptions();
        ValidateOptions(_options);

        _client = client;
        _ownsClient = ownsClient;

        string? normalizedPrefix = _options.Prefix?.Trim('/');
        SecretPrefix = string.IsNullOrWhiteSpace(normalizedPrefix)
            ? $"{typeof(T).Name}/"
            : $"{normalizedPrefix}/{typeof(T).Name}/";
    }

    private static void ValidateOptions(SecretsManagerCredentialStoreOptions options)
    {
        if (options.ForceDeleteWithoutRecovery && options.RecoveryWindowInDays is not null)
        {
            throw new ArgumentException(
                $"{nameof(options.RecoveryWindowInDays)} cannot be set when {nameof(options.ForceDeleteWithoutRecovery)} is true.",
                nameof(options));
        }

        if (options.RecoveryWindowInDays is int days)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(days, 7, nameof(options));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(days, 30, nameof(options));
        }
    }

    /// <inheritdoc />
    public async Task<StoredCredential<T>> ReadLatestFromStoreAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        using GetSecretValueTransaction getTrans = new(
            GetSecretName(name),
            _client,
            versionStage: CurrentVersionStage);

        GetSecretValueResponse response;
        try
        {
            response = await getTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ResourceNotFoundException)
        {
            throw new CredentialNotStoredException(name, typeof(T));
        }

        return DeserializeStoredCredential(response);
    }

    /// <inheritdoc />
    public async Task<StoredCredential<T>> ReadVersionFromStoreAsync(
        string name,
        int version,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);

        IReadOnlyList<StoredCredential<T>> versions =
            await ReadVersionsFromStoreAsync(name, cancellationToken).ConfigureAwait(false);

        return versions.FirstOrDefault(v => v.Credential.Version == version)
            ?? throw new CredentialNotStoredException(name, typeof(T), version);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoredCredential<T>>> ReadVersionsFromStoreAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        string secretName = GetSecretName(name);
        List<SecretVersionsListEntry> versionEntries = [];

        using ListSecretVersionIdsTransaction listTrans = new(secretName, _client, includeDeprecated: true);
        ListSecretVersionIdsResponse listResponse;
        do
        {
            try
            {
                listResponse = await listTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (ResourceNotFoundException)
            {
                throw new CredentialNotStoredException(name, typeof(T));
            }

            if (listResponse.Versions is not null)
            {
                versionEntries.AddRange(listResponse.Versions);
            }

            listTrans.Request.NextToken = listResponse.NextToken;
        }
        while (!string.IsNullOrEmpty(listResponse.NextToken));

        List<StoredCredential<T>> results = [];
        foreach (SecretVersionsListEntry entry in versionEntries)
        {
            if (string.IsNullOrWhiteSpace(entry.VersionId))
            {
                continue;
            }

            using GetSecretValueTransaction getTrans = new(secretName, _client, versionId: entry.VersionId);
            try
            {
                GetSecretValueResponse valueResponse = await getTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
                results.Add(DeserializeStoredCredential(valueResponse));
            }
            catch (ResourceNotFoundException)
            {
                // Skip versions purged between listing and retrieval.
            }
        }

        if (results.Count == 0)
        {
            throw new CredentialNotStoredException(name, typeof(T));
        }

        return results;
    }

    /// <inheritdoc />
    public async Task StoreCredentialAsync(T credential, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(credential);

        string secretName = GetSecretName(credential.Name);
        string secretJson = Json<T>.GetUtf8String(credential);

        try
        {
            using PutSecretValueTransaction putTrans = new(secretName, secretJson, _client);
            await putTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ResourceNotFoundException)
        {
            using CreateSecretTransaction createTrans = new(secretName, secretJson, _client, _options.KmsKeyId);
            await createTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task RemoveCredentialAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        using DeleteSecretTransaction deleteTrans = new(
            GetSecretName(name),
            _client,
            _options.ForceDeleteWithoutRecovery,
            _options.RecoveryWindowInDays);

        try
        {
            await deleteTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ResourceNotFoundException)
        {
            // Removing an already-absent credential is idempotent.
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListCredentialNamesAsync(CancellationToken cancellationToken = default)
    {
        HashSet<string> names = new(StringComparer.Ordinal);

        using ListSecretsTransaction listTrans = new(_client, SecretPrefix);
        ListSecretsResponse response;
        do
        {
            response = await listTrans.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            foreach (SecretListEntry entry in response.SecretList ?? [])
            {
                if (entry.DeletedDate is null
                    && entry.Name is not null
                    && entry.Name.StartsWith(SecretPrefix, StringComparison.Ordinal)
                    && entry.Name.Length > SecretPrefix.Length)
                {
                    names.Add(entry.Name[SecretPrefix.Length..]);
                }
            }

            listTrans.Request.NextToken = response.NextToken;
        }
        while (!string.IsNullOrEmpty(response.NextToken));

        return [.. names];
    }

    private string GetSecretName(string credentialName) => $"{SecretPrefix}{credentialName}";

    private static StoredCredential<T> DeserializeStoredCredential(GetSecretValueResponse response)
    {
        T credential = response.SecretString is not null
            ? Json<T>.FromUtf8String(response.SecretString)
            : response.SecretBinary is not null
                ? Json<T>.FromStream(response.SecretBinary)
                : throw new InvalidOperationException($"Secret '{response.Name}' did not contain SecretString or SecretBinary data.");

        DateTimeOffset lastStored = response.CreatedDate is DateTime createdDate
            ? new DateTimeOffset(createdDate.ToUniversalTime(), TimeSpan.Zero)
            : DateTimeOffset.UtcNow;

        return new StoredCredential<T>(credential, lastStored);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_ownsClient)
        {
            _client.Dispose();
        }

        _disposed = true;
    }
}
