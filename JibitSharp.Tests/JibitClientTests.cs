using JibitSharp.Tests.TestSupport;

namespace JibitSharp.Tests;

public class JibitClientTests
{
    private static JibitClient CreateClient(JibitClientOptions? options = null)
    {
        var handler = new FakeHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)));
        return new JibitClient(options ?? new JibitClientOptions(), handler);
    }

    [Fact]
    public void ExposesAllSevenModuleNavigationProperties()
    {
        using var client = CreateClient();

        Assert.NotNull(client.Alpha);
        Assert.NotNull(client.Cobank);
        Assert.NotNull(client.Directdebit);
        Assert.NotNull(client.Ide);
        Assert.NotNull(client.Mzahub);
        Assert.NotNull(client.Ppg);
        Assert.NotNull(client.Pulse);
    }

    [Fact]
    public void ThrowsWhenOptionsIsNull()
    {
        var handler = new FakeHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage()));
        Assert.Throws<ArgumentNullException>(() => new JibitClient(null!, handler));
    }

    [Fact]
    public void ThrowsWhenPrimaryHandlerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new JibitClient(new JibitClientOptions(), (HttpMessageHandler)null!));
    }
}
