using Microsoft.Kiota.Abstractions;
using JibitSharp.Auth;

namespace JibitSharp.Tests.Auth;

public class JibitAuthenticationProviderTests
{
    private sealed class FakeTokenStore : ITokenStore
    {
        private readonly string _token;
        public int CallCount { get; private set; }

        public FakeTokenStore(string token) => _token = token;

        public ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            CallCount++;
            return ValueTask.FromResult(_token);
        }

        public Task<string> ForceRefreshAsync(string failedAccessToken, CancellationToken cancellationToken)
            => Task.FromResult(_token);
    }

    private static RequestInformation CreateRequest(string urlTemplate)
        => new(Method.POST, urlTemplate, new Dictionary<string, object>());

    [Fact]
    public async Task DoesNotInjectHeaderForAlphaModule()
    {
        var bindings = new List<ModuleAuthBinding>
        {
            new("/alpha/", false, null, Array.Empty<string>()),
        };
        var provider = new JibitAuthenticationProvider(bindings);
        var request = CreateRequest("{+baseurl}/alpha/ocr");

        await provider.AuthenticateRequestAsync(request);

        Assert.False(request.Headers.ContainsKey("Authorization"));
    }

    [Fact]
    public async Task InjectsBearerTokenForCredentialedModule()
    {
        var tokenStore = new FakeTokenStore("token-123");
        var bindings = new List<ModuleAuthBinding>
        {
            new("/cobank/", true, tokenStore, new[] { "/cobank/v1/tokens/generate", "/cobank/v1/tokens/refresh" }),
        };
        var provider = new JibitAuthenticationProvider(bindings);
        var request = CreateRequest("{+baseurl}/cobank/v1/orders/settlement");

        await provider.AuthenticateRequestAsync(request);

        Assert.Equal("Bearer token-123", request.Headers["Authorization"].Single());
    }

    [Fact]
    public async Task SkipsInjectionForTheModulesOwnTokenEndpoint()
    {
        var tokenStore = new FakeTokenStore("token-123");
        var bindings = new List<ModuleAuthBinding>
        {
            new("/cobank/", true, tokenStore, new[] { "/cobank/v1/tokens/generate", "/cobank/v1/tokens/refresh" }),
        };
        var provider = new JibitAuthenticationProvider(bindings);
        var request = CreateRequest("{+baseurl}/cobank/v1/tokens/generate");

        await provider.AuthenticateRequestAsync(request);

        Assert.False(request.Headers.ContainsKey("Authorization"));
        Assert.Equal(0, tokenStore.CallCount);
    }

    [Fact]
    public async Task ThrowsWhenCredentialedModuleHasNoTokenStoreConfigured()
    {
        var bindings = new List<ModuleAuthBinding>
        {
            new("/cobank/", true, null, new[] { "/cobank/v1/tokens/generate", "/cobank/v1/tokens/refresh" }),
        };
        var provider = new JibitAuthenticationProvider(bindings);
        var request = CreateRequest("{+baseurl}/cobank/v1/orders/settlement");

        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.AuthenticateRequestAsync(request));
    }

    [Fact]
    public async Task ThrowsForUnrecognizedModule()
    {
        var provider = new JibitAuthenticationProvider(new List<ModuleAuthBinding>());
        var request = CreateRequest("{+baseurl}/unknown/thing");

        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.AuthenticateRequestAsync(request));
    }
}
