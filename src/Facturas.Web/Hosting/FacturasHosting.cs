using System.Net.Http;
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
    public const string HealthPath = "/health";
    public const string HealthHeader = "X-Facturas";
    public const string HealthValue = "1";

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
    /// Indica si en la dirección local ya responde Facturas. No basta con que algo
    /// escuche: el segundo doble clic debe abrir el navegador solo si es nuestra
    /// aplicación, no otro programa que ocupó el puerto.
    /// </summary>
    public static bool IsFacturasRunning(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        try
        {
            using var client = new HttpClient { Timeout = ConnectionTimeout };
            using var response = client
                .GetAsync(new Uri(uri, HealthPath))
                .GetAwaiter()
                .GetResult();
            return response.IsSuccessStatusCode
                && response.Headers.TryGetValues(HealthHeader, out var values)
                && values.Contains(HealthValue);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Espera a que la primera instancia termine de arrancar. Evita que un segundo
    /// doble clic abra el navegador antes de que el servidor esté escuchando.
    /// </summary>
    public static bool WaitUntilRunning(string url, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (IsFacturasRunning(url))
            {
                return true;
            }

            Thread.Sleep(250);
        }

        return IsFacturasRunning(url);
    }
}
