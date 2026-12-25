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

namespace EdwinLandy.Utilities.CredentialManagement;

/// <summary>
/// Defines a backing store for versioned credentials of type <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The credential type managed by the store.</typeparam>
public interface ICredentialStore<T>
    where T : Credential
{
    /// <summary>
    /// Reads a specific version of a named credential from the store.
    /// </summary>
    Task<StoredCredential<T>> ReadVersionFromStoreAsync(string name, int version, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads all stored versions of a named credential from the store.
    /// </summary>
    Task<IReadOnlyList<StoredCredential<T>>> ReadVersionsFromStoreAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the latest version of a named credential from the store.
    /// </summary>
    Task<StoredCredential<T>> ReadLatestFromStoreAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists a credential to the store.
    /// </summary>
    Task StoreCredentialAsync(T credential, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a credential (and all of its versions) from the store.
    /// </summary>
    Task RemoveCredentialAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the names of all credentials stored for type <typeparamref name="T"/>.
    /// </summary>
    Task<IReadOnlyList<string>> ListCredentialNamesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Wraps a stored credential together with the UTC timestamp at which it was last stored.
/// </summary>
/// <typeparam name="T">The credential type.</typeparam>
/// <param name="Credential">The stored credential instance.</param>
/// <param name="LastStored">The UTC timestamp when the credential was last persisted.</param>
public sealed record StoredCredential<T>(T Credential, DateTimeOffset LastStored)
    where T : Credential
{
    /// <summary>
    /// Gets the elapsed duration since the credential was last stored.
    /// </summary>
    public TimeSpan TimeSinceStored => DateTimeOffset.UtcNow - LastStored;
}

/// <summary>
/// Exception thrown when a requested credential cannot be found in a credential store.
/// </summary>
public sealed class CredentialNotStoredException : Exception
{
    /// <summary>
    /// Gets the name of the missing credential.
    /// </summary>
    public string CredentialName { get; }

    /// <summary>
    /// Gets the CLR type of the missing credential.
    /// </summary>
    public Type CredentialType { get; }

    /// <summary>
    /// Gets the requested version number, if a specific version was requested.
    /// </summary>
    public int? Version { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="CredentialNotStoredException"/>.
    /// </summary>
    public CredentialNotStoredException(string credentialName, Type credentialType)
        : base($"Could not get credential named '{credentialName}' of type '{credentialType.Name}'.")
    {
        CredentialName = credentialName;
        CredentialType = credentialType;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="CredentialNotStoredException"/> for a specific version.
    /// </summary>
    public CredentialNotStoredException(string credentialName, Type credentialType, int version)
        : base($"Could not get credential named '{credentialName}' of type '{credentialType.Name}' of version {version}.")
    {
        CredentialName = credentialName;
        CredentialType = credentialType;
        Version = version;
    }
}
