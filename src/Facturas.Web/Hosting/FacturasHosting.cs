using System.Net.Sockets;
using Microsoft.Extensions.Configuration;

namespace Facturas.Web.Hosting;

/// <summary>
/// Decide en qué dirección escucha la aplicación. Solo se acepta HTTP sobre
/// <em>loopback</em>: la base de facturación nunca queda expuesta a la red local.
/// </summary>
public static class FacturasHosting
{
    public const string DefaultUrl = "http://localhost:5049";
    public const string UrlConfigurationKey = "Facturas:Url";

    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromMilliseconds(500);

    public static string ResolveUrl(IConfiguration configuration)
    {
        var configured = configuration[UrlConfigurationKey]?.Trim();
        return IsLoopbackUrl(configured) ? configured! : DefaultUrl;
    }

    public static bool IsLoopbackUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttp
        && uri.IsLoopback;

    /// <summary>
    /// Indica si ya hay algo escuchando en la dirección local. Sirve para que un
    /// segundo doble clic en el acceso directo solo abra el navegador.
    /// </summary>
    public static bool IsListening(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        try
        {
            using var client = new TcpClient();
            using var timeout = new CancellationTokenSource(ConnectionTimeout);
            client.ConnectAsync(uri.Host, uri.Port, timeout.Token).AsTask().GetAwaiter().GetResult();
            return client.Connected;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
