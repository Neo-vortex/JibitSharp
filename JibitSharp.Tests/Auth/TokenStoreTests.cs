using JibitSharp.Auth;

namespace JibitSharp.Tests.Auth;

public class TokenStoreTests
{
    [Fact]
    public async Task GetAccessTokenAsync_GeneratesOnFirstCall()
    {
        var generateCalls = 0;
        var store = new TokenStore(
            generate: _ => { generateCalls++; return Task.FromResult(new JibitTokenSet("access-1", "refresh-1", null)); },
            refresh: (_, _) => throw new InvalidOperationException("refresh should not be called"));

        var token = await store.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-1", token);
        Assert.Equal(1, generateCalls);
    }

    [Fact]
    public async Task GetAccessTokenAsync_ReturnsCachedTokenWithoutExpiry()
    {
        var generateCalls = 0;
        var store = new TokenStore(
            generate: _ => { generateCalls++; return Task.FromResult(new JibitTokenSet("access-1", "refresh-1", null)); },
            refresh: (_, _) => throw new InvalidOperationException("refresh should not be called"));

        await store.GetAccessTokenAsync(CancellationToken.None);
        var second = await store.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-1", second);
        Assert.Equal(1, generateCalls);
    }

    [Fact]
    public async Task GetAccessTokenAsync_RefreshesWhenPastExpiry()
    {
        var refreshCalls = 0;
        var store = new TokenStore(
            generate: _ => Task.FromResult(new JibitTokenSet("access-1", "refresh-1", DateTimeOffset.UtcNow.AddSeconds(-1))),
            refresh: (_, _) => { refreshCalls++; return Task.FromResult(new JibitTokenSet("access-2", "refresh-2", DateTimeOffset.UtcNow.AddMinutes(5))); });

        await store.GetAccessTokenAsync(CancellationToken.None);
        var second = await store.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("access-2", second);
        Assert.Equal(1, refreshCalls);
    }

    [Fact]
    public async Task GetAccessTokenAsync_SingleFlightsConcurrentCallers()
    {
        var generateCalls = 0;
        var store = new TokenStore(
            generate: async ct =>
            {
                Interlocked.Increment(ref generateCalls);
                await Task.Delay(50, ct);
                return new JibitTokenSet("access-1", "refresh-1", null);
            },
            refresh: (_, _) => throw new InvalidOperationException("refresh should not be called"));

        var tasks = Enumerable.Range(0, 10).Select(_ => store.GetAccessTokenAsync(CancellationToken.None).AsTask());
        var tokens = await Task.WhenAll(tasks);

        Assert.All(tokens, t => Assert.Equal("access-1", t));
        Assert.Equal(1, generateCalls);
    }

    [Fact]
    public async Task GetAccessTokenAsync_FallsBackToGenerateWhenRefreshThrows()
    {
        var generateCalls = 0;
        var refreshCalls = 0;
        var store = new TokenStore(
            generate: _ =>
            {
                generateCalls++;
                var expiresAt = generateCalls == 1 ? DateTimeOffset.UtcNow.AddSeconds(-1) : (DateTimeOffset?)null;
                return Task.FromResult(new JibitTokenSet($"access-{generateCalls}", $"refresh-{generateCalls}", expiresAt));
            },
            refresh: (_, _) =>
            {
                refreshCalls++;
                throw new InvalidOperationException("refresh token expired");
            });

        await store.GetAccessTokenAsync(CancellationToken.None); // generates access-1, already-expired
        var token = await store.GetAccessTokenAsync(CancellationToken.None); // tries refresh (throws), falls back to generate

        Assert.Equal("access-2", token);
        Assert.Equal(1, refreshCalls);
        Assert.Equal(2, generateCalls);
    }

    [Fact]
    public async Task ForceRefreshAsync_FallsBackToGenerateWhenRefreshThrows()
    {
        var generateCalls = 0;
        var refreshCalls = 0;
        var store = new TokenStore(
            generate: _ =>
            {
                generateCalls++;
                return Task.FromResult(new JibitTokenSet($"access-{generateCalls}", $"refresh-{generateCalls}", null));
            },
            refresh: (_, _) =>
            {
                refreshCalls++;
                throw new InvalidOperationException("refresh token expired");
            });

        await store.GetAccessTokenAsync(CancellationToken.None); // generates access-1

        var result = await store.ForceRefreshAsync("access-1", CancellationToken.None);

        Assert.Equal("access-2", result);
        Assert.Equal(1, refreshCalls);
        Assert.Equal(2, generateCalls);

        // The store must not be permanently wedged: a subsequent call returns the recovered token.
        var subsequent = await store.GetAccessTokenAsync(CancellationToken.None);
        Assert.Equal("access-2", subsequent);
    }

    [Fact]
    public async Task ForceRefreshAsync_RefreshesWhenCachedTokenMatchesFailedToken()
    {
        var refreshCalls = 0;
        var store = new TokenStore(
            generate: _ => Task.FromResult(new JibitTokenSet("access-1", "refresh-1", null)),
            refresh: (_, _) => { refreshCalls++; return Task.FromResult(new JibitTokenSet("access-2", "refresh-2", null)); });

        await store.GetAccessTokenAsync(CancellationToken.None);
        var refreshed = await store.ForceRefreshAsync("access-1", CancellationToken.None);

        Assert.Equal("access-2", refreshed);
        Assert.Equal(1, refreshCalls);
    }

    [Fact]
    public async Task ForceRefreshAsync_SkipsRedundantRefreshWhenTokenAlreadyRotated()
    {
        var refreshCalls = 0;
        var store = new TokenStore(
            generate: _ => Task.FromResult(new JibitTokenSet("access-1", "refresh-1", null)),
            refresh: (_, _) => { refreshCalls++; return Task.FromResult(new JibitTokenSet("access-2", "refresh-2", null)); });

        await store.GetAccessTokenAsync(CancellationToken.None);
        await store.ForceRefreshAsync("access-1", CancellationToken.None);
        var result = await store.ForceRefreshAsync("access-1", CancellationToken.None);

        Assert.Equal("access-2", result);
        Assert.Equal(1, refreshCalls);
    }
}
