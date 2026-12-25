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
/// Coordinates reading a named credential from a local <see cref="ICredentialCache{T}"/> and refreshing
/// it from an authoritative <see cref="ICredentialStore{T}"/> when missing or expired.
/// </summary>
/// <typeparam name="TCredential">The credential type managed.</typeparam>
public sealed class CredentialManager<TCredential>
    where TCredential : Credential
{
    /// <summary>
    /// Gets the name of the credential managed by this instance.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the local credential cache.
    /// </summary>
    public ICredentialCache<TCredential> Cache { get; }

    /// <summary>
    /// Gets the authoritative credential store.
    /// </summary>
    public ICredentialStore<TCredential> Store { get; }

    /// <summary>
    /// Gets the maximum duration a cached credential is used before refreshing from <see cref="Store"/>.
    /// </summary>
    public TimeSpan ReCacheInterval { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="CredentialManager{TCredential}"/>.
    /// </summary>
    /// <param name="name">The credential name.</param>
    /// <param name="cache">The local credential cache.</param>
    /// <param name="reCacheInterval">How long cached credentials remain fresh before re-fetching from the store.</param>
    /// <param name="store">The authoritative credential store.</param>
    public CredentialManager(
        string name,
        ICredentialCache<TCredential> cache,
        TimeSpan reCacheInterval,
        ICredentialStore<TCredential> store)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentOutOfRangeException.ThrowIfLessThan(reCacheInterval, TimeSpan.Zero);

        Name = name;
        Cache = cache;
        ReCacheInterval = reCacheInterval;
        Store = store;
    }

    /// <summary>
    /// Retrieves the credential from <see cref="Cache"/> if present and fresh; otherwise fetches the latest
    /// version from <see cref="Store"/> and updates <see cref="Cache"/>.
    /// </summary>
    public async Task<TCredential> GetCredentialAsync(CancellationToken cancellationToken = default)
    {
        CachedCredential<TCredential>? cached = null;
        try
        {
            cached = await Cache.ReadFromCacheAsync(Name, cancellationToken).ConfigureAwait(false);
        }
        catch (CredentialNotCachedException)
        {
            // Cache miss; fetch from store below.
        }

        if (cached is not null && cached.TimeSinceCached <= ReCacheInterval)
        {
            return cached.Credential;
        }

        StoredCredential<TCredential> stored = await Store.ReadLatestFromStoreAsync(Name, cancellationToken).ConfigureAwait(false);
        await Cache.CacheCredentialAsync(stored.Credential, cancellationToken).ConfigureAwait(false);
        return stored.Credential;
    }
}
