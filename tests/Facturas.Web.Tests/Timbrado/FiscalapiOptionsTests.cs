using Facturas.Web.Timbrado;

namespace Facturas.Web.Tests.Timbrado;

public class FiscalapiOptionsTests
{
    [Fact]
    public void Environment_selects_the_sandbox_or_the_live_url()
    {
        Assert.Equal("https://test.fiscalapi.com", new FiscalapiOptions { Environment = "Test" }.ApiUrl);
        Assert.Equal("https://live.fiscalapi.com", new FiscalapiOptions { Environment = "Live" }.ApiUrl);
    }

    [Fact]
    public void An_unknown_environment_is_reported_in_spanish()
    {
        var options = new FiscalapiOptions { Environment = "Produccion-real" };

        Assert.Null(options.ApiUrl);
        Assert.Contains("ambiente de Fiscalapi", options.ConfigurationError);
    }

    [Fact]
    public void Missing_credentials_are_reported_in_spanish()
    {
        var options = new FiscalapiOptions { Environment = "Test" };

        Assert.False(options.IsConfigured);
        Assert.Contains("Falta configurar Fiscalapi", options.ConfigurationError);
    }

    [Theory]
    [InlineData(90, 90)]
    [InlineData(5, 31)]
    public void The_http_timeout_always_exceeds_the_fixed_timeout_of_the_sdk(int configured, int expectedSeconds)
    {
        var options = new FiscalapiOptions { TimeoutSeconds = configured };

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), options.Timeout);
        Assert.True(options.Timeout > TimeSpan.FromSeconds(30));
    }
}
