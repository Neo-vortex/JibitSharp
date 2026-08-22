namespace JibitSharp.Auth;

public sealed class TokenStore : ITokenStore, IDisposable
{
    private readonly Func<CancellationToken, Task<JibitTokenSet>> _generate;
    private readonly Func<JibitTokenSet, CancellationToken, Task<JibitTokenSet>> _refresh;
    private readonly TimeSpan _refreshMargin;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private JibitTokenSet? _current;

    public TokenStore(
        Func<CancellationToken, Task<JibitTokenSet>> generate,
        Func<JibitTokenSet, CancellationToken, Task<JibitTokenSet>> refresh,
        TimeSpan? refreshMargin = null)
    {
        _generate = generate ?? throw new ArgumentNullException(nameof(generate));
        _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));
        _refreshMargin = refreshMargin ?? TimeSpan.FromSeconds(30);
    }

    public async ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        var current = _current;
        if (current is not null && !IsExpiring(current))
        {
            return current.AccessToken;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            current = _current;
            if (current is not null && !IsExpiring(current))
            {
                return current.AccessToken;
            }

            var next = current is null
                ? await _generate(cancellationToken).ConfigureAwait(false)
                : await _refresh(current, cancellationToken).ConfigureAwait(false);
            _current = next;
            return next.AccessToken;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> ForceRefreshAsync(string failedAccessToken, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = _current;
            if (current is not null && current.AccessToken != failedAccessToken)
            {
                return current.AccessToken;
            }

            var next = current is null
                ? await _generate(cancellationToken).ConfigureAwait(false)
                : await _refresh(current, cancellationToken).ConfigureAwait(false);
            _current = next;
            return next.AccessToken;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool IsExpiring(JibitTokenSet tokenSet)
        => tokenSet.ExpiresAt is { } expiresAt && DateTimeOffset.UtcNow >= expiresAt - _refreshMargin;

    public void Dispose() => _gate.Dispose();
}
