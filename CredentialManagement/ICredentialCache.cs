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
/// Defines a local cache for credentials of type <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The credential type stored in the cache.</typeparam>
public interface ICredentialCache<T>
    where T : Credential
{
    /// <summary>
    /// Stores or overwrites the specified credential in the cache.
    /// </summary>
    Task CacheCredentialAsync(T credential, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes all cached credentials for type <typeparamref name="T"/>.
    /// </summary>
    Task DeleteCachedCredentialsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Determines whether a credential with the given name and version is present in the cache.
    /// </summary>
    Task<bool> IsCachedAsync(string name, int version, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads all cached credentials of type <typeparamref name="T"/>.
    /// </summary>
    /// <exception cref="CredentialNotCachedException">Thrown when no credentials are cached.</exception>
    Task<IReadOnlyList<CachedCredential<T>>> ReadAllFromCacheAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads all cached versions of the credential with the specified name.
    /// </summary>
    /// <exception cref="CredentialNotCachedException">Thrown when no matching credentials are cached.</exception>
    Task<IReadOnlyList<CachedCredential<T>>> ReadAllFromCacheAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the latest cached version of the credential with the specified name.
    /// </summary>
    /// <exception cref="CredentialNotCachedException">Thrown when no matching credential is cached.</exception>
    Task<CachedCredential<T>> ReadFromCacheAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads a specific cached version of the credential with the specified name.
    /// </summary>
    /// <exception cref="CredentialNotCachedException">Thrown when the requested credential version is not cached.</exception>
    Task<CachedCredential<T>> ReadFromCacheAsync(string name, int version, CancellationToken cancellationToken = default);
}

/// <summary>
/// Wraps a cached credential together with the UTC timestamp at which it was cached.
/// </summary>
/// <typeparam name="T">The credential type.</typeparam>
/// <param name="Credential">The cached credential instance.</param>
/// <param name="TimeCached">The UTC timestamp when the credential was cached.</param>
public sealed record CachedCredential<T>(T Credential, DateTimeOffset TimeCached) : IComparable<CachedCredential<T>>
    where T : Credential
{
    /// <summary>
    /// Gets the elapsed duration since the credential was cached.
    /// </summary>
    public TimeSpan TimeSinceCached => DateTimeOffset.UtcNow - TimeCached;

    /// <inheritdoc />
    public int CompareTo(CachedCredential<T>? other) =>
        other is null ? 1 : Credential.Version.CompareTo(other.Credential.Version);
}

/// <summary>
/// Exception thrown when a requested credential is not present in a credential cache.
/// </summary>
public sealed class CredentialNotCachedException : Exception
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
    /// Initializes a new instance of <see cref="CredentialNotCachedException"/>.
    /// </summary>
    public CredentialNotCachedException(string credentialName, Type credentialType)
        : base($"Credential '{credentialName}' of type '{credentialType.Name}' is not cached.")
    {
        CredentialName = credentialName;
        CredentialType = credentialType;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="CredentialNotCachedException"/> for a specific version.
    /// </summary>
    public CredentialNotCachedException(string credentialName, Type credentialType, int version)
        : base($"Credential '{credentialName}' (version {version}) of type '{credentialType.Name}' is not cached.")
    {
        CredentialName = credentialName;
        CredentialType = credentialType;
    }
}
