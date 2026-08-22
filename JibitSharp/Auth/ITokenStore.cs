namespace JibitSharp.Auth;

public interface ITokenStore
{
    ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken);

    Task<string> ForceRefreshAsync(string failedAccessToken, CancellationToken cancellationToken);
}
