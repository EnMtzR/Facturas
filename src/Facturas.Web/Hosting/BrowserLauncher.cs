using System.Diagnostics;
using System.Runtime.InteropServices;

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

    /// <summary>
    /// Avisa al usuario cuando la dirección local la ocupa otro programa. Sin consola,
    /// un mensaje nativo es la única forma de que se entere de por qué no abrió.
    /// </summary>
    public static void ShowStartupError(string url)
    {
        var message =
            $"No se pudo iniciar Facturas: la dirección {url} ya está ocupada por otro programa."
            + " Cierra ese programa y vuelve a abrir el acceso directo.";

        if (OperatingSystem.IsWindows())
        {
            MessageBoxW(nint.Zero, message, "Facturas", 0x00000010);
        }
        else
        {
            Console.Error.WriteLine(message);
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint hWnd, string text, string caption, uint type);
}
