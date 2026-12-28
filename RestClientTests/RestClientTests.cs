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
using System.Text;
using System.Text.Json;
using EdwinLandy.Utilities.RestClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EdwinLandy.Utilities.RestClient.Tests;

[TestClass]
public sealed class RestClientTests
{
    public enum WidgetState
    {
        Active,
        Archived,
    }

    public sealed record CreateWidgetData(string Name, WidgetState State);
    public sealed record WidgetData(string Id, string Name, WidgetState State);
    public sealed record ApiError(string Code, string Message);

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastRequestBody { get; private set; }
        public int SendCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            SendCount++;
            LastRequest = request;
            if (request.Content is not null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }

            return await handler(request, cancellationToken).ConfigureAwait(false);
        }
    }

    private sealed class WidgetResult : JsonRestResult<WidgetData>
    {
        public ApiError? Error => IsSuccess ? null : DeserializeRawBodyAs<ApiError>();
    }

    private sealed class WidgetsApiClient : RestHttpClientBase
    {
        private readonly string? _bearerToken;

        public int ConfigureCount { get; private set; }

        public WidgetsApiClient(Uri baseAddress, HttpMessageHandler handler, string? bearerToken = null, TimeSpan? timeout = null)
            : base(handler, baseAddress, disposeHandler: false, timeout: timeout)
        {
            _bearerToken = bearerToken;
        }

        protected override Task ConfigureHttpRequestAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            ConfigureCount++;
            if (!string.IsNullOrWhiteSpace(_bearerToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _bearerToken);
            }

            return Task.CompletedTask;
        }

        public Task<WidgetResult> GetWidgetAsync(string id, CancellationToken cancellationToken = default) =>
            ExecuteAsync<object?, WidgetData, WidgetResult>(
                new JsonRestRequest<object?>($"api/widgets/{id}", HttpMethod.Get),
                cancellationToken);

        public Task<JsonRestResult<WidgetData>> CreateWidgetAsync(CreateWidgetData data, CancellationToken cancellationToken = default) =>
            ExecuteJsonAsync<CreateWidgetData, WidgetData>(
                new JsonRestRequest<CreateWidgetData>("api/widgets", HttpMethod.Post, data),
                cancellationToken);

        public Task<JsonRestResult<WidgetData>> UpdateWidgetAsync(string id, WidgetData data, CancellationToken cancellationToken = default) =>
            ExecuteJsonAsync<WidgetData, WidgetData>(
                new JsonRestRequest<WidgetData>($"api/widgets/{id}", HttpMethod.Put, data),
                cancellationToken);

        public Task<JsonRestResult<WidgetData>> PatchWidgetAsync(string id, WidgetData data, CancellationToken cancellationToken = default) =>
            ExecuteJsonAsync<WidgetData, WidgetData>(
                new JsonRestRequest<WidgetData>($"api/widgets/{id}", HttpMethod.Patch, data),
                cancellationToken);

        public Task<JsonRestResult<object?>> DeleteWidgetAsync(string id, CancellationToken cancellationToken = default) =>
            ExecuteJsonAsync<object?, object?>(
                new JsonRestRequest<object?>($"api/widgets/{id}", HttpMethod.Delete),
                cancellationToken);
    }

    private sealed class NullBaseAddressClient(Uri baseAddress) : RestHttpClientBase(baseAddress);

    private sealed class NullBaseAddressWithHandlerClient(HttpMessageHandler handler, Uri baseAddress)
        : RestHttpClientBase(handler, baseAddress);

    private sealed class EmptyEndpointRequest(string endpoint)
        : JsonRestRequest<object?>(endpoint, HttpMethod.Get);

    private sealed class NullMethodRequest(HttpMethod method)
        : JsonRestRequest<object?>("api/widgets", method);

    [TestMethod]
    public void BaseAndJsonTypes_FollowExpectedInheritanceHierarchy()
    {
        Assert.IsTrue(typeof(RestRequestBase<>).IsAbstract);
        Assert.IsTrue(typeof(RestResultBase<>).IsAbstract);
        Assert.IsTrue(typeof(RestHttpClientBase).IsAbstract);
        Assert.AreEqual(typeof(HttpClient), typeof(RestHttpClientBase).BaseType);

        Assert.IsFalse(typeof(JsonRestRequest<>).IsAbstract);
        Assert.AreEqual(typeof(RestRequestBase<>), typeof(JsonRestRequest<>).BaseType?.GetGenericTypeDefinition());

        Assert.IsFalse(typeof(JsonRestResult<>).IsAbstract);
        Assert.AreEqual(typeof(RestResultBase<>), typeof(JsonRestResult<>).BaseType?.GetGenericTypeDefinition());
    }

    [TestMethod]
    public async Task WidgetsApiClient_ExecutesGetPostPutPatchAndDelete()
    {
        using StubHttpMessageHandler handler = new((req, _) =>
        {
            if (req.Method == HttpMethod.Delete)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }

            HttpStatusCode status = req.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK;
            HttpResponseMessage response = new(status)
            {
                Content = new StringContent("""{"id":"w-1","name":"Sprocket","state":"Active"}""", Encoding.UTF8, "application/json"),
            };
            return Task.FromResult(response);
        });
        using WidgetsApiClient client = new(new Uri("https://example.test/"), handler, bearerToken: "api-token", timeout: TimeSpan.FromSeconds(15));

        Assert.AreEqual(TimeSpan.FromSeconds(15), client.Timeout);

        // GET via custom WidgetResult
        WidgetResult fetched = await client.GetWidgetAsync("w-1");
        Assert.AreEqual(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.IsNull(handler.LastRequest?.Content);
        Assert.AreEqual("https://example.test/api/widgets/w-1", handler.LastRequest?.RequestUri?.AbsoluteUri);
        Assert.AreEqual("application/json", handler.LastRequest?.Headers.Accept.Single().MediaType);
        Assert.AreEqual("Bearer", handler.LastRequest?.Headers.Authorization?.Scheme);
        Assert.AreEqual("api-token", handler.LastRequest?.Headers.Authorization?.Parameter);
        Assert.IsTrue(fetched.IsSuccess);
        Assert.IsNull(fetched.Error);
        Assert.AreEqual("w-1", fetched.Data?.Id);
        Assert.AreEqual(WidgetState.Active, fetched.Data?.State);

        // POST via ExecuteJsonAsync
        JsonRestResult<WidgetData> created = await client.CreateWidgetAsync(new CreateWidgetData("Sprocket", WidgetState.Active));
        Assert.AreEqual(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.AreEqual("application/json", handler.LastRequest?.Content?.Headers.ContentType?.MediaType);
        Assert.AreEqual("utf-8", handler.LastRequest?.Content?.Headers.ContentType?.CharSet);
        Assert.AreEqual("""{"name":"Sprocket","state":"Active"}""", handler.LastRequestBody);
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        Assert.AreEqual("Sprocket", created.Data?.Name);

        // PUT
        JsonRestResult<WidgetData> updated = await client.UpdateWidgetAsync("w-1", new WidgetData("w-1", "Sprocket v2", WidgetState.Archived));
        Assert.AreEqual(HttpMethod.Put, handler.LastRequest?.Method);
        Assert.AreEqual("""{"id":"w-1","name":"Sprocket v2","state":"Archived"}""", handler.LastRequestBody);
        Assert.IsTrue(updated.IsSuccess);

        // PATCH
        JsonRestResult<WidgetData> patched = await client.PatchWidgetAsync("w-1", new WidgetData("w-1", "Sprocket v3", WidgetState.Active));
        Assert.AreEqual(HttpMethod.Patch, handler.LastRequest?.Method);
        Assert.AreEqual("""{"id":"w-1","name":"Sprocket v3","state":"Active"}""", handler.LastRequestBody);
        Assert.IsTrue(patched.IsSuccess);

        // DELETE (204 No Content)
        JsonRestResult<object?> deleted = await client.DeleteWidgetAsync("w-1");
        Assert.AreEqual(HttpMethod.Delete, handler.LastRequest?.Method);
        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.IsTrue(deleted.IsSuccess);
        Assert.IsNull(deleted.RawBody);
        Assert.IsNull(deleted.Data);

        Assert.AreEqual(5, client.ConfigureCount);
    }

    [TestMethod]
    public async Task SameRequestInstance_CanBeExecutedMultipleTimes()
    {
        using StubHttpMessageHandler handler = new((_, _) =>
        {
            HttpResponseMessage response = new(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"w-reuse","name":"Reuse","state":"Active"}""", Encoding.UTF8, "application/json"),
            };
            return Task.FromResult(response);
        });
        using WidgetsApiClient client = new(new Uri("https://example.test/"), handler);
        JsonRestRequest<object?> request = new("api/widgets/w-reuse", HttpMethod.Get);

        JsonRestResult<WidgetData> first = await client.ExecuteJsonAsync<object?, WidgetData>(request);
        JsonRestResult<WidgetData> second = await client.ExecuteJsonAsync<object?, WidgetData>(request);

        Assert.AreEqual(2, handler.SendCount);
        Assert.AreNotSame(first, second);
        Assert.AreEqual("w-reuse", first.Data?.Id);
        Assert.AreEqual("w-reuse", second.Data?.Id);
    }

    [TestMethod]
    public async Task Request_EscapesQueryPreservesFragmentAddsHeadersAndCapturesResponseHeaders()
    {
        using StubHttpMessageHandler handler = new((_, _) =>
        {
            HttpResponseMessage response = new(HttpStatusCode.OK)
            {
                ReasonPhrase = "OK",
                Content = new StringContent("""{"id":"w-1","name":"Alpha","state":"Archived"}""", Encoding.UTF8, "application/json"),
            };
            response.Headers.Add("X-Trace-Id", "trace-123");
            return Task.FromResult(response);
        });
        using WidgetsApiClient client = new(new Uri("https://example.test/"), handler, bearerToken: "secret");

        JsonRestRequest<object?> request = new("api/widgets?existing=1#details", HttpMethod.Get);
        request.QueryParameters["filter"] = "a&b c";
        request.QueryParameters["ignored"] = null;
        request.QueryParameters["   "] = "skip";
        request.Headers["X-Custom-Header"] = "custom-value";

        JsonRestResult<WidgetData> result = await client.ExecuteJsonAsync<object?, WidgetData>(request);

        Assert.AreEqual(
            "https://example.test/api/widgets?existing=1&filter=a%26b%20c#details",
            handler.LastRequest?.RequestUri?.AbsoluteUri);
        Assert.AreEqual("custom-value", handler.LastRequest?.Headers.GetValues("X-Custom-Header").Single());
        Assert.AreEqual("trace-123", result.Headers["X-Trace-Id"].Single());
        Assert.AreEqual("application/json; charset=utf-8", result.Headers["Content-Type"].Single());
        Assert.AreEqual("OK", result.ReasonPhrase);
        Assert.AreEqual(WidgetState.Archived, result.Data?.State);
        result.EnsureSuccessStatusCode();
    }

    [TestMethod]
    public async Task CustomSerializerOptions_AppliedToRequestAndResult()
    {
        JsonSerializerOptions pascalOptions = new()
        {
            PropertyNamingPolicy = null,
        };

        using StubHttpMessageHandler handler = new((_, _) =>
        {
            HttpResponseMessage response = new(HttpStatusCode.Created)
            {
                Content = new StringContent("""{"Id":"w-2","Name":"Beta","State":0}""", Encoding.UTF8, "application/json"),
            };
            return Task.FromResult(response);
        });
        using WidgetsApiClient client = new(new Uri("https://example.test/"), handler);

        JsonRestRequest<CreateWidgetData> request = new(
            "api/widgets",
            HttpMethod.Post,
            new CreateWidgetData("Beta", WidgetState.Active),
            pascalOptions);
        JsonRestResult<WidgetData> customResult = new(pascalOptions);

        JsonRestResult<WidgetData> result = await client.ExecuteAsync<CreateWidgetData, WidgetData, JsonRestResult<WidgetData>>(request, customResult);

        Assert.AreSame(customResult, result);
        Assert.AreEqual("""{"Name":"Beta","State":0}""", handler.LastRequestBody);
        Assert.AreEqual("w-2", result.Data?.Id);
        Assert.AreEqual("Beta", result.Data?.Name);
        Assert.AreEqual(WidgetState.Active, result.Data?.State);
    }

    [TestMethod]
    public async Task EmptyBodyBomAndNullData_AreHandledCleanly()
    {
        JsonRestRequest<CreateWidgetData> nullDataPost = new("api/widgets", HttpMethod.Post, data: null);
        using (HttpRequestMessage message = nullDataPost.ToHttpRequestMessage())
        {
            Assert.IsNull(message.Content);
        }

        Assert.ThrowsExactly<InvalidOperationException>(() => nullDataPost.SerializeBody());

        JsonRestRequest<CreateWidgetData> getWithData = new("api/widgets", HttpMethod.Get, new CreateWidgetData("Ignored", WidgetState.Active));
        using (HttpRequestMessage message = getWithData.ToHttpRequestMessage())
        {
            Assert.IsNull(message.Content);
        }

        using (StubHttpMessageHandler emptyHandler = new((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) })))
        using (WidgetsApiClient client = new(new Uri("https://example.test/"), emptyHandler))
        {
            JsonRestResult<WidgetData> result = await client.ExecuteJsonAsync<object?, WidgetData>(
                new JsonRestRequest<object?>("api/widgets/empty", HttpMethod.Get));
            Assert.IsTrue(result.IsSuccess);
            Assert.IsNull(result.RawBody);
            Assert.IsNull(result.Data);
        }

        using (StubHttpMessageHandler bomHandler = new((_, _) =>
        {
            string withBom = "\uFEFF" + """{"id":"w-bom","name":"BomItem","state":"Active"}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(withBom, Encoding.UTF8, "application/json"),
            });
        }))
        using (WidgetsApiClient client = new(new Uri("https://example.test/"), bomHandler))
        {
            JsonRestResult<WidgetData> result = await client.ExecuteJsonAsync<object?, WidgetData>(
                new JsonRestRequest<object?>("api/widgets/bom", HttpMethod.Get));
            Assert.AreEqual("w-bom", result.Data?.Id);
        }
    }

    [TestMethod]
    public async Task NonSuccessResponse_SetsErrorMessageDeserializesErrorAndThrowsOnEnsureSuccess()
    {
        const string errorJson = """{"code":"NOT_FOUND","message":"Widget missing"}""";
        using StubHttpMessageHandler handler = new((_, _) =>
        {
            HttpResponseMessage response = new(HttpStatusCode.NotFound)
            {
                ReasonPhrase = "Not Found",
                Content = new StringContent(errorJson, Encoding.UTF8, "application/json"),
            };
            response.Headers.Add("X-Error-Id", "err-9");
            return Task.FromResult(response);
        });
        using WidgetsApiClient client = new(new Uri("https://example.test/"), handler);

        WidgetResult result = await client.GetWidgetAsync("missing");

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(HttpStatusCode.NotFound, result.StatusCode);
        Assert.IsNull(result.Data);
        Assert.AreEqual(errorJson, result.RawBody);
        Assert.AreEqual($"HTTP 404 (Not Found): {errorJson}", result.ErrorMessage);
        Assert.AreEqual("NOT_FOUND", result.Error?.Code);
        Assert.AreEqual("Widget missing", result.Error?.Message);

        RestHttpException exception = Assert.ThrowsExactly<RestHttpException>(result.EnsureSuccessStatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, exception.StatusCode);
        Assert.AreEqual(errorJson, exception.RawContent);
        Assert.AreEqual("err-9", exception.Headers["X-Error-Id"].Single());
    }

    [TestMethod]
    public async Task NullAndWhitespaceArguments_ThrowExpectedExceptions()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new EmptyEndpointRequest("   "));
        Assert.ThrowsExactly<ArgumentNullException>(() => new EmptyEndpointRequest(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new NullMethodRequest(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new NullBaseAddressClient(null!));

        using StubHttpMessageHandler handler = new((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.ThrowsExactly<ArgumentNullException>(() => new NullBaseAddressWithHandlerClient(handler, null!));

        using WidgetsApiClient client = new(new Uri("https://example.test/"), handler);
        JsonRestRequest<object?> request = new("api/widgets", HttpMethod.Get);
        JsonRestResult<WidgetData> result = new();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => client.ExecuteJsonAsync<object?, WidgetData>(null!));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            client.ExecuteAsync<object?, WidgetData, JsonRestResult<WidgetData>>(request, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => result.Populate(null!, null));
    }
}
