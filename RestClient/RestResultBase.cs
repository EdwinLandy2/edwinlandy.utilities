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
using System.Net.Http.Headers;

namespace EdwinLandy.Utilities.RestClient;

/// <summary>
/// Base class representing a REST API response with HTTP metadata, raw response text,
/// and a strongly-typed payload deserialized by concrete format subclasses.
/// </summary>
/// <typeparam name="TData">The response data object modeled for the target REST API.</typeparam>
public abstract class RestResultBase<TData>
{
    /// <summary>
    /// Gets the HTTP status code returned by the server.
    /// </summary>
    public HttpStatusCode StatusCode { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether the HTTP response reported a successful 2xx status code.
    /// </summary>
    public bool IsSuccess { get; internal set; }

    /// <summary>
    /// Gets the HTTP reason phrase returned by the server, if present.
    /// </summary>
    public string? ReasonPhrase { get; internal set; }

    /// <summary>
    /// Gets the combined HTTP response and content headers.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Headers { get; internal set; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the raw response body text, or <see langword="null"/> if the response body was empty.
    /// </summary>
    public string? RawBody { get; internal set; }

    /// <summary>
    /// Gets a human-readable error message when <see cref="IsSuccess"/> is <see langword="false"/>.
    /// </summary>
    public string? ErrorMessage { get; internal set; }

    /// <summary>
    /// Gets or sets the deserialized response data object.
    /// </summary>
    public TData? Data { get; protected set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="RestResultBase{TData}"/> class.
    /// </summary>
    protected RestResultBase()
    {
    }

    /// <summary>
    /// Populates this result from the received <see cref="HttpResponseMessage"/> and its raw response body string.
    /// </summary>
    /// <param name="response">The HTTP response message.</param>
    /// <param name="rawBody">The raw response body string read from <paramref name="response"/>.</param>
    public virtual void Populate(HttpResponseMessage response, string? rawBody)
    {
        ArgumentNullException.ThrowIfNull(response);

        StatusCode = response.StatusCode;
        IsSuccess = response.IsSuccessStatusCode;
        ReasonPhrase = response.ReasonPhrase;
        Headers = CaptureHeaders(response);
        RawBody = string.IsNullOrEmpty(rawBody) ? null : rawBody;
        ErrorMessage = null;
        Data = default;

        if (IsSuccess &&
            response.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.NotModified) &&
            !string.IsNullOrWhiteSpace(rawBody))
        {
            Data = DeserializeBody(rawBody);
        }
        else if (!IsSuccess)
        {
            string reason = string.IsNullOrWhiteSpace(response.ReasonPhrase) ? StatusCode.ToString() : response.ReasonPhrase;
            ErrorMessage = string.IsNullOrWhiteSpace(rawBody)
                ? $"HTTP {(int)StatusCode} ({reason})"
                : $"HTTP {(int)StatusCode} ({reason}): {rawBody}";
        }
    }

    /// <summary>
    /// Deserializes a non-empty successful response body into <typeparamref name="TData"/>.
    /// </summary>
    /// <param name="rawBody">The raw response body text.</param>
    /// <returns>The deserialized data object.</returns>
    protected abstract TData? DeserializeBody(string rawBody);

    /// <summary>
    /// Throws a <see cref="RestHttpException"/> if <see cref="IsSuccess"/> is <see langword="false"/>.
    /// </summary>
    /// <exception cref="RestHttpException">Thrown when the response did not indicate success.</exception>
    public void EnsureSuccessStatusCode()
    {
        if (!IsSuccess)
        {
            throw new RestHttpException(StatusCode, ReasonPhrase, RawBody, Headers);
        }
    }

    private static Dictionary<string, IReadOnlyList<string>> CaptureHeaders(HttpResponseMessage response)
    {
        Dictionary<string, List<string>> collected = new(StringComparer.OrdinalIgnoreCase);

        AddHeaders(collected, response.Headers);
        AddHeaders(collected, response.Content.Headers);

        Dictionary<string, IReadOnlyList<string>> result = new(collected.Count, StringComparer.OrdinalIgnoreCase);
        foreach ((string key, List<string> values) in collected)
        {
            result[key] = values.AsReadOnly();
        }

        return result;
    }

    private static void AddHeaders(Dictionary<string, List<string>> target, HttpHeaders source)
    {
        foreach ((string key, IEnumerable<string> values) in source)
        {
            if (!target.TryGetValue(key, out List<string>? list))
            {
                list = [];
                target[key] = list;
            }

            list.AddRange(values);
        }
    }
}
