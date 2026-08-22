using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace JibitSharp.DependencyInjection;

public static class ServiceCollectionExtensions
{
    private const string PrimaryHttpClientName = "JibitSharp.Primary";

    /// <summary>
    /// Registers <see cref="JibitClient"/> and its supporting <see cref="HttpClient"/> pipeline
    /// (pooled-connection-lifetime-aware primary handler + standard resilience handler).
    /// </summary>
    /// <remarks>
    /// Idempotent: a second call is a no-op with respect to the resilience pipeline and the
    /// <see cref="JibitClient"/> singleton — it will not stack a second resilience handler or
    /// register a second <see cref="JibitClient"/> descriptor. The <paramref name="configureOptions"/>
    /// passed to a second call is ignored; only the first registration's options take effect.
    /// </remarks>
    public static IHttpClientBuilder AddJibitSharp(this IServiceCollection services, Action<JibitClientOptions> configureOptions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureOptions);

        var builder = services.AddHttpClient(PrimaryHttpClientName);

        if (services.Any(descriptor => descriptor.ServiceType == typeof(JibitClient)))
        {
            // Already fully registered by an earlier call: skip the handler/singleton setup below
            // so we don't stack a second resilience pipeline or register a second JibitClient.
            return builder;
        }

        builder.ConfigurePrimaryHttpMessageHandler(() =>
            new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) });
        builder.AddStandardResilienceHandler();

        var options = new JibitClientOptions();
        configureOptions(options);

        services.AddSingleton(sp =>
        {
            var handlerFactory = sp.GetRequiredService<IHttpMessageHandlerFactory>();
            var primaryHandler = handlerFactory.CreateHandler(PrimaryHttpClientName);
            return new JibitClient(options, primaryHandler);
        });

        return builder;
    }
}
