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

namespace EdwinLandy.Utilities.RestClient;

/// <summary>
/// Base class inheriting from <see cref="HttpClient"/> that executes <see cref="RestRequestBase{TData}"/>
/// instances and populates typed <see cref="RestResultBase{TData}"/> results.
/// </summary>
public abstract class RestHttpClientBase : HttpClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RestHttpClientBase"/> class.
    /// </summary>
    /// <param name="baseAddress">The base address for relative request URIs.</param>
    /// <param name="timeout">Optional HTTP request timeout (defaults to 30 seconds).</param>
    protected RestHttpClientBase(Uri baseAddress, TimeSpan? timeout = null)
        : base()
    {
        ArgumentNullException.ThrowIfNull(baseAddress);

        BaseAddress = baseAddress;
        Timeout = timeout ?? TimeSpan.FromSeconds(30);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RestHttpClientBase"/> class with a custom <see cref="HttpMessageHandler"/>.
    /// </summary>
    /// <param name="handler">The HTTP handler stack to use for sending requests.</param>
    /// <param name="baseAddress">The base address for relative request URIs.</param>
    /// <param name="disposeHandler"><see langword="true"/> if the inner handler should be disposed by this client; otherwise <see langword="false"/>.</param>
    /// <param name="timeout">Optional HTTP request timeout (defaults to 30 seconds).</param>
    protected RestHttpClientBase(
        HttpMessageHandler handler,
        Uri baseAddress,
        bool disposeHandler = true,
        TimeSpan? timeout = null)
        : base(handler, disposeHandler)
    {
        ArgumentNullException.ThrowIfNull(baseAddress);

        BaseAddress = baseAddress;
        Timeout = timeout ?? TimeSpan.FromSeconds(30);
    }

    /// <summary>
    /// Allows subclasses to perform asynchronous per-request configuration (such as attaching authentication headers)
    /// before sending <paramref name="request"/>.
    /// </summary>
    /// <param name="request">The outgoing <see cref="HttpRequestMessage"/>.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    protected virtual Task ConfigureHttpRequestAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    /// <summary>
    /// Executes <paramref name="request"/> and populates a newly constructed <typeparamref name="TResult"/>.
    /// </summary>
    /// <typeparam name="TReqData">The request payload data type.</typeparam>
    /// <typeparam name="TResData">The response payload data type.</typeparam>
    /// <typeparam name="TResult">The concrete <see cref="RestResultBase{TData}"/> type to instantiate and populate.</typeparam>
    /// <param name="request">The REST request to execute.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The populated <typeparamref name="TResult"/>.</returns>
    public virtual Task<TResult> ExecuteAsync<TReqData, TResData, TResult>(
        RestRequestBase<TReqData> request,
        CancellationToken cancellationToken = default)
        where TResult : RestResultBase<TResData>, new() =>
        ExecuteAsync<TReqData, TResData, TResult>(request, new TResult(), cancellationToken);

    /// <summary>
    /// Executes <paramref name="request"/> and populates the supplied <paramref name="result"/> instance.
    /// </summary>
    /// <typeparam name="TReqData">The request payload data type.</typeparam>
    /// <typeparam name="TResData">The response payload data type.</typeparam>
    /// <typeparam name="TResult">The concrete <see cref="RestResultBase{TData}"/> type.</typeparam>
    /// <param name="request">The REST request to execute.</param>
    /// <param name="result">The result instance to populate.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The populated <paramref name="result"/>.</returns>
    public virtual async Task<TResult> ExecuteAsync<TReqData, TResData, TResult>(
        RestRequestBase<TReqData> request,
        TResult result,
        CancellationToken cancellationToken = default)
        where TResult : RestResultBase<TResData>
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(result);

        using HttpRequestMessage httpRequest = request.ToHttpRequestMessage();
        await ConfigureHttpRequestAsync(httpRequest, cancellationToken).ConfigureAwait(false);
        using HttpResponseMessage response = await SendAsync(httpRequest, cancellationToken).ConfigureAwait(false);
        string rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        result.Populate(response, rawBody);
        return result;
    }

    /// <summary>
    /// Convenience overload that executes <paramref name="request"/> and populates a new <see cref="JsonRestResult{TData}"/>.
    /// </summary>
    /// <typeparam name="TReqData">The request payload data type.</typeparam>
    /// <typeparam name="TResData">The response payload data type.</typeparam>
    /// <param name="request">The REST request to execute.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The populated <see cref="JsonRestResult{TData}"/>.</returns>
    public virtual Task<JsonRestResult<TResData>> ExecuteJsonAsync<TReqData, TResData>(
        RestRequestBase<TReqData> request,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync<TReqData, TResData, JsonRestResult<TResData>>(request, cancellationToken);
}
