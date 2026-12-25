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

using System.Text;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using EdwinLandy.Utilities.AWS.SecretsManager;
using EdwinLandy.Utilities.CredentialManagement;
using EdwinLandy.Utilities.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace EdwinLandy.Utilities.AWS.Tests;

[TestClass]
public sealed class SecretsManagerCredentialStoreTests
{
    private sealed record FakeSecretVersion(string VersionId, string? SecretString, byte[]? SecretBinary, DateTime CreatedDate);

    private sealed class FakeSecretRecord
    {
        public string Name { get; init; } = string.Empty;
        public string? KmsKeyId { get; init; }
        public DateTime? DeletedDate { get; set; }
        public List<FakeSecretVersion> Versions { get; } = [];
    }

    private sealed class FakeSecretsManagerBackend
    {
        private int _versionCounter;
        public Dictionary<string, FakeSecretRecord> Secrets { get; } = new(StringComparer.Ordinal);
        public List<DeleteSecretRequest> DeleteRequests { get; } = [];

        public Mock<IAmazonSecretsManager> CreateMock()
        {
            Mock<IAmazonSecretsManager> mock = new(MockBehavior.Strict);

            mock.Setup(sm => sm.CreateSecretAsync(It.IsAny<CreateSecretRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((CreateSecretRequest req, CancellationToken _) =>
                {
                    if (Secrets.ContainsKey(req.Name))
                    {
                        throw new ResourceExistsException($"Secret {req.Name} already exists.");
                    }

                    string versionId = $"ver-{Interlocked.Increment(ref _versionCounter)}";
                    FakeSecretRecord record = new()
                    {
                        Name = req.Name,
                        KmsKeyId = req.KmsKeyId,
                    };
                    record.Versions.Add(new FakeSecretVersion(versionId, req.SecretString, null, DateTime.UtcNow));
                    Secrets[req.Name] = record;

                    return new CreateSecretResponse
                    {
                        Name = req.Name,
                        VersionId = versionId,
                    };
                });

            mock.Setup(sm => sm.PutSecretValueAsync(It.IsAny<PutSecretValueRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((PutSecretValueRequest req, CancellationToken _) =>
                {
                    if (!Secrets.TryGetValue(req.SecretId, out FakeSecretRecord? record) || record.DeletedDate is not null)
                    {
                        throw new ResourceNotFoundException($"Secret {req.SecretId} not found.");
                    }

                    string versionId = $"ver-{Interlocked.Increment(ref _versionCounter)}";
                    record.Versions.Add(new FakeSecretVersion(versionId, req.SecretString, null, DateTime.UtcNow));

                    return new PutSecretValueResponse
                    {
                        Name = req.SecretId,
                        VersionId = versionId,
                    };
                });

            mock.Setup(sm => sm.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((GetSecretValueRequest req, CancellationToken _) =>
                {
                    if (!Secrets.TryGetValue(req.SecretId, out FakeSecretRecord? record)
                        || record.DeletedDate is not null
                        || record.Versions.Count == 0)
                    {
                        throw new ResourceNotFoundException($"Secret {req.SecretId} not found.");
                    }

                    FakeSecretVersion? version = req.VersionId is not null
                        ? record.Versions.FirstOrDefault(v => v.VersionId == req.VersionId)
                        : record.Versions[^1];

                    if (version is null)
                    {
                        throw new ResourceNotFoundException($"Version {req.VersionId} not found.");
                    }

                    return new GetSecretValueResponse
                    {
                        Name = record.Name,
                        VersionId = version.VersionId,
                        SecretString = version.SecretString,
                        SecretBinary = version.SecretBinary is not null ? new MemoryStream(version.SecretBinary, writable: false) : null,
                        CreatedDate = version.CreatedDate,
                    };
                });

            mock.Setup(sm => sm.ListSecretVersionIdsAsync(It.IsAny<ListSecretVersionIdsRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((ListSecretVersionIdsRequest req, CancellationToken _) =>
                {
                    if (!Secrets.TryGetValue(req.SecretId, out FakeSecretRecord? record) || record.DeletedDate is not null)
                    {
                        throw new ResourceNotFoundException($"Secret {req.SecretId} not found.");
                    }

                    // Paginate 1 per page to exercise NextToken handling
                    int startIndex = string.IsNullOrEmpty(req.NextToken) ? 0 : int.Parse(req.NextToken);
                    List<SecretVersionsListEntry> page = [];
                    string? nextToken = null;

                    if (startIndex < record.Versions.Count)
                    {
                        FakeSecretVersion v = record.Versions[startIndex];
                        page.Add(new SecretVersionsListEntry
                        {
                            VersionId = v.VersionId,
                            CreatedDate = v.CreatedDate,
                            VersionStages = startIndex == record.Versions.Count - 1 ? ["AWSCURRENT"] : [],
                        });

                        if (startIndex + 1 < record.Versions.Count)
                        {
                            nextToken = (startIndex + 1).ToString();
                        }
                    }

                    return new ListSecretVersionIdsResponse
                    {
                        Name = record.Name,
                        Versions = page,
                        NextToken = nextToken,
                    };
                });

            mock.Setup(sm => sm.ListSecretsAsync(It.IsAny<ListSecretsRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((ListSecretsRequest req, CancellationToken _) =>
                {
                    string? nameFilter = req.Filters?
                        .FirstOrDefault(f => f.Key == FilterNameStringType.Name)?
                        .Values?
                        .FirstOrDefault();

                    List<SecretListEntry> matching = Secrets.Values
                        .Where(s => nameFilter is null || s.Name.StartsWith(nameFilter, StringComparison.Ordinal))
                        .Select(s => new SecretListEntry
                        {
                            Name = s.Name,
                            DeletedDate = s.DeletedDate,
                        })
                        .ToList();

                    // Paginate 1 per page to exercise NextToken handling
                    int startIndex = string.IsNullOrEmpty(req.NextToken) ? 0 : int.Parse(req.NextToken);
                    List<SecretListEntry> page = startIndex < matching.Count ? [matching[startIndex]] : [];
                    string? nextToken = startIndex + 1 < matching.Count ? (startIndex + 1).ToString() : null;

                    return new ListSecretsResponse
                    {
                        SecretList = page,
                        NextToken = nextToken,
                    };
                });

            mock.Setup(sm => sm.DeleteSecretAsync(It.IsAny<DeleteSecretRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((DeleteSecretRequest req, CancellationToken _) =>
                {
                    DeleteRequests.Add(req);
                    if (!Secrets.TryGetValue(req.SecretId, out FakeSecretRecord? record))
                    {
                        throw new ResourceNotFoundException($"Secret {req.SecretId} not found.");
                    }

                    if (req.ForceDeleteWithoutRecovery == true)
                    {
                        Secrets.Remove(req.SecretId);
                    }
                    else
                    {
                        record.DeletedDate = DateTime.UtcNow;
                    }

                    return new DeleteSecretResponse
                    {
                        Name = req.SecretId,
                        DeletionDate = DateTime.UtcNow,
                    };
                });

            return mock;
        }
    }

    [TestMethod]
    public async Task StoreReadVersionsListAndRemove_WorksEndToEnd()
    {
        FakeSecretsManagerBackend backend = new();
        Mock<IAmazonSecretsManager> mockClient = backend.CreateMock();

        SecretsManagerCredentialStoreOptions options = new()
        {
            Prefix = "/myapp/prod/",
            KmsKeyId = "alias/my-app-key",
            RecoveryWindowInDays = 14,
        };

        using SecretsManagerCredentialStore<UsernamePasswordCredential> store = new(mockClient.Object, options);
        Assert.AreEqual("myapp/prod/UsernamePasswordCredential/", store.SecretPrefix);

        // Store v1 (creates secret) and v2 (adds new version via PutSecretValue)
        await store.StoreCredentialAsync(new UsernamePasswordCredential("admin", "pw-v1", "OrdersDb", 1));
        await store.StoreCredentialAsync(new UsernamePasswordCredential("admin", "pw-v2", "OrdersDb", 2));
        await store.StoreCredentialAsync(new UsernamePasswordCredential("svc", "pw-analytics", "AnalyticsDb", 1));

        // Verify KMS key was passed on creation
        Assert.AreEqual("alias/my-app-key", backend.Secrets["myapp/prod/UsernamePasswordCredential/OrdersDb"].KmsKeyId);

        // Read latest
        StoredCredential<UsernamePasswordCredential> latest = await store.ReadLatestFromStoreAsync("OrdersDb");
        Assert.AreEqual(2, latest.Credential.Version);
        Assert.AreEqual("pw-v2", latest.Credential.Password);

        // Read specific version
        StoredCredential<UsernamePasswordCredential> v1 = await store.ReadVersionFromStoreAsync("OrdersDb", 1);
        Assert.AreEqual("pw-v1", v1.Credential.Password);

        // Read all versions (across multiple pages)
        IReadOnlyList<StoredCredential<UsernamePasswordCredential>> versions = await store.ReadVersionsFromStoreAsync("OrdersDb");
        Assert.HasCount(2, versions);

        // Missing version throws CredentialNotStoredException with Version set
        CredentialNotStoredException missingVersionEx = await Assert.ThrowsExactlyAsync<CredentialNotStoredException>(
            () => store.ReadVersionFromStoreAsync("OrdersDb", 99));
        Assert.AreEqual(99, missingVersionEx.Version);

        // List credential names (across multiple pages)
        IReadOnlyList<string> names = await store.ListCredentialNamesAsync();
        CollectionAssert.AreEquivalent(new[] { "OrdersDb", "AnalyticsDb" }, names.ToList());

        // Remove OrdersDb with configured 14-day recovery window
        await store.RemoveCredentialAsync("OrdersDb");
        Assert.AreEqual(14, backend.DeleteRequests[^1].RecoveryWindowInDays);

        // Deleted secret is excluded from list and throws CredentialNotStoredException on read
        IReadOnlyList<string> remaining = await store.ListCredentialNamesAsync();
        CollectionAssert.AreEqual(new[] { "AnalyticsDb" }, remaining.ToList());
        await Assert.ThrowsExactlyAsync<CredentialNotStoredException>(() => store.ReadLatestFromStoreAsync("OrdersDb"));

        // Removing a non-existent secret is idempotent
        await store.RemoveCredentialAsync("DoesNotExist");
    }

    [TestMethod]
    public async Task ReadLatestFromStore_SupportsSecretBinaryPayload()
    {
        FakeSecretsManagerBackend backend = new();
        UsernamePasswordCredential expected = new("binaryUser", "binaryPass", "BinaryCred", 1);
        byte[] utf8Json = Encoding.UTF8.GetBytes(Json<UsernamePasswordCredential>.GetUtf8String(expected));

        FakeSecretRecord record = new() { Name = "UsernamePasswordCredential/BinaryCred" };
        record.Versions.Add(new FakeSecretVersion("ver-bin-1", null, utf8Json, DateTime.UtcNow));
        backend.Secrets[record.Name] = record;

        Mock<IAmazonSecretsManager> mockClient = backend.CreateMock();
        using SecretsManagerCredentialStore<UsernamePasswordCredential> store = new(mockClient.Object);

        StoredCredential<UsernamePasswordCredential> actual = await store.ReadLatestFromStoreAsync("BinaryCred");
        Assert.AreEqual("binaryUser", actual.Credential.UserName);
        Assert.AreEqual("binaryPass", actual.Credential.Password);
    }

    [TestMethod]
    public async Task CredentialManager_WorksWithSecretsManagerCredentialStore()
    {
        FakeSecretsManagerBackend backend = new();
        Mock<IAmazonSecretsManager> mockClient = backend.CreateMock();
        string tempDir = Path.Combine(Path.GetTempPath(), $"sm-mgr-test-{Guid.NewGuid():N}");

        try
        {
            using SecretsManagerCredentialStore<UsernamePasswordCredential> store = new(
                mockClient.Object,
                new SecretsManagerCredentialStoreOptions { ForceDeleteWithoutRecovery = true });
            await store.StoreCredentialAsync(new UsernamePasswordCredential("app", "initial-secret", "ApiCred", 1));

            FileSystemCredentialCache<UsernamePasswordCredential> cache = new(tempDir);
            CredentialManager<UsernamePasswordCredential> manager = new(
                "ApiCred",
                cache,
                TimeSpan.FromMinutes(10),
                store);

            UsernamePasswordCredential fetched = await manager.GetCredentialAsync();
            Assert.AreEqual("initial-secret", fetched.Password);
            Assert.IsTrue(await cache.IsCachedAsync("ApiCred", 1));

            await store.RemoveCredentialAsync("ApiCred");
            Assert.IsTrue(backend.DeleteRequests[^1].ForceDeleteWithoutRecovery);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [TestMethod]
    public void OptionsValidation_RejectsInvalidDeletionConfiguration()
    {
        Mock<IAmazonSecretsManager> mockClient = new();

        Assert.ThrowsExactly<ArgumentException>(() =>
            new SecretsManagerCredentialStore<UsernamePasswordCredential>(
                mockClient.Object,
                new SecretsManagerCredentialStoreOptions
                {
                    ForceDeleteWithoutRecovery = true,
                    RecoveryWindowInDays = 7,
                }));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new SecretsManagerCredentialStore<UsernamePasswordCredential>(
                mockClient.Object,
                new SecretsManagerCredentialStoreOptions { RecoveryWindowInDays = 3 }));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new SecretsManagerCredentialStore<UsernamePasswordCredential>(
                mockClient.Object,
                new SecretsManagerCredentialStoreOptions { RecoveryWindowInDays = 31 }));
    }
}
