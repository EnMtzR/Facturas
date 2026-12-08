using Microsoft.Extensions.Configuration;

namespace Facturas.Web.Hosting;

/// <summary>
/// Decide en qué dirección escucha la aplicación. Solo se acepta <em>loopback</em>:
/// la base de facturación nunca queda expuesta a la red local.
/// </summary>
public static class FacturasHosting
{
    public const string DefaultUrl = "http://localhost:5049";
    public const string UrlConfigurationKey = "Facturas:Url";

    public static string ResolveUrl(IConfiguration configuration)
    {
        var configured = configuration[UrlConfigurationKey]?.Trim();
        return IsLoopbackUrl(configured) ? configured! : DefaultUrl;
    }

    public static bool IsLoopbackUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.IsLoopback;
}
