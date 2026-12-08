using Facturas.Web.Hosting;
using Microsoft.Extensions.Configuration;

namespace Facturas.Web.Tests.Arranque;

public sealed class FacturasHostingTests
{
    [Fact]
    public void Default_url_listens_only_on_the_local_machine()
    {
        var url = FacturasHosting.ResolveUrl(BuildConfiguration());

        Assert.Equal("http://localhost:5049", url);
    }

    [Theory]
    [InlineData("http://127.0.0.1:6000")]
    [InlineData("http://localhost:6001")]
    [InlineData("https://localhost:6002")]
    [InlineData("http://[::1]:6003")]
    public void Keeps_a_configured_loopback_url(string configured)
    {
        var configuration = BuildConfiguration(("Facturas:Url", configured));

        Assert.Equal(configured, FacturasHosting.ResolveUrl(configuration));
    }

    [Theory]
    [InlineData("http://0.0.0.0:5049")]
    [InlineData("http://192.168.1.20:5049")]
    [InlineData("http://*:5049")]
    [InlineData("http://+:5049")]
    [InlineData("http://localhost.ejemplo.com:5049")]
    public void Rejects_a_url_that_exposes_the_application_to_the_network(string configured)
    {
        var configuration = BuildConfiguration(("Facturas:Url", configured));

        Assert.Equal(FacturasHosting.DefaultUrl, FacturasHosting.ResolveUrl(configuration));
    }

    private static IConfiguration BuildConfiguration(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(setting => setting.Key, setting => (string?)setting.Value))
            .Build();
}
