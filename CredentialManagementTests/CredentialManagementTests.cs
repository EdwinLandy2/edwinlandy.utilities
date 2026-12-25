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

using EdwinLandy.Utilities.CredentialManagement;
using EdwinLandy.Utilities.Encryption;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EdwinLandy.Utilities.CredentialManagement.Tests;

[TestClass]
public sealed class CredentialManagementTests
{
    private static CredentialCheckerResult TestCurrentnessChecker(UsernamePasswordCredential credential) =>
        credential.UserName == "edwin" && credential.Password == "abc123"
            ? new CredentialCheckerResult(true, "Credential is current.")
            : new CredentialCheckerResult(false, "Credential is not current.");

    [TestMethod]
    public async Task UsernamePasswordCredential_PropernessAndCurrentness_Works()
    {
        UsernamePasswordCredential cred1 = new("edwin", "abc123", "Cred1", 2);
        Assert.IsTrue(cred1.IsProper());
        Assert.IsTrue(cred1.IsCurrent(TestCurrentnessChecker));
        Assert.IsTrue(await cred1.IsCurrentAsync((c, _) => Task.FromResult(TestCurrentnessChecker(c))));
        Assert.AreEqual(2, cred1.Version);
        Assert.AreEqual("Cred1", cred1.Name);

        UsernamePasswordCredential cred2 = new("test2", string.Empty, "Cred2", 3);
        Assert.IsFalse(cred2.IsProper());

        UsernamePasswordCredential cred3 = new("edwin", "notcurrentpassword", "Cred3", 4);
        Assert.IsFalse(cred3.IsCurrent(TestCurrentnessChecker));
    }

