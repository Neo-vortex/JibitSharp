using JibitSharp.Auth;

namespace JibitSharp;

public sealed class JibitClientOptions
{
    public string BaseUrl { get; set; } = "https://napi.jibit.ir";

    public JibitCredentials? Cobank { get; set; }
    public JibitCredentials? Ppg { get; set; }
    public JibitCredentials? Ide { get; set; }
    public JibitCredentials? Directdebit { get; set; }
    public JibitCredentials? Pulse { get; set; }
    public JibitCredentials? Mzahub { get; set; }
}
