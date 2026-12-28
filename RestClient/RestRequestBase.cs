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

namespace EdwinLandy.Utilities.RestClient;

/// <summary>
/// Base class representing a REST API request with a typed payload and pluggable body serialization format.
/// </summary>
/// <typeparam name="TData">The request data object modeled for the target REST API.</typeparam>
public abstract class RestRequestBase<TData>
{
    /// <summary>
    /// Gets the relative or absolute endpoint path for this request.
    /// </summary>
    public string Endpoint { get; }

    /// <summary>
    /// Gets the HTTP method for this request.
    /// </summary>
    public HttpMethod Method { get; }

    /// <summary>
    /// Gets or sets the strongly-typed payload data to serialize when sending a request body.
    /// </summary>
    public TData? Data { get; set; }

    /// <summary>
    /// Gets the query string parameters to append to <see cref="Endpoint"/>.
    /// Entries with <see langword="null"/> values or whitespace keys are ignored.
    /// </summary>
    public IDictionary<string, string?> QueryParameters { get; } = new Dictionary<string, string?>(StringComparer.Ordinal);

    /// <summary>
    /// Gets custom HTTP headers to attach to each outgoing <see cref="HttpRequestMessage"/>.
    /// </summary>
    public IDictionary<string, string> Headers { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the media type used for the serialized request body (for example, <c>"application/json"</c>).
    /// </summary>
    public abstract string MediaType { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="RestRequestBase{TData}"/> class.
    /// </summary>
    /// <param name="endpoint">The relative or absolute endpoint URI string.</param>
    /// <param name="method">The HTTP method for this request.</param>
    /// <param name="data">The optional request payload data.</param>
    protected RestRequestBase(string endpoint, HttpMethod method, TData? data = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        ArgumentNullException.ThrowIfNull(method);

        Endpoint = endpoint;
        Method = method;
        Data = data;
    }

    /// <summary>
    /// Serializes <see cref="Data"/> into the wire format expected by the endpoint.
    /// </summary>
    /// <returns>The serialized request body string.</returns>
    public abstract string SerializeBody();

    /// <summary>
    /// Builds the request <see cref="Uri"/> from <see cref="Endpoint"/> and <see cref="QueryParameters"/>,
    /// preserving any existing query string or URI fragment.
    /// </summary>
    /// <returns>A relative or absolute <see cref="Uri"/> for the HTTP request.</returns>
    public virtual Uri BuildRequestUri()
    {
        if (QueryParameters.Count == 0)
        {
            return new Uri(Endpoint, UriKind.RelativeOrAbsolute);
        }

        int fragmentIndex = Endpoint.IndexOf('#', StringComparison.Ordinal);
        string basePart = fragmentIndex >= 0 ? Endpoint[..fragmentIndex] : Endpoint;
        string fragmentPart = fragmentIndex >= 0 ? Endpoint[fragmentIndex..] : string.Empty;

        StringBuilder builder = new(basePart);
        bool hasQuery = basePart.Contains('?', StringComparison.Ordinal);

        foreach ((string key, string? value) in QueryParameters)
        {
            if (string.IsNullOrWhiteSpace(key) || value is null)
            {
                continue;
            }

            builder.Append(hasQuery ? '&' : '?');
            hasQuery = true;
            builder.Append(Uri.EscapeDataString(key));
            builder.Append('=');
            builder.Append(Uri.EscapeDataString(value));
        }

        builder.Append(fragmentPart);
        return new Uri(builder.ToString(), UriKind.RelativeOrAbsolute);
    }

    /// <summary>
    /// Creates a new <see cref="HttpRequestMessage"/> representing this request so the same
    /// <see cref="RestRequestBase{TData}"/> instance can be reused across multiple sends.
    /// </summary>
    /// <returns>A configured <see cref="HttpRequestMessage"/> ready to be sent.</returns>
    public virtual HttpRequestMessage ToHttpRequestMessage()
    {
        Uri requestUri = BuildRequestUri();

        StringContent? content = null;
        if (Data is not null && Method != HttpMethod.Get && Method != HttpMethod.Head)
        {
            content = new StringContent(SerializeBody(), Encoding.UTF8, MediaType);
        }

        HttpRequestMessage message = new(Method, requestUri)
        {
            Content = content,
        };

        foreach ((string key, string value) in Headers)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            if (!message.Headers.TryAddWithoutValidation(key, value) && message.Content is not null)
            {
                message.Content.Headers.TryAddWithoutValidation(key, value);
            }
        }

        return message;
    }
}
