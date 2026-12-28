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
/// A JSON REST API request that serializes <see cref="RestRequestBase{TData}.Data"/> using
/// <see cref="Json{T}.GetUtf8String"/>.
/// </summary>
/// <typeparam name="TData">The request data object modeled for the target REST API.</typeparam>
public class JsonRestRequest<TData> : RestRequestBase<TData>
{
    /// <inheritdoc />
    public override string MediaType => "application/json";

    /// <summary>
    /// Gets or sets optional <see cref="JsonSerializerOptions"/> used when serializing <see cref="RestRequestBase{TData}.Data"/>.
    /// When <see langword="null"/>, <see cref="Json{T}.DefaultOptions"/> is used.
    /// </summary>
    public JsonSerializerOptions? SerializerOptions { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonRestRequest{TData}"/> class.
    /// </summary>
    /// <param name="endpoint">The relative or absolute endpoint URI string.</param>
    /// <param name="method">The HTTP method for this request.</param>
    /// <param name="data">The optional request payload data.</param>
    /// <param name="serializerOptions">Optional JSON serializer options.</param>
    public JsonRestRequest(
        string endpoint,
        HttpMethod method,
        TData? data = default,
        JsonSerializerOptions? serializerOptions = null)
        : base(endpoint, method, data)
    {
        SerializerOptions = serializerOptions;
        Headers["Accept"] = "application/json";
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Thrown when <see cref="RestRequestBase{TData}.Data"/> is <see langword="null"/>.</exception>
    public override string SerializeBody() =>
        Data is null
            ? throw new InvalidOperationException($"Cannot serialize {GetType().Name} because Data is null.")
            : Json<TData>.GetUtf8String(Data, SerializerOptions);
}
