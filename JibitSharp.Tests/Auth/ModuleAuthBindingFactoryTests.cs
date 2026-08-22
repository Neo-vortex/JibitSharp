using System.Net;
using System.Text;
using JibitSharp.Auth;
using JibitSharp.Generated;
using JibitSharp.Tests.TestSupport;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace JibitSharp.Tests.Auth;

public class ModuleAuthBindingFactoryTests
{
    private static (JibitApiClient Client, FakeHttpMessageHandler Handler) CreateClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
    {
        var handler = new FakeHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var adapter = new HttpClientRequestAdapter(new AnonymousAuthenticationProvider(), httpClient: httpClient)
        {
            BaseUrl = "https://napi.jibit.ir",
        };
        return (new JibitApiClient(adapter), handler);
    }

    private static HttpResponseMessage JsonResponse(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task CobankBinding_GeneratesTokenOnFirstCall()
    {
        var (jibitClient, handler) = CreateClient(_ => Task.FromResult(JsonResponse("""{"accessToken":"access-1","refreshToken":"refresh-1"}""")));

        var options = new JibitClientOptions { Cobank = new JibitCredentials("key", "secret") };
        var bindings = ModuleAuthBindingFactory.Create(options, () => jibitClient);
        var cobankBinding = bindings.Single(b => b.PathPrefix == "/cobank/");

        var token = await cobankBinding.TokenStore!.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-1", token);
        Assert.Single(handler.Requests);
        Assert.Equal("/cobank/v1/tokens/generate", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public void AlphaBinding_HasNoTokenStoreAndDoesNotRequireCredentials()
    {
        var (jibitClient, _) = CreateClient(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var bindings = ModuleAuthBindingFactory.Create(new JibitClientOptions(), () => jibitClient);

        var alphaBinding = bindings.Single(b => b.PathPrefix == "/alpha/");

        Assert.False(alphaBinding.RequiresCredentials);
        Assert.Null(alphaBinding.TokenStore);
    }

    [Fact]
    public void ModuleWithoutConfiguredCredentials_HasNullTokenStoreButRequiresCredentials()
    {
        var (jibitClient, _) = CreateClient(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var bindings = ModuleAuthBindingFactory.Create(new JibitClientOptions(), () => jibitClient);

        var ppgBinding = bindings.Single(b => b.PathPrefix == "/ppg/");

        Assert.True(ppgBinding.RequiresCredentials);
        Assert.Null(ppgBinding.TokenStore);
    }

    [Fact]
    public async Task MzahubBinding_ProactivelyRefreshesBeforeExpiry()
    {
        var callCount = 0;
        var (jibitClient, handler) = CreateClient(_ =>
        {
            callCount++;
            var body = callCount == 1
                ? """{"accessToken":"access-1","refreshToken":"refresh-1","expiresIn":-10}"""
                : """{"accessToken":"access-2","refreshToken":"refresh-2","expiresIn":3600}""";
            return Task.FromResult(JsonResponse(body));
        });

        var options = new JibitClientOptions { Mzahub = new JibitCredentials("key", "secret") };
        var bindings = ModuleAuthBindingFactory.Create(options, () => jibitClient);
        var mzahubBinding = bindings.Single(b => b.PathPrefix == "/mzahub/");

        var first = await mzahubBinding.TokenStore!.GetAccessTokenAsync(CancellationToken.None);
        var second = await mzahubBinding.TokenStore!.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-1", first);
        Assert.Equal("access-2", second);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("/mzahub/v1/auth/login", handler.Requests[0].RequestUri!.AbsolutePath);
        Assert.Equal("/mzahub/v1/auth/refresh", handler.Requests[1].RequestUri!.AbsolutePath);
    }
}
