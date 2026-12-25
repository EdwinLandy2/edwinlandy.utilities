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
using EdwinLandy.Utilities.AWS.Iam;
using EdwinLandy.Utilities.CredentialManagement;

namespace EdwinLandy.Utilities.AWS.Ec2;

/// <summary>
/// Read-only <see cref="ICredentialStore{T}"/> backed by AWS EC2 Instance Profile metadata (IMDS).
/// </summary>
public sealed class InstanceProfileCredentialStore : ICredentialStore<TemporaryCredential>
{
    private readonly Func<CancellationToken, Task<IReadOnlyList<string>>> _getAvailableRolesAsync;
    private readonly Func<string, CancellationToken, Task<StoredCredential<TemporaryCredential>>> _fetchRoleCredentialsAsync;

    /// <summary>
    /// Initializes a new <see cref="InstanceProfileCredentialStore"/> using the AWS SDK EC2 metadata service.
    /// </summary>
    public InstanceProfileCredentialStore()
        : this(DefaultGetAvailableRolesAsync, DefaultFetchRoleCredentialsAsync)
    {
    }

    /// <summary>
    /// Initializes a new <see cref="InstanceProfileCredentialStore"/> with custom delegates for testing.
    /// </summary>
    internal InstanceProfileCredentialStore(
        Func<CancellationToken, Task<IReadOnlyList<string>>> getAvailableRolesAsync,
        Func<string, CancellationToken, Task<StoredCredential<TemporaryCredential>>> fetchRoleCredentialsAsync)
    {
        ArgumentNullException.ThrowIfNull(getAvailableRolesAsync);
        ArgumentNullException.ThrowIfNull(fetchRoleCredentialsAsync);

        _getAvailableRolesAsync = getAvailableRolesAsync;
        _fetchRoleCredentialsAsync = fetchRoleCredentialsAsync;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ListCredentialNamesAsync(CancellationToken cancellationToken = default) =>
        _getAvailableRolesAsync(cancellationToken);

    /// <inheritdoc />
    public Task<StoredCredential<TemporaryCredential>> ReadLatestFromStoreAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _fetchRoleCredentialsAsync(name, cancellationToken);
    }

    /// <inheritdoc />
    public Task<StoredCredential<TemporaryCredential>> ReadVersionFromStoreAsync(string name, int version, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Temporary credentials are ephemeral and do not iterate versions. Versioning not available.");

    /// <inheritdoc />
    public Task<IReadOnlyList<StoredCredential<TemporaryCredential>>> ReadVersionsFromStoreAsync(string name, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Temporary credentials are ephemeral and do not iterate versions. Versioning not available.");

    /// <inheritdoc />
    public Task RemoveCredentialAsync(string name, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Instance Profile is read-only. Updates are not available.");

    /// <inheritdoc />
    public Task StoreCredentialAsync(TemporaryCredential credential, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Instance Profile is read-only. Updates are not available.");

    private static async Task<IReadOnlyList<string>> DefaultGetAvailableRolesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<string> roles = await InstanceProfileAWSCredentials.GetAvailableRolesAsync(proxy: null).ConfigureAwait(false);
        return [.. roles];
    }

    private static async Task<StoredCredential<TemporaryCredential>> DefaultFetchRoleCredentialsAsync(
        string roleName,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        InstanceProfileAWSCredentials instanceCreds = new(roleName);
        ImmutableCredentials immutable = await instanceCreds.GetCredentialsAsync().ConfigureAwait(false);
        DateTimeOffset lastStored = DateTimeOffset.UtcNow - instanceCreds.PreemptExpiryTime;
        return new StoredCredential<TemporaryCredential>(new TemporaryCredential(instanceCreds.Role, immutable), lastStored);
    }
}
