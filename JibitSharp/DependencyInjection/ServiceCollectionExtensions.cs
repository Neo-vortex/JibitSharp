using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace JibitSharp.DependencyInjection;

public static class ServiceCollectionExtensions
{
    private const string PrimaryHttpClientName = "JibitSharp.Primary";

    public static IHttpClientBuilder AddJibitSharp(this IServiceCollection services, Action<JibitClientOptions> configureOptions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureOptions);

        var options = new JibitClientOptions();
        configureOptions(options);

        var builder = services.AddHttpClient(PrimaryHttpClientName);
        builder.AddStandardResilienceHandler();

        services.AddSingleton(sp =>
        {
            var handlerFactory = sp.GetRequiredService<IHttpMessageHandlerFactory>();
            var primaryHandler = handlerFactory.CreateHandler(PrimaryHttpClientName);
            return new JibitClient(options, primaryHandler);
        });

        return builder;
    }
}
