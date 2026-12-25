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

using System.Net;
using System.Security.Cryptography;
using Amazon.IdentityManagement;
using Amazon.IdentityManagement.Model;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using EdwinLandy.Utilities.AWS.Ec2;
using EdwinLandy.Utilities.AWS.Iam;
using EdwinLandy.Utilities.AWS.S3;
using EdwinLandy.Utilities.CredentialManagement;
using EdwinLandy.Utilities.Encryption;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace EdwinLandy.Utilities.AWS.Tests;

[TestClass]
public sealed class AwsHelpersTests
{
    private sealed record FakeS3Entry(string VersionId, byte[] Data, Dictionary<string, string> Metadata, DateTime LastModified, bool IsDeleteMarker = false);

    private sealed class FakeS3Backend
    {
        public Dictionary<string, VersionStatus> Buckets { get; } = new(StringComparer.Ordinal);
        public HashSet<string> AccessDeniedBuckets { get; } = new(StringComparer.Ordinal);
        public Dictionary<(string Bucket, string Key), List<FakeS3Entry>> Objects { get; } = [];
        private int _versionCounter;

        public Mock<IAmazonS3> CreateMock()
        {
            Mock<IAmazonS3> mock = new(MockBehavior.Strict);

            mock.Setup(s3 => s3.GetBucketVersioningAsync(It.IsAny<GetBucketVersioningRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((GetBucketVersioningRequest req, CancellationToken _) =>
                {
                    if (AccessDeniedBuckets.Contains(req.BucketName))
                    {
                        throw new AmazonS3Exception("Access Denied") { ErrorCode = "AccessDenied", StatusCode = HttpStatusCode.Forbidden };
                    }

                    if (!Buckets.TryGetValue(req.BucketName, out VersionStatus? status))
                    {
                        throw new AmazonS3Exception("No Such Bucket") { ErrorCode = "NoSuchBucket", StatusCode = HttpStatusCode.NotFound };
                    }

                    return new GetBucketVersioningResponse
                    {
                        VersioningConfig = new S3BucketVersioningConfig { Status = status },
                    };
                });

            mock.Setup(s3 => s3.PutBucketAsync(It.IsAny<PutBucketRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((PutBucketRequest req, CancellationToken _) =>
                {
                    if (Buckets.ContainsKey(req.BucketName))
                    {
                        throw new AmazonS3Exception("Bucket Already Exists") { ErrorCode = "BucketAlreadyExists", StatusCode = HttpStatusCode.Conflict };
                    }

                    Buckets[req.BucketName] = VersionStatus.Off;
                    return new PutBucketResponse { HttpStatusCode = HttpStatusCode.OK };
                });

            mock.Setup(s3 => s3.PutBucketVersioningAsync(It.IsAny<PutBucketVersioningRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((PutBucketVersioningRequest req, CancellationToken _) =>
                {
                    Buckets[req.BucketName] = req.VersioningConfig.Status;
                    return new PutBucketVersioningResponse { HttpStatusCode = HttpStatusCode.OK };
                });

            mock.Setup(s3 => s3.DeleteBucketAsync(It.IsAny<DeleteBucketRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((DeleteBucketRequest req, CancellationToken _) =>
                {
                    Buckets.Remove(req.BucketName);
                    return new DeleteBucketResponse { HttpStatusCode = HttpStatusCode.NoContent };
                });

            mock.Setup(s3 => s3.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((PutObjectRequest req, CancellationToken _) =>
                {
                    byte[] payload;
                    if (!string.IsNullOrEmpty(req.FilePath))
                    {
                        payload = File.ReadAllBytes(req.FilePath);
                    }
                    else
                    {
                        using MemoryStream ms = new();
                        req.InputStream.CopyTo(ms);
                        payload = ms.ToArray();
                    }

                    Dictionary<string, string> metadata = new(StringComparer.OrdinalIgnoreCase);
                    foreach (string key in req.Metadata.Keys)
                    {
                        metadata[key] = req.Metadata[key];
                    }

                    (string BucketName, string Key) lookup = (req.BucketName, req.Key);
                    if (!Objects.TryGetValue(lookup, out List<FakeS3Entry>? versions))
                    {
                        versions = [];
                        Objects[lookup] = versions;
                    }

                    string versionId = $"v{Interlocked.Increment(ref _versionCounter)}";
                    versions.Add(new FakeS3Entry(versionId, payload, metadata, DateTime.UtcNow));

                    return new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK, VersionId = versionId };
                });

            mock.Setup(s3 => s3.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((GetObjectRequest req, CancellationToken _) =>
                {
                    if (!Objects.TryGetValue((req.BucketName, req.Key), out List<FakeS3Entry>? versions) || versions.Count == 0)
                    {
                        throw new AmazonS3Exception("No Such Key") { ErrorCode = "NoSuchKey", StatusCode = HttpStatusCode.NotFound };
                    }

                    FakeS3Entry? entry = req.VersionId is null
                        ? versions.LastOrDefault(v => !v.IsDeleteMarker)
                        : versions.FirstOrDefault(v => v.VersionId == req.VersionId);

                    if (entry is null)
                    {
                        throw new AmazonS3Exception("No Such Key") { ErrorCode = "NoSuchKey", StatusCode = HttpStatusCode.NotFound };
                    }

                    GetObjectResponse response = new()
                    {
                        BucketName = req.BucketName,
                        Key = req.Key,
                        VersionId = entry.VersionId,
                        LastModified = entry.LastModified,
                        ResponseStream = new MemoryStream(entry.Data, writable: false),
                    };

                    foreach ((string k, string v) in entry.Metadata)
                    {
                        response.Metadata[k] = v;
                    }

                    return response;
                });

            mock.Setup(s3 => s3.ListVersionsAsync(It.IsAny<ListVersionsRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((ListVersionsRequest req, CancellationToken _) =>
                {
                    List<S3ObjectVersion> matching = [];
                    foreach (((string bucket, string key), List<FakeS3Entry> entries) in Objects)
                    {
                        if (bucket == req.BucketName && (string.IsNullOrEmpty(req.Prefix) || key.StartsWith(req.Prefix, StringComparison.Ordinal)))
                        {
                            foreach (FakeS3Entry entry in entries)
                            {
                                matching.Add(new S3ObjectVersion
                                {
                                    BucketName = bucket,
                                    Key = key,
                                    VersionId = entry.VersionId,
                                    IsDeleteMarker = entry.IsDeleteMarker,
                                });
                            }
                        }
                    }

                    return new ListVersionsResponse { Versions = matching, IsTruncated = false };
                });

            mock.Setup(s3 => s3.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((ListObjectsV2Request req, CancellationToken _) =>
                {
                    List<S3Object> matching = [];
                    foreach (((string bucket, string key), List<FakeS3Entry> entries) in Objects)
                    {
                        if (bucket == req.BucketName
                            && entries.Any(e => !e.IsDeleteMarker)
                            && (string.IsNullOrEmpty(req.Prefix) || key.StartsWith(req.Prefix, StringComparison.Ordinal)))
                        {
                            matching.Add(new S3Object { BucketName = bucket, Key = key });
                        }
                    }

                    return new ListObjectsV2Response { S3Objects = matching, IsTruncated = false };
                });

            mock.Setup(s3 => s3.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((DeleteObjectRequest req, CancellationToken _) =>
                {
                    if (Objects.TryGetValue((req.BucketName, req.Key), out List<FakeS3Entry>? versions))
                    {
                        if (req.VersionId is not null)
                        {
                            versions.RemoveAll(v => v.VersionId == req.VersionId);
                        }
                        else
                        {
                            versions.Clear();
                        }

                        if (versions.Count == 0)
                        {
                            Objects.Remove((req.BucketName, req.Key));
                        }
                    }

                    return new DeleteObjectResponse { HttpStatusCode = HttpStatusCode.NoContent };
                });

            return mock;
        }
    }

    [TestMethod]
    [DataRow(EncryptionAlgorithm.Aes256Cbc, false)]
    [DataRow(EncryptionAlgorithm.Aes256Cbc, true)]
    [DataRow(EncryptionAlgorithm.Aes256Gcm, false)]
    [DataRow(EncryptionAlgorithm.Aes256Gcm, true)]
    public async Task S3ObjectSymmetricEncryption_RoundTrip_EncryptsInS3AndDecryptsCleanly(
        EncryptionAlgorithm algorithm,
        bool useFileCache)
    {
        FakeS3Backend backend = new();
        backend.Buckets["test-bucket"] = VersionStatus.Enabled;
        Mock<IAmazonS3> s3Mock = backend.CreateMock();

        byte[] plaintext = Prng.GetRandomBytes(256);
        SymmetricEncryptionSecretKeyPassword password = new("TestPassword", 1, Prng.GetRandomBytes(32));
        SymmetricEncryptionCredential encCred = new(password, keyIterations: 2000, algorithm, HashAlgorithmName.SHA256);

        string? cacheDir = useFileCache
            ? Path.Combine(Path.GetTempPath(), $"s3-enc-cache-{Guid.NewGuid():N}")
            : null;

        try
        {
            const string objectKey = "encrypted/blob-1";
            using (MemoryStream inputStream = new(plaintext))
            using (PutObjectTransaction putTx = new("test-bucket", objectKey, inputStream, encCred, s3Mock.Object, cacheDir))
            {
                await putTx.ExecuteAsync();
            }

            // Confirm the temp cache directory has no leftover files
            if (cacheDir is not null)
            {
                Assert.IsEmpty(Directory.GetFiles(cacheDir));
            }

            // Confirm data stored in S3 is actually encrypted (not equal to plaintext)
            byte[] storedBytes = backend.Objects[("test-bucket", objectKey)][0].Data;
            CollectionAssert.AreNotEqual(plaintext, storedBytes);

            // Download & decrypt
            await using GetObjectTransaction getTx = new("test-bucket", objectKey, [password], s3Mock.Object);
            await getTx.ExecuteAsync();

            using MemoryStream outputStream = new();
            await getTx.ResponseStream!.CopyToAsync(outputStream);
            CollectionAssert.AreEqual(plaintext, outputStream.ToArray());
        }
        finally
        {
            if (cacheDir is not null && Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task S3CredentialStore_BucketCreationAndValidation_EnforcesRules()
    {
        FakeS3Backend backend = new();
        backend.Buckets["unversioned-bucket"] = VersionStatus.Off;
        backend.AccessDeniedBuckets.Add("other-account-bucket");
        Mock<IAmazonS3> s3Mock = backend.CreateMock();

        SymmetricEncryptionSecretKeyPassword password = new("StoreKey", 1, Prng.GetRandomBytes(32));
        SymmetricEncryptionCredential encCred = new(password, keyIterations: 1000, EncryptionAlgorithm.Aes256Gcm);

        // 1. Non-existent bucket sets BucketExists = false, then CreateBucketAsync creates + enables versioning
        using S3CredentialStore<UsernamePasswordCredential> store1 = await S3CredentialStore<UsernamePasswordCredential>.CreateAsync(
            "new-cred-bucket",
            [password],
            encCred,
            s3Mock.Object);

        Assert.IsFalse(store1.BucketExists);
        await store1.CreateBucketAsync();
        Assert.IsTrue(store1.BucketExists);
        Assert.AreEqual(VersionStatus.Enabled, backend.Buckets["new-cred-bucket"]);

        // 2. Existing bucket without versioning throws S3BucketVersioningNotEnabled
        S3CredentialStoreException noVersioningEx = await Assert.ThrowsExactlyAsync<S3CredentialStoreException>(
            () => S3CredentialStore<UsernamePasswordCredential>.CreateAsync("unversioned-bucket", [password], encCred, s3Mock.Object));
        Assert.AreEqual(S3CredentialStoreExceptionReason.S3BucketVersioningNotEnabled, noVersioningEx.Reason);

        // 3. Bucket owned by another account throws S3BucketAccessDenied
        S3CredentialStoreException accessDeniedEx = await Assert.ThrowsExactlyAsync<S3CredentialStoreException>(
            () => S3CredentialStore<UsernamePasswordCredential>.CreateAsync("other-account-bucket", [password], encCred, s3Mock.Object));
        Assert.AreEqual(S3CredentialStoreExceptionReason.S3BucketAccessDenied, accessDeniedEx.Reason);

        // 4. CreateBucketAsync on an already-existing bucket throws S3BucketAlreadyExists
        S3CredentialStoreException alreadyExistsEx = await Assert.ThrowsExactlyAsync<S3CredentialStoreException>(
            () => store1.CreateBucketAsync());
        Assert.AreEqual(S3CredentialStoreExceptionReason.S3BucketAlreadyExists, alreadyExistsEx.Reason);
    }

    [TestMethod]
    public async Task S3CredentialStore_StoreReadVersionsListAndRemove_WorksEndToEnd()
    {
        FakeS3Backend backend = new();
        backend.Buckets["cred-store-bucket"] = VersionStatus.Enabled;
        Mock<IAmazonS3> s3Mock = backend.CreateMock();

        SymmetricEncryptionSecretKeyPassword password = new("StoreKey", 1, Prng.GetRandomBytes(32));
        SymmetricEncryptionCredential encCred = new(password, keyIterations: 1000, EncryptionAlgorithm.Aes256Gcm);

        using S3CredentialStore<UsernamePasswordCredential> store = await S3CredentialStore<UsernamePasswordCredential>.CreateAsync(
            "cred-store-bucket",
            [password],
            encCred,
            s3Mock.Object);

        await store.StoreCredentialAsync(new UsernamePasswordCredential("admin", "secret-v1", "ProdDb", 1));
        await store.StoreCredentialAsync(new UsernamePasswordCredential("admin", "secret-v2", "ProdDb", 2));
        await store.StoreCredentialAsync(new UsernamePasswordCredential("service", "other-secret", "ProdDbBackup", 1));

        // Ensure stored bytes are encrypted (plaintext password does not appear in raw S3 bytes)
        byte[] rawStored = backend.Objects[("cred-store-bucket", "UsernamePasswordCredential/ProdDb")][0].Data;
        Assert.DoesNotContain("secret-v1", System.Text.Encoding.UTF8.GetString(rawStored));

        // Read latest
        StoredCredential<UsernamePasswordCredential> latest = await store.ReadLatestFromStoreAsync("ProdDb");
        Assert.AreEqual(2, latest.Credential.Version);
        Assert.AreEqual("secret-v2", latest.Credential.Password);

        // Read specific version
        StoredCredential<UsernamePasswordCredential> v1 = await store.ReadVersionFromStoreAsync("ProdDb", 1);
        Assert.AreEqual("secret-v1", v1.Credential.Password);

        // Read all versions (must not accidentally include prefix-matching "ProdDbBackup")
        IReadOnlyList<StoredCredential<UsernamePasswordCredential>> versions = await store.ReadVersionsFromStoreAsync("ProdDb");
        Assert.HasCount(2, versions);

        // List credential names
        IReadOnlyList<string> names = await store.ListCredentialNamesAsync();
        CollectionAssert.AreEquivalent(new[] { "ProdDb", "ProdDbBackup" }, names.ToList());

        // Remove ProdDb and confirm ProdDbBackup remains
        await store.RemoveCredentialAsync("ProdDb");
        await Assert.ThrowsExactlyAsync<CredentialNotStoredException>(() => store.ReadLatestFromStoreAsync("ProdDb"));
        StoredCredential<UsernamePasswordCredential> backup = await store.ReadLatestFromStoreAsync("ProdDbBackup");
        Assert.AreEqual("other-secret", backup.Credential.Password);
    }

    [TestMethod]
    public async Task IamCredentialsAndTransactions_WorkCorrectly()
    {
        UserCredential validUser = new("AKIAIOSFODNN7EXAMPLE", "super-secret", "IamUser", 1);
        Assert.IsTrue(validUser.IsProper());
        Assert.IsInstanceOfType<BasicAWSCredentials>(validUser.GetAwsCredentials());

        UserCredential invalidUser = new("AKIAIOSFODNN7EXAMPLE", " ", "IamUser", 1);
        Assert.IsFalse(invalidUser.IsProper());

        Mock<IAmazonIdentityManagementService> iamMock = new();
        iamMock.Setup(c => c.ListAccessKeysAsync(It.IsAny<ListAccessKeysRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListAccessKeysResponse
            {
                AccessKeyMetadata =
                [
                    new AccessKeyMetadata { AccessKeyId = "AKIAIOSFODNN7EXAMPLE", Status = StatusType.Active },
                ],
            });

        CredentialCheckerResult activeResult = await UserCredential.CurrentnessCheckerAsync(validUser, iamMock.Object);
        Assert.IsTrue(activeResult.Result);

        UserCredential unknownUser = new("AKIAUNKNOWN999999999", "super-secret", "OtherUser", 1);
        CredentialCheckerResult inactiveResult = await UserCredential.CurrentnessCheckerAsync(unknownUser, iamMock.Object);
        Assert.IsFalse(inactiveResult.Result);

        // TemporaryCredential constructor bug fix verification
        TemporaryCredential tempCred = new("Ec2Role", "ASIAKEY", "ASIASECRET", "ASIATOKEN");
        Assert.IsTrue(tempCred.IsProper());
        Assert.AreEqual("ASIAKEY", tempCred.Key);
        Assert.AreEqual("ASIASECRET", tempCred.Secret);
        Assert.AreEqual("ASIATOKEN", tempCred.Token);
        Assert.IsInstanceOfType<SessionAWSCredentials>(tempCred.GetAwsCredentials());
    }

    [TestMethod]
    public async Task InstanceProfileCredentialStore_ReadsRolesAndRejectsWrites()
    {
        InstanceProfileCredentialStore store = new(
            _ => Task.FromResult<IReadOnlyList<string>>(["AppServerRole"]),
            (role, _) => Task.FromResult(
                new StoredCredential<TemporaryCredential>(
                    new TemporaryCredential(role, "ASIAKEY", "ASIASECRET", "ASIATOKEN"),
                    DateTimeOffset.UtcNow)));

        IReadOnlyList<string> roles = await store.ListCredentialNamesAsync();
        CollectionAssert.AreEqual(new[] { "AppServerRole" }, roles.ToList());

        StoredCredential<TemporaryCredential> fetched = await store.ReadLatestFromStoreAsync("AppServerRole");
        Assert.AreEqual("AppServerRole", fetched.Credential.Name);
        Assert.IsTrue(fetched.Credential.IsProper());

        await Assert.ThrowsExactlyAsync<NotSupportedException>(() => store.ReadVersionFromStoreAsync("AppServerRole", 1));
        await Assert.ThrowsExactlyAsync<NotSupportedException>(() => store.ReadVersionsFromStoreAsync("AppServerRole"));
        await Assert.ThrowsExactlyAsync<NotSupportedException>(() => store.RemoveCredentialAsync("AppServerRole"));
        await Assert.ThrowsExactlyAsync<NotSupportedException>(() => store.StoreCredentialAsync(fetched.Credential));
    }
}
