using System.Net;
using System.Net.Http.Headers;
using JibitSharp.Auth;
using JibitSharp.Tests.TestSupport;

namespace JibitSharp.Tests.Auth;

public class TokenRefreshHandlerTests
{
    private sealed class RecordingTokenStore : ITokenStore
    {
        public int ForceRefreshCalls { get; private set; }
        public string? LastFailedToken { get; private set; }

        public ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult("unused");

        public Task<string> ForceRefreshAsync(string failedAccessToken, CancellationToken cancellationToken)
        {
            ForceRefreshCalls++;
            LastFailedToken = failedAccessToken;
            return Task.FromResult("new-token");
        }
    }

    private static HttpClient CreateClient(FakeHttpMessageHandler inner, IReadOnlyList<ModuleAuthBinding> bindings)
    {
        var refreshHandler = new TokenRefreshHandler(bindings) { InnerHandler = inner };
        return new HttpClient(refreshHandler);
    }

    private static HttpRequestMessage CreateSignedRequest(string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://napi.jibit.ir/cobank/v1/orders/settlement");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    [Fact]
    public async Task RetriesOnceWithNewTokenAfter401()
    {
        var callCount = 0;
        var inner = new FakeHttpMessageHandler(_ =>
        {
            callCount++;
            var status = callCount == 1 ? HttpStatusCode.Unauthorized : HttpStatusCode.OK;
            return Task.FromResult(new HttpResponseMessage(status));
        });
        var tokenStore = new RecordingTokenStore();
        var bindings = new List<ModuleAuthBinding> { new("/cobank/", true, tokenStore, Array.Empty<string>()) };
        var client = CreateClient(inner, bindings);

        var response = await client.SendAsync(CreateSignedRequest("old-token"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, inner.Requests.Count);
        Assert.Equal(1, tokenStore.ForceRefreshCalls);
        Assert.Equal("old-token", tokenStore.LastFailedToken);
        Assert.Equal("new-token", inner.Requests[1].Headers.Authorization!.Parameter);
    }

    [Fact]
    public async Task DoesNotRetryWhenResponseIsNotUnauthorized()
    {
        var inner = new FakeHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var tokenStore = new RecordingTokenStore();
        var bindings = new List<ModuleAuthBinding> { new("/cobank/", true, tokenStore, Array.Empty<string>()) };
        var client = CreateClient(inner, bindings);

        await client.SendAsync(CreateSignedRequest("old-token"));

        Assert.Single(inner.Requests);
        Assert.Equal(0, tokenStore.ForceRefreshCalls);
    }

    [Fact]
    public async Task DoesNotRetryASecondTimeWhenStillUnauthorizedAfterRefresh()
    {
        var inner = new FakeHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        var tokenStore = new RecordingTokenStore();
        var bindings = new List<ModuleAuthBinding> { new("/cobank/", true, tokenStore, Array.Empty<string>()) };
        var client = CreateClient(inner, bindings);

        var response = await client.SendAsync(CreateSignedRequest("old-token"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(2, inner.Requests.Count);
        Assert.Equal(1, tokenStore.ForceRefreshCalls);
    }
}
