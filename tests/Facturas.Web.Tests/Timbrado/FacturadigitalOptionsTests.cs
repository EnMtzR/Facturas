using Facturas.Web.Timbrado;

namespace Facturas.Web.Tests.Timbrado;

public class FacturadigitalOptionsTests
{
    [Fact]
    public void Sandbox_is_the_default_environment()
    {
        var options = new FacturadigitalOptions();

        Assert.Equal("Sandbox", options.Environment);
        Assert.Equal("https://sandbox-app.facturadigital.com.mx/api/v5", options.ApiUrl);
    }

    [Fact]
    public void Production_is_an_explicit_environment_with_its_own_url()
    {
        Assert.Equal(
            "https://app.facturadigital.com.mx/api/v5",
            new FacturadigitalOptions { Environment = "Produccion" }.ApiUrl);
    }

    [Fact]
    public void An_unknown_environment_is_reported_in_spanish()
    {
        var options = new FacturadigitalOptions { Environment = "Otro" };

        Assert.Null(options.ApiUrl);
        Assert.Contains("ambiente de Factura Digital", options.ConfigurationError);
    }

    [Fact]
    public void Missing_api_key_is_reported_in_spanish()
    {
        var options = new FacturadigitalOptions { Environment = "Sandbox" };

        Assert.False(options.IsConfigured);
        Assert.Contains("Falta configurar Factura Digital", options.ConfigurationError);
    }

    [Theory]
    [InlineData(180, 180)]
    [InlineData(10, 150)]
    [InlineData(150, 150)]
    public void Timeout_defaults_to_180_and_never_drops_below_150_seconds(int configured, int expectedSeconds)
    {
        var options = new FacturadigitalOptions { TimeoutSeconds = configured };

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), options.Timeout);
    }
}
