namespace JibitSharp.Auth;

public sealed record JibitCredentials(string ApiKey, string SecretKey)
{
    /// <summary>
    /// Redacts secrets so credentials never leak in full through logging, structured-logging
    /// destructuring, or exception messages. Only a short, non-sensitive prefix of the API key
    /// is shown for debuggability; the secret key is never shown at all.
    /// </summary>
    public override string ToString() => $"JibitCredentials {{ ApiKey = {Redact(ApiKey)}, SecretKey = *** }}";

    private static string Redact(string value) => value.Length <= 4 ? "***" : $"{value[..4]}***";
}
