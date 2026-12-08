using Facturas.Web.Hosting;
using System.Net;
using System.Net.Sockets;

namespace Facturas.Web.Tests.Arranque;

public sealed class FacturasHostingTests
{
    [Fact]
    public void Default_url_listens_only_on_the_local_machine()
    {
        var url = FacturasHosting.ResolveUrl(TestConfiguration.Build());

        Assert.Equal("http://localhost:5049", url);
    }

    [Theory]
    [InlineData("http://127.0.0.1:6000")]
    [InlineData("http://localhost:6001")]
    [InlineData("http://[::1]:6003")]
    public void Keeps_a_configured_loopback_url(string configured)
    {
        var configuration = TestConfiguration.Build((FacturasHosting.UrlConfigurationKey, configured));

        Assert.Equal(configured, FacturasHosting.ResolveUrl(configuration));
    }

    [Theory]
    [InlineData("https://localhost:6002")]
    [InlineData("http://0.0.0.0:5049")]
    [InlineData("http://192.168.1.20:5049")]
    [InlineData("http://*:5049")]
    [InlineData("http://+:5049")]
    [InlineData("http://localhost.ejemplo.com:5049")]
    public void Rejects_a_url_that_exposes_the_application_or_has_no_certificate(string configured)
    {
        var configuration = TestConfiguration.Build((FacturasHosting.UrlConfigurationKey, configured));

        Assert.Equal(FacturasHosting.DefaultUrl, FacturasHosting.ResolveUrl(configuration));
    }

    [Fact]
    public void Detects_whether_something_is_already_listening_on_the_local_address()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var url = $"http://127.0.0.1:{port}";

        try
        {
            Assert.True(FacturasHosting.IsListening(url));
        }
        finally
        {
            listener.Stop();
        }

        Assert.False(FacturasHosting.IsListening(url));
    }

    [Fact]
    public void An_invalid_url_is_never_considered_listening()
    {
        Assert.False(FacturasHosting.IsListening("no-es-una-url"));
    }
}
