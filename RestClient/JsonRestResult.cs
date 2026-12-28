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

using System.Text.Json;
using EdwinLandy.Utilities.Serialization;

namespace EdwinLandy.Utilities.RestClient;

/// <summary>
/// A JSON REST API result that deserializes responses using <see cref="Json{T}.FromUtf8String"/>.
/// </summary>
/// <typeparam name="TData">The response data object modeled for the target REST API.</typeparam>
public class JsonRestResult<TData> : RestResultBase<TData>
{
    /// <summary>
    /// Gets or sets optional <see cref="JsonSerializerOptions"/> used when deserializing JSON responses.
    /// When <see langword="null"/>, <see cref="Json{T}.DefaultOptions"/> is used.
    /// </summary>
    public JsonSerializerOptions? SerializerOptions { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonRestResult{TData}"/> class.
    /// </summary>
    public JsonRestResult()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonRestResult{TData}"/> class with custom serializer options.
    /// </summary>
    /// <param name="serializerOptions">Optional JSON serializer options.</param>
    public JsonRestResult(JsonSerializerOptions? serializerOptions)
    {
        SerializerOptions = serializerOptions;
    }

    /// <inheritdoc />
    protected override TData? DeserializeBody(string rawBody) =>
        Json<TData>.FromUtf8String(rawBody.TrimStart('\uFEFF'), SerializerOptions);

    /// <summary>
    /// Deserializes <see cref="RestResultBase{TData}.RawBody"/> into <typeparamref name="TError"/> using
    /// <see cref="Json{T}.FromUtf8String"/>, returning <see langword="default"/> when the raw body is empty.
    /// </summary>
    /// <typeparam name="TError">The target type to deserialize <see cref="RestResultBase{TData}.RawBody"/> into.</typeparam>
    /// <param name="options">Optional serializer options; defaults to <see cref="SerializerOptions"/>.</param>
    /// <returns>The deserialized error object, or <see langword="default"/> if no raw body is present.</returns>
    public TError? DeserializeRawBodyAs<TError>(JsonSerializerOptions? options = null) =>
        string.IsNullOrWhiteSpace(RawBody)
            ? default
            : Json<TError>.FromUtf8String(RawBody.TrimStart('\uFEFF'), options ?? SerializerOptions);
}
