using Wristband.AspNet.Auth.M2M;

namespace Wristband.Tests.Auth.M2M.Tests;

public class WristbandM2MAuthOptionsTests
{
    [Fact]
    public void Default_TokenExpirationBuffer_Should_Be_60_Seconds()
    {
        var options = new WristbandM2MAuthOptions();
        Assert.Equal(TimeSpan.FromSeconds(60), options.TokenExpirationBuffer);
    }

    [Fact]
    public void Can_Set_And_Get_WristbandApplicationVanityDomain()
    {
        var options = new WristbandM2MAuthOptions
        {
            WristbandApplicationVanityDomain = "example.wristband.io"
        };
        Assert.Equal("example.wristband.io", options.WristbandApplicationVanityDomain);
    }

    [Fact]
    public void Can_Set_And_Get_ClientId()
    {
        var options = new WristbandM2MAuthOptions
        {
            ClientId = "test-client-id"
        };
        Assert.Equal("test-client-id", options.ClientId);
    }

    [Fact]
    public void Can_Set_And_Get_ClientSecret()
    {
        var options = new WristbandM2MAuthOptions
        {
            ClientSecret = "super-secret"
        };
        Assert.Equal("super-secret", options.ClientSecret);
    }

    [Fact]
    public void Can_Set_And_Get_BackgroundTokenRefreshInterval()
    {
        var interval = TimeSpan.FromMinutes(5);
        var options = new WristbandM2MAuthOptions
        {
            BackgroundTokenRefreshInterval = interval
        };
        Assert.Equal(interval, options.BackgroundTokenRefreshInterval);
    }

    [Fact]
    public void TokenExpirationBuffer_Can_Be_Overridden()
    {
        var buffer = TimeSpan.FromSeconds(120);
        var options = new WristbandM2MAuthOptions
        {
            TokenExpirationBuffer = buffer
        };
        Assert.Equal(buffer, options.TokenExpirationBuffer);
    }

    [Fact]
    public void TokenExpirationBuffer_Can_Be_Set_To_Zero()
    {
        var options = new WristbandM2MAuthOptions
        {
            TokenExpirationBuffer = TimeSpan.Zero
        };
        Assert.Equal(TimeSpan.Zero, options.TokenExpirationBuffer);
    }
}
