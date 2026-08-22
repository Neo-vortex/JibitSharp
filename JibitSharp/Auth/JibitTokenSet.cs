namespace JibitSharp.Auth;

public sealed record JibitTokenSet(string AccessToken, string RefreshToken, DateTimeOffset? ExpiresAt);
