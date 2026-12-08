using Facturas.Web.Hosting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Facturas.Web.Tests.Arranque;

public sealed class DatabaseLocationWebTests
{
    [Fact]
    public async Task Fresh_start_creates_the_database_in_the_configured_data_directory()
    {
        var dataDirectory = Path.Combine(Path.GetTempPath(), $"facturas-arranque-{Guid.NewGuid():N}");
        try
        {
            await using (var factory = new FacturasWebFactory(
                NewUnusedDatabasePath(),
                deleteDatabaseOnDispose: false,
                configure: builder =>
                {
                    // Sin cadena de conexión, la aplicación debe caer a la carpeta de datos.
                    builder.UseSetting("ConnectionStrings:Facturas", string.Empty);
                    builder.UseSetting(FacturasStorage.ConfigurationKey, dataDirectory);
                }))
            {
                using var client = factory.CreateClient(
                    new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

                var response = await client.GetAsync("/");

                response.EnsureSuccessStatusCode();
            }

            // SQLite conserva conexiones en el pool; hay que soltarlas para leer el archivo.
            SqliteConnection.ClearAllPools();

            Assert.True(
                File.Exists(Path.Combine(dataDirectory, FacturasStorage.DatabaseFileName)),
                $"La base debía crearse en {dataDirectory}.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(dataDirectory))
            {
                Directory.Delete(dataDirectory, recursive: true);
            }
        }
    }

    private static string NewUnusedDatabasePath() =>
        Path.Combine(Path.GetTempPath(), $"facturas-sin-uso-{Guid.NewGuid():N}.db");
}
