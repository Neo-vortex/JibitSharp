using JibitSharp.Auth;

namespace JibitSharp.Tests.Auth;

public class SecretRedactionTests
{
    [Fact]
    public void JibitCredentials_ToString_DoesNotContainSecretKey()
    {
        var credentials = new JibitCredentials("api-key-1234567890", "super-secret-value");

        var text = credentials.ToString();

        Assert.DoesNotContain("super-secret-value", text);
    }

    [Fact]
    public void JibitCredentials_ToString_ShowsOnlyAShortPrefixOfApiKey()
    {
        var credentials = new JibitCredentials("api-key-1234567890", "super-secret-value");

        var text = credentials.ToString();

        Assert.Contains("api-***", text);
        Assert.DoesNotContain("api-key-1234567890", text);
    }

    [Fact]
    public void JibitTokenSet_ToString_DoesNotContainAccessOrRefreshTokens()
    {
        var tokenSet = new JibitTokenSet("access-secret-abc", "refresh-secret-xyz", null);

        var text = tokenSet.ToString();

        Assert.DoesNotContain("access-secret-abc", text);
        Assert.DoesNotContain("refresh-secret-xyz", text);
    }
}
