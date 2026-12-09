using Facturas.Web.Hosting;
using System.Net;
using System.Net.Sockets;
using System.Text;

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
    public void Detects_when_Facturas_is_already_running_on_the_local_address()
    {
        using var server = FakeHttpServer.Start(markedAsFacturas: true);

        Assert.True(FacturasHosting.IsFacturasRunning(server.Url));
    }

    [Fact]
    public void Another_program_on_the_port_is_not_mistaken_for_Facturas()
    {
        using var server = FakeHttpServer.Start(markedAsFacturas: false);

        Assert.False(FacturasHosting.IsFacturasRunning(server.Url));
    }

    [Fact]
    public async Task The_health_endpoint_identifies_the_application()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(FacturasHosting.HealthPath);

        response.EnsureSuccessStatusCode();
        Assert.Equal(
            FacturasHosting.HealthValue,
            Assert.Single(response.Headers.GetValues(FacturasHosting.HealthHeader)));
    }

    [Fact]
    public void An_invalid_url_is_never_considered_running()
    {
        Assert.False(FacturasHosting.IsFacturasRunning("no-es-una-url"));
    }

    private sealed class FakeHttpServer : IDisposable
    {
        private readonly TcpListener _listener;

        private FakeHttpServer(TcpListener listener, string url)
        {
            _listener = listener;
            Url = url;
        }

        public string Url { get; }

        public static FakeHttpServer Start(bool markedAsFacturas)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _ = Task.Run(async () =>
            {
                try
                {
                    using var client = await listener.AcceptTcpClientAsync();
                    using var stream = client.GetStream();

                    // Hay que consumir la petición: cerrar con datos sin leer provoca un RST
                    // que el cliente ve como conexión anulada.
                    var request = new StringBuilder();
                    var buffer = new byte[1024];
                    while (!request.ToString().Contains("\r\n\r\n"))
                    {
                        var read = await stream.ReadAsync(buffer);
                        if (read == 0)
                        {
                            return;
                        }

                        request.Append(Encoding.ASCII.GetString(buffer, 0, read));
                    }

                    var marker = markedAsFacturas ? $"{FacturasHosting.HealthHeader}: {FacturasHosting.HealthValue}\r\n" : string.Empty;
                    var response =
                        $"HTTP/1.1 200 OK\r\nContent-Length: 2\r\n{marker}Connection: close\r\n\r\nok";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(response));
                }
                catch (SocketException)
                {
                    // El test terminó antes de que llegara la petición.
                }
            });

            return new FakeHttpServer(listener, $"http://127.0.0.1:{port}");
        }

        public void Dispose() => _listener.Stop();
    }
}
