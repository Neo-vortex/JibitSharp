using JibitSharp.Auth;
using JibitSharp.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace JibitSharp.Tests.DependencyInjection;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddJibitSharp_ResolvesAWorkingJibitClient()
    {
        var services = new ServiceCollection();
        services.AddJibitSharp(options =>
        {
            options.Cobank = new JibitCredentials("key", "secret");
        });

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<JibitClient>();

        Assert.NotNull(client.Alpha);
        Assert.NotNull(client.Cobank);
    }

    [Fact]
    public void AddJibitSharp_ReturnsSameSingletonOnRepeatedResolution()
    {
        var services = new ServiceCollection();
        services.AddJibitSharp(_ => { });

        using var provider = services.BuildServiceProvider();
        var first = provider.GetRequiredService<JibitClient>();
        var second = provider.GetRequiredService<JibitClient>();

        Assert.Same(first, second);
    }

    [Fact]
    public void AddJibitSharp_ThrowsWhenConfigureOptionsIsNull()
    {
        var services = new ServiceCollection();
        Assert.Throws<ArgumentNullException>(() => services.AddJibitSharp(null!));
    }
}
