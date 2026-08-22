using JibitSharp.Auth;
using JibitSharp.Generated;
using JibitSharp.Generated.Alpha;
using JibitSharp.Generated.Cobank;
using JibitSharp.Generated.Directdebit;
using JibitSharp.Generated.Ide;
using JibitSharp.Generated.Mzahub;
using JibitSharp.Generated.Ppg;
using JibitSharp.Generated.Pulse;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace JibitSharp;

public sealed class JibitClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly JibitApiClient _generated;

    public JibitClient(JibitClientOptions options)
        : this(options, new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
    {
    }

    public JibitClient(JibitClientOptions options, HttpMessageHandler primaryHandler)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(primaryHandler);

        JibitApiClient? generated = null;
        var bindings = ModuleAuthBindingFactory.Create(options, () => generated!);

        var refreshHandler = new TokenRefreshHandler(bindings) { InnerHandler = primaryHandler };
        _httpClient = new HttpClient(refreshHandler);

        var authProvider = new JibitAuthenticationProvider(bindings);
        var adapter = new HttpClientRequestAdapter(authProvider, httpClient: _httpClient)
        {
            BaseUrl = options.BaseUrl,
        };

        generated = new JibitApiClient(adapter);
        _generated = generated;
    }

    public AlphaRequestBuilder Alpha => _generated.Alpha;
    public CobankRequestBuilder Cobank => _generated.Cobank;
    public DirectdebitRequestBuilder Directdebit => _generated.Directdebit;
    public IdeRequestBuilder Ide => _generated.Ide;
    public MzahubRequestBuilder Mzahub => _generated.Mzahub;
    public PpgRequestBuilder Ppg => _generated.Ppg;
    public PulseRequestBuilder Pulse => _generated.Pulse;

    public void Dispose() => _httpClient.Dispose();
}
