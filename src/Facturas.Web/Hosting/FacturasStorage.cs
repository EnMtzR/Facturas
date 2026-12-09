using Microsoft.Extensions.Configuration;

namespace Facturas.Web.Hosting;

/// <summary>
/// Resuelve dónde vive la base SQLite. En la PC de la empresa es un archivo en
/// <c>%LOCALAPPDATA%\Facturas</c>, para que el respaldo sea copiar ese archivo.
/// </summary>
public static class FacturasStorage
{
    public const string ConfigurationKey = "Facturas:DataDirectory";
    public const string DatabaseFileName = "facturas.db";

    private const string ApplicationFolderName = "Facturas";

    public static string ResolveDataDirectory(IConfiguration configuration)
    {
        var configured = configuration[ConfigurationKey];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(configured.Trim());
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            // Entornos sin perfil de usuario: usa la carpeta temporal, nunca junto al ejecutable.
            localAppData = Path.GetTempPath();
        }

        return Path.Combine(localAppData, ApplicationFolderName);
    }

    public static string ResolveDatabasePath(IConfiguration configuration) =>
        Path.Combine(ResolveDataDirectory(configuration), DatabaseFileName);

    /// <summary>
    /// Crea la carpeta de datos si no existe y devuelve la cadena de conexión por omisión.
    /// </summary>
    public static string EnsureDatabaseLocation(IConfiguration configuration)
    {
        var databasePath = ResolveDatabasePath(configuration);
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        return $"Data Source={databasePath}";
    }
}
