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

namespace EdwinLandy.Utilities.RestClient;

/// <summary>
/// Exception thrown when a REST HTTP response indicates failure and includes captured response details.
/// </summary>
public sealed class RestHttpException : HttpRequestException
{
    /// <summary>
    /// Gets the raw UTF-8 response body returned with the error, if available.
    /// </summary>
    public string? RawContent { get; }

    /// <summary>
    /// Gets the combined HTTP response and content headers returned with the error.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Headers { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="RestHttpException"/> class.
    /// </summary>
    public RestHttpException()
    {
        Headers = CreateEmptyHeaders();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RestHttpException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    public RestHttpException(string message)
        : base(message)
    {
        Headers = CreateEmptyHeaders();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RestHttpException"/> class with a specified error message
    /// and a reference to the inner exception that is the cause of this exception.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    public RestHttpException(string message, Exception innerException)
        : base(message, innerException)
    {
        Headers = CreateEmptyHeaders();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RestHttpException"/> class with captured HTTP response details.
    /// </summary>
    /// <param name="statusCode">The HTTP status code returned by the server.</param>
    /// <param name="reasonPhrase">The HTTP reason phrase returned by the server, if present.</param>
    /// <param name="rawContent">The raw response body text, if captured.</param>
    /// <param name="headers">The combined HTTP response and content headers, if available.</param>
    /// <param name="innerException">An optional inner exception.</param>
    public RestHttpException(
        HttpStatusCode statusCode,
        string? reasonPhrase = null,
        string? rawContent = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? headers = null,
        Exception? innerException = null)
        : base(FormatMessage(statusCode, reasonPhrase, rawContent), innerException, statusCode)
    {
        RawContent = rawContent;
        Headers = headers ?? CreateEmptyHeaders();
    }

    private static Dictionary<string, IReadOnlyList<string>> CreateEmptyHeaders() =>
        new(StringComparer.OrdinalIgnoreCase);

    private static string FormatMessage(HttpStatusCode statusCode, string? reasonPhrase, string? rawContent)
    {
        string reason = string.IsNullOrWhiteSpace(reasonPhrase) ? statusCode.ToString() : reasonPhrase;
        string baseMessage = $"HTTP request failed with status code {(int)statusCode} ({reason}).";

        return string.IsNullOrWhiteSpace(rawContent)
            ? baseMessage
            : $"{baseMessage} Response body: {rawContent}";
    }
}
