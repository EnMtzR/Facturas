using Facturas.Web.Timbrado;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Facturas.Web.Tests;

/// <summary>
/// Levanta la aplicación completa contra una base SQLite temporal.
/// </summary>
public sealed class FacturasWebFactory : WebApplicationFactory<Program>
{
    private readonly bool _deleteDatabaseOnDispose;
    private readonly Action<IWebHostBuilder>? _configure;

    public FacturasWebFactory()
        : this(NewDatabasePath(), deleteDatabaseOnDispose: true)
    {
    }

    public FacturasWebFactory(
        string databasePath,
        bool deleteDatabaseOnDispose,
        Action<IWebHostBuilder>? configure = null)
    {
        DatabasePath = databasePath;
        _deleteDatabaseOnDispose = deleteDatabaseOnDispose;
        _configure = configure;
    }

    public string DatabasePath { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Facturas", $"Data Source={DatabasePath};Pooling=False");
        // Las pruebas nunca llaman a la API real: usan el doble explícito del Proveedor de timbrado.
        builder.UseSetting(StampProviderNames.ConfigurationKey, StampProviderNames.Simulated);
        _configure?.Invoke(builder);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!_deleteDatabaseOnDispose)
        {
            return;
        }

        SqliteConnection.ClearAllPools();
        foreach (var path in new[] { DatabasePath, $"{DatabasePath}-shm", $"{DatabasePath}-wal" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static string NewDatabasePath() =>
        Path.Combine(Path.GetTempPath(), $"facturas-web-tests-{Guid.NewGuid():N}.db");
}
