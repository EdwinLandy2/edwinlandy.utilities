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

using System.Buffers.Text;
using System.Text;
using EdwinLandy.Utilities.Serialization;

namespace EdwinLandy.Utilities.CredentialManagement;

/// <summary>
/// File-system-backed implementation of <see cref="ICredentialCache{T}"/> storing JSON-serialized credentials
/// inside a per-type subdirectory.
/// </summary>
/// <typeparam name="T">The credential type to cache.</typeparam>
public sealed class FileSystemCredentialCache<T> : ICredentialCache<T>
    where T : Credential
{
    private readonly DirectoryInfo _cacheTypeDirectory;

    /// <summary>
    /// Gets the full path of the directory storing cached credentials of type <typeparamref name="T"/>.
    /// </summary>
    public string CacheDirectoryPath => _cacheTypeDirectory.FullName;

    /// <summary>
    /// Initializes a new <see cref="FileSystemCredentialCache{T}"/> rooted at <paramref name="cacheDirectory"/>.
    /// </summary>
    /// <param name="cacheDirectory">The base cache directory path.</param>
    public FileSystemCredentialCache(string cacheDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheDirectory);

        DirectoryInfo cacheDir = new(cacheDirectory);
        if (!cacheDir.Exists)
        {
            cacheDir.Create();
        }

        DirectoryInfo subDir = new(Path.Combine(cacheDir.FullName, typeof(T).Name));
        if (!subDir.Exists)
        {
            subDir.Create();
        }

        _cacheTypeDirectory = subDir;
    }

    /// <inheritdoc />
    public async Task CacheCredentialAsync(T credential, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(credential);

        string filePath = GetFilePath(credential.Name, credential.Version);
        await Json<T>.ToFileAsync(credential, filePath, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task DeleteCachedCredentialsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (FileInfo file in _cacheTypeDirectory.GetFiles("*.json"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            file.Delete();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> IsCachedAsync(string name, int version, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(File.Exists(GetFilePath(name, version)));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CachedCredential<T>>> ReadAllFromCacheAsync(CancellationToken cancellationToken = default)
    {
        FileInfo[] files = _cacheTypeDirectory.GetFiles("*.json");
        if (files.Length == 0)
        {
            throw new CredentialNotCachedException("all names", typeof(T));
        }

        List<CachedCredential<T>> credList = new(files.Length);
        foreach (FileInfo file in files)
        {
            T credential = await Json<T>.FromFileAsync(file.FullName, cancellationToken: cancellationToken).ConfigureAwait(false);
            credList.Add(new CachedCredential<T>(credential, new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero)));
        }

        return credList;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CachedCredential<T>>> ReadAllFromCacheAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        string prefix = $"{EncodeName(name)}-";
        FileInfo[] files = _cacheTypeDirectory.GetFiles($"{prefix}*.json");
        if (files.Length == 0)
        {
            throw new CredentialNotCachedException(name, typeof(T));
        }

        List<CachedCredential<T>> credList = new(files.Length);
        foreach (FileInfo file in files)
        {
            T credential = await Json<T>.FromFileAsync(file.FullName, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (string.Equals(credential.Name, name, StringComparison.Ordinal))
            {
                credList.Add(new CachedCredential<T>(credential, new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero)));
            }
        }

        if (credList.Count == 0)
        {
            throw new CredentialNotCachedException(name, typeof(T));
        }

        return credList;
    }

    /// <inheritdoc />
    public async Task<CachedCredential<T>> ReadFromCacheAsync(string name, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CachedCredential<T>> allVersions = await ReadAllFromCacheAsync(name, cancellationToken).ConfigureAwait(false);
        return allVersions.Max() ?? throw new CredentialNotCachedException(name, typeof(T));
    }

    /// <inheritdoc />
    public async Task<CachedCredential<T>> ReadFromCacheAsync(string name, int version, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);

        FileInfo fileInfo = new(GetFilePath(name, version));
        if (!fileInfo.Exists)
        {
            throw new CredentialNotCachedException(name, typeof(T), version);
        }

        T credential = await Json<T>.FromFileAsync(fileInfo.FullName, cancellationToken: cancellationToken).ConfigureAwait(false);
        return new CachedCredential<T>(credential, new DateTimeOffset(fileInfo.LastWriteTimeUtc, TimeSpan.Zero));
    }

    private string GetFilePath(string name, int version) =>
        Path.Combine(_cacheTypeDirectory.FullName, $"{EncodeName(name)}-{version}.json");

    private static string EncodeName(string name) =>
        Base64Url.EncodeToString(Encoding.UTF8.GetBytes(name));
}
