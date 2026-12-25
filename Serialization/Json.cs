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
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EdwinLandy.Utilities.Serialization;

/// <summary>
/// Provides JSON serialization and deserialization helpers for type <typeparamref name="T"/>
/// backed by <see cref="System.Text.Json"/>.
/// </summary>
/// <typeparam name="T">The type to serialize or deserialize.</typeparam>
public static class Json<T>
{
    /// <summary>
    /// Gets the default <see cref="JsonSerializerOptions"/> used when none are explicitly provided.
    /// </summary>
    public static JsonSerializerOptions DefaultOptions { get; } = CreateDefaultOptions();

    private static JsonSerializerOptions CreateDefaultOptions()
    {
        JsonSerializerOptions options = new()
        {
            PropertyNameCaseInsensitive = true,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    /// <summary>
    /// Deserializes a JSON payload from a stream into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <param name="serializedObject">The readable stream containing UTF-8 JSON.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <returns>The deserialized instance of <typeparamref name="T"/>.</returns>
    public static T FromStream(Stream serializedObject, JsonSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(serializedObject);

        return JsonSerializer.Deserialize<T>(serializedObject, options ?? DefaultOptions)
            ?? throw new JsonException($"Deserializing JSON stream to {typeof(T).Name} returned null.");
    }

    /// <summary>
    /// Asynchronously deserializes a JSON payload from a stream into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <param name="serializedObject">The readable stream containing UTF-8 JSON.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The deserialized instance of <typeparamref name="T"/>.</returns>
    public static async Task<T> FromStreamAsync(
        Stream serializedObject,
        JsonSerializerOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(serializedObject);

        return await JsonSerializer.DeserializeAsync<T>(serializedObject, options ?? DefaultOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new JsonException($"Deserializing JSON stream to {typeof(T).Name} returned null.");
    }

    /// <summary>
    /// Deserializes a JSON file into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <param name="path">The path to the JSON file.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <returns>The deserialized instance of <typeparamref name="T"/>.</returns>
    public static T FromFile(string path, JsonSerializerOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        using FileStream fs = File.OpenRead(path);
        return FromStream(fs, options);
    }

    /// <summary>
    /// Asynchronously deserializes a JSON file into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <param name="path">The path to the JSON file.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The deserialized instance of <typeparamref name="T"/>.</returns>
    public static async Task<T> FromFileAsync(
        string path,
        JsonSerializerOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        await using FileStream fs = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);
        return await FromStreamAsync(fs, options, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Deserializes a UTF-8 JSON byte span into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <param name="serializedObject">The UTF-8 encoded JSON bytes.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <returns>The deserialized instance of <typeparamref name="T"/>.</returns>
    public static T FromBytes(ReadOnlySpan<byte> serializedObject, JsonSerializerOptions? options = null) =>
        JsonSerializer.Deserialize<T>(serializedObject, options ?? DefaultOptions)
            ?? throw new JsonException($"Deserializing JSON bytes to {typeof(T).Name} returned null.");

    /// <summary>
    /// Deserializes a Base64-encoded UTF-8 JSON string into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <param name="serializedObject">The Base64-encoded JSON string.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <returns>The deserialized instance of <typeparamref name="T"/>.</returns>
    public static T FromBase64String(string serializedObject, JsonSerializerOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serializedObject);
        return FromBytes(Convert.FromBase64String(serializedObject), options);
    }

    /// <summary>
    /// Deserializes a JSON string into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <param name="serializedObject">The JSON string.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <returns>The deserialized instance of <typeparamref name="T"/>.</returns>
    public static T FromUtf8String(string serializedObject, JsonSerializerOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serializedObject);

        return JsonSerializer.Deserialize<T>(serializedObject, options ?? DefaultOptions)
            ?? throw new JsonException($"Deserializing JSON string to {typeof(T).Name} returned null.");
    }

    /// <summary>
    /// Serializes an object as UTF-8 JSON into the specified stream and rewinds the stream if seekable.
    /// </summary>
    /// <param name="objectToSerialize">The object to serialize.</param>
    /// <param name="destination">The writable stream that receives the serialized JSON.</param>
    /// <param name="options">Optional serializer options.</param>
    public static void ToStream(T objectToSerialize, Stream destination, JsonSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(destination);

        JsonSerializer.Serialize(destination, objectToSerialize, options ?? DefaultOptions);
        if (destination.CanSeek)
        {
            destination.Position = 0;
        }
    }

    /// <summary>
    /// Asynchronously serializes an object as UTF-8 JSON into the specified stream and rewinds the stream if seekable.
    /// </summary>
    /// <param name="objectToSerialize">The object to serialize.</param>
    /// <param name="destination">The writable stream that receives the serialized JSON.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    public static async Task ToStreamAsync(
        T objectToSerialize,
        Stream destination,
        JsonSerializerOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);

        await JsonSerializer.SerializeAsync(destination, objectToSerialize, options ?? DefaultOptions, cancellationToken)
            .ConfigureAwait(false);
        if (destination.CanSeek)
        {
            destination.Position = 0;
        }
    }

    /// <summary>
    /// Serializes an object as UTF-8 JSON and writes it to the specified file.
    /// </summary>
    /// <param name="objectToSerialize">The object to serialize.</param>
    /// <param name="filePath">The destination file path.</param>
    /// <param name="options">Optional serializer options.</param>
    public static void ToFile(T objectToSerialize, string filePath, JsonSerializerOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        using FileStream fs = File.Create(filePath);
        JsonSerializer.Serialize(fs, objectToSerialize, options ?? DefaultOptions);
    }

    /// <summary>
    /// Asynchronously serializes an object as UTF-8 JSON and writes it to the specified file.
    /// </summary>
    /// <param name="objectToSerialize">The object to serialize.</param>
    /// <param name="filePath">The destination file path.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    public static async Task ToFileAsync(
        T objectToSerialize,
        string filePath,
        JsonSerializerOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        await using FileStream fs = new(filePath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 4096, useAsync: true);
        await JsonSerializer.SerializeAsync(fs, objectToSerialize, options ?? DefaultOptions, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Serializes an object to UTF-8 JSON bytes.
    /// </summary>
    /// <param name="objectToSerialize">The object to serialize.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <returns>The UTF-8 encoded JSON bytes.</returns>
    public static byte[] GetBytes(T objectToSerialize, JsonSerializerOptions? options = null) =>
        JsonSerializer.SerializeToUtf8Bytes(objectToSerialize, options ?? DefaultOptions);

    /// <summary>
    /// Serializes an object to a Base64-encoded UTF-8 JSON string.
    /// </summary>
    /// <param name="objectToSerialize">The object to serialize.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <returns>The Base64-encoded JSON string.</returns>
    public static string GetBase64String(T objectToSerialize, JsonSerializerOptions? options = null) =>
        Convert.ToBase64String(GetBytes(objectToSerialize, options));

    /// <summary>
    /// Serializes an object to a JSON string.
    /// </summary>
    /// <param name="objectToSerialize">The object to serialize.</param>
    /// <param name="options">Optional serializer options.</param>
    /// <returns>The JSON string.</returns>
    public static string GetUtf8String(T objectToSerialize, JsonSerializerOptions? options = null) =>
        Encoding.UTF8.GetString(GetBytes(objectToSerialize, options));
}
