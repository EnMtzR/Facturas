using System.Diagnostics;

namespace Facturas.Web.Hosting;

/// <summary>
/// Abre el navegador en la dirección local cuando el acceso directo lo pide con
/// <c>--abrir-navegador</c>.
/// </summary>
public static class BrowserLauncher
{
    public const string OpenFlag = "--abrir-navegador";

    public static bool IsRequested(IEnumerable<string> args) =>
        args.Any(arg => string.Equals(arg, OpenFlag, StringComparison.OrdinalIgnoreCase));

    public static void Open(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
