using Facturas.Web.Hosting;

namespace Facturas.Web.Tests.Arranque;

public sealed class FacturasStorageTests
{
    [Fact]
    public void Data_directory_defaults_to_local_app_data_facturas()
    {
        var configuration = TestConfiguration.Build();

        var directory = FacturasStorage.ResolveDataDirectory(configuration);

        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Facturas"),
            directory);
    }

    [Fact]
    public void Data_directory_uses_the_configured_path()
    {
        var directory = NewTemporaryDirectory();

        var configuration = TestConfiguration.Build((FacturasStorage.ConfigurationKey, directory));

        Assert.Equal(Path.GetFullPath(directory), FacturasStorage.ResolveDataDirectory(configuration));
    }

    [Fact]
    public void Database_file_lives_inside_the_data_directory()
    {
        var directory = NewTemporaryDirectory();

        var configuration = TestConfiguration.Build((FacturasStorage.ConfigurationKey, directory));

        Assert.Equal(
            Path.Combine(Path.GetFullPath(directory), FacturasStorage.DatabaseFileName),
            FacturasStorage.ResolveDatabasePath(configuration));
    }

    [Fact]
    public void Ensuring_the_database_location_creates_the_missing_folder_and_returns_the_connection_string()
    {
        var parent = NewTemporaryDirectory();
        var directory = Path.Combine(parent, "Facturas");
        try
        {
            var configuration = TestConfiguration.Build((FacturasStorage.ConfigurationKey, directory));

            var connectionString = FacturasStorage.EnsureDatabaseLocation(configuration);

            Assert.True(Directory.Exists(directory));
            Assert.Contains(Path.Combine(directory, FacturasStorage.DatabaseFileName), connectionString);
        }
        finally
        {
            DeleteDirectory(parent);
        }
    }

    private static string NewTemporaryDirectory() =>
        Path.Combine(Path.GetTempPath(), $"facturas-datos-{Guid.NewGuid():N}");

    private static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }
}