    [TestMethod]
    public async Task FileSystemCredentialCache_ReadWriteAndExceptions_Works()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"cred-cache-test-{Guid.NewGuid():N}");
        try
        {
            FileSystemCredentialCache<UsernamePasswordCredential> cache = new(tempRoot);
            UsernamePasswordCredential cred1 = new("Test", "TestPassword1", "TestCredential", 1);
            Assert.IsTrue(cred1.IsProper());

            // 1. Cache credential across 3 versions (out of order)
            cred1.Version = 2;
            await cache.CacheCredentialAsync(cred1);
            cred1.Version = 3;
            await cache.CacheCredentialAsync(cred1);
            cred1.Version = 1;
            await cache.CacheCredentialAsync(cred1);

            Assert.IsTrue(await cache.IsCachedAsync("TestCredential", 2));
            Assert.IsFalse(await cache.IsCachedAsync("TestCredential", 99));

            // 2. Cache credential with Base64 name (includes special chars like '/' or '+')
            string differentName = Prng.GetRandomBase64Password();
            UsernamePasswordCredential credDifferent = new("Test", "TestPassword1", differentName, 1);
            await cache.CacheCredentialAsync(credDifferent);

            // 3. Read latest version
            CachedCredential<UsernamePasswordCredential> latest = await cache.ReadFromCacheAsync("TestCredential");
            Assert.IsLessThan(TimeSpan.FromSeconds(10), latest.TimeSinceCached);
            Assert.AreEqual(3, latest.Credential.Version);
            Assert.IsTrue(latest.Credential.IsProper());

            // 4. Read all versions for a given name
            IReadOnlyList<CachedCredential<UsernamePasswordCredential>> versionsForName =
                await cache.ReadAllFromCacheAsync("TestCredential");
            Assert.HasCount(3, versionsForName);
            CollectionAssert.AllItemsAreUnique(versionsForName.Select(v => v.Credential.Version).ToList());

            // 5. Read all credentials of this type
            IReadOnlyList<CachedCredential<UsernamePasswordCredential>> allCached =
                await cache.ReadAllFromCacheAsync();
            Assert.HasCount(4, allCached);

            // 6. Read differently named credential by itself
            IReadOnlyList<CachedCredential<UsernamePasswordCredential>> differentList =
                await cache.ReadAllFromCacheAsync(differentName);
            Assert.HasCount(1, differentList);
            Assert.AreEqual(differentName, differentList[0].Credential.Name);

            // 7. Exception cases
            FileSystemCredentialCache<UsernamePasswordCredential> emptyCache = new(Path.Combine(tempRoot, "Empty"));
            await Assert.ThrowsExactlyAsync<CredentialNotCachedException>(() => cache.ReadFromCacheAsync("InvalidName"));
            await Assert.ThrowsExactlyAsync<CredentialNotCachedException>(() => cache.ReadAllFromCacheAsync("InvalidName"));
            await Assert.ThrowsExactlyAsync<CredentialNotCachedException>(() => cache.ReadFromCacheAsync("TestCredential", 453));
            await Assert.ThrowsExactlyAsync<CredentialNotCachedException>(() => emptyCache.ReadAllFromCacheAsync());

            // 8. Round-trip deserialization check
            CachedCredential<UsernamePasswordCredential> readBack = await cache.ReadFromCacheAsync("TestCredential", 1);
            Assert.AreEqual("TestCredential", readBack.Credential.Name);
            Assert.AreEqual(1, readBack.Credential.Version);
            Assert.AreEqual("Test", readBack.Credential.UserName);
            Assert.AreEqual("TestPassword1", readBack.Credential.Password);

            // 9. Cleanup
            await cache.DeleteCachedCredentialsAsync();
            await Assert.ThrowsExactlyAsync<CredentialNotCachedException>(() => cache.ReadAllFromCacheAsync());
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task CredentialManager_RefreshesOnMissAndExpiry()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"cred-mgr-test-{Guid.NewGuid():N}");
        try
        {
            FileSystemCredentialCache<UsernamePasswordCredential> cache = new(tempRoot);
            InMemoryCredentialStore<UsernamePasswordCredential> store = new();
            await store.StoreCredentialAsync(new UsernamePasswordCredential("alice", "pass-v1", "DbCred", 1));

            CredentialManager<UsernamePasswordCredential> manager = new(
                "DbCred",
                cache,
                TimeSpan.FromMinutes(5),
                store);

            // Cache miss -> loads from store and caches
            UsernamePasswordCredential first = await manager.GetCredentialAsync();
            Assert.AreEqual("pass-v1", first.Password);
            Assert.AreEqual(1, store.ReadLatestCallCount);

            // Update store to v2; cache is still fresh so v1 should be returned
            await store.StoreCredentialAsync(new UsernamePasswordCredential("alice", "pass-v2", "DbCred", 2));
            UsernamePasswordCredential second = await manager.GetCredentialAsync();
            Assert.AreEqual("pass-v1", second.Password);
            Assert.AreEqual(1, store.ReadLatestCallCount);

            // With zero recache interval, manager refreshes from store
            CredentialManager<UsernamePasswordCredential> expiringManager = new(
                "DbCred",
                cache,
                TimeSpan.Zero,
                store);
            await Task.Delay(15);
            UsernamePasswordCredential refreshed = await expiringManager.GetCredentialAsync();
            Assert.AreEqual("pass-v2", refreshed.Password);
            Assert.AreEqual(2, store.ReadLatestCallCount);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private sealed class InMemoryCredentialStore<T> : ICredentialStore<T>
        where T : Credential
    {
        private readonly Dictionary<string, List<StoredCredential<T>>> _items = new(StringComparer.Ordinal);

        public int ReadLatestCallCount { get; private set; }

        public Task<IReadOnlyList<string>> ListCredentialNamesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([.. _items.Keys]);

        public Task<StoredCredential<T>> ReadLatestFromStoreAsync(string name, CancellationToken cancellationToken = default)
        {
            ReadLatestCallCount++;
            if (!_items.TryGetValue(name, out List<StoredCredential<T>>? versions) || versions.Count == 0)
            {
                throw new CredentialNotStoredException(name, typeof(T));
            }

            return Task.FromResult(versions.OrderByDescending(v => v.Credential.Version).First());
        }

        public Task<StoredCredential<T>> ReadVersionFromStoreAsync(string name, int version, CancellationToken cancellationToken = default)
        {
            if (!_items.TryGetValue(name, out List<StoredCredential<T>>? versions))
            {
                throw new CredentialNotStoredException(name, typeof(T), version);
            }

            return Task.FromResult(
                versions.FirstOrDefault(v => v.Credential.Version == version)
                ?? throw new CredentialNotStoredException(name, typeof(T), version));
        }

        public Task<IReadOnlyList<StoredCredential<T>>> ReadVersionsFromStoreAsync(string name, CancellationToken cancellationToken = default)
        {
            if (!_items.TryGetValue(name, out List<StoredCredential<T>>? versions) || versions.Count == 0)
            {
                throw new CredentialNotStoredException(name, typeof(T));
            }

            return Task.FromResult<IReadOnlyList<StoredCredential<T>>>([.. versions]);
        }

        public Task RemoveCredentialAsync(string name, CancellationToken cancellationToken = default)
        {
            _items.Remove(name);
            return Task.CompletedTask;
        }

        public Task StoreCredentialAsync(T credential, CancellationToken cancellationToken = default)
        {
            if (!_items.TryGetValue(credential.Name, out List<StoredCredential<T>>? versions))
            {
                versions = [];
                _items[credential.Name] = versions;
            }

            versions.Add(new StoredCredential<T>(credential, DateTimeOffset.UtcNow));
            return Task.CompletedTask;
        }
    }
}
