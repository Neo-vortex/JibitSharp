namespace JibitSharp.Auth;

public sealed record JibitTokenSet(string AccessToken, string RefreshToken, DateTimeOffset? ExpiresAt)
{
    /// <summary>
    /// Redacts both tokens so this never leaks in full through logging, structured-logging
    /// destructuring, or exception messages.
    /// </summary>
    public override string ToString() => $"JibitTokenSet {{ AccessToken = ***, RefreshToken = ***, ExpiresAt = {ExpiresAt} }}";
}
