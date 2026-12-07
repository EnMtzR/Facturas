using Facturas.Domain.Emisores;
using Facturas.Web.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Tests.Emisores;

public sealed class EmisorPersistenceTests : IDisposable
{
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"facturas-tests-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task Migration_creates_the_database_on_first_start()
    {
        Assert.False(File.Exists(_databasePath));

        await using (var context = NewContext())
        {
            await context.Database.MigrateAsync();
        }

        Assert.True(File.Exists(_databasePath));
    }

    [Fact]
    public async Task Repository_has_no_emitter_before_configuration()
    {
        await using var context = await MigratedContextAsync();
        var repository = new EfEmisorRepository(context);

        Assert.Null(await repository.GetAsync());
    }

    [Fact]
    public async Task Saved_emitter_survives_an_application_restart()
    {
        var emisor = Emisor.Create(ValidData()).Value!;
        await using (var context = await MigratedContextAsync())
        {
            await new EfEmisorRepository(context).SaveAsync(emisor);
        }

        await using var restartedContext = NewContext();
        var reloaded = await new EfEmisorRepository(restartedContext).GetAsync();

        Assert.NotNull(reloaded);
        Assert.Equal("ABC120101AB1", reloaded.Rfc);
        Assert.Equal("Distribuidora del Norte, S.A. de C.V.", reloaded.RazonSocial);
        Assert.Equal("601", reloaded.RegimenFiscal);
        Assert.Equal("64000", reloaded.CodigoPostalExpedicion);
        Assert.Equal("F", reloaded.Serie);
    }

    [Fact]
    public async Task Saving_the_emitter_again_updates_the_single_row()
    {
        var emisor = Emisor.Create(ValidData()).Value!;
        await using (var context = await MigratedContextAsync())
        {
            await new EfEmisorRepository(context).SaveAsync(emisor);
        }

        await using (var context = await MigratedContextAsync())
        {
            var repository = new EfEmisorRepository(context);
            var saved = await repository.GetAsync();
            saved!.Update(ValidData() with { RazonSocial = "Distribuidora del Sur", Serie = "G" });
            await repository.SaveAsync(saved);
        }

        await using var restartedContext = NewContext();
        var reloaded = await new EfEmisorRepository(restartedContext).GetAsync();

        Assert.Equal("Distribuidora del Sur", reloaded!.RazonSocial);
        Assert.Equal("G", reloaded.Serie);
        Assert.Equal(1, await restartedContext.Emisores.CountAsync());
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var path in new[] { _databasePath, $"{_databasePath}-shm", $"{_databasePath}-wal" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private FacturasDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<FacturasDbContext>()
            .UseSqlite($"Data Source={_databasePath};Pooling=False")
            .Options;
        return new FacturasDbContext(options);
    }

    private async Task<FacturasDbContext> MigratedContextAsync()
    {
        var context = NewContext();
        await context.Database.MigrateAsync();
        return context;
    }

    private static EmisorData ValidData() => new(
        Rfc: "ABC120101AB1",
        RazonSocial: "Distribuidora del Norte, S.A. de C.V.",
        RegimenFiscal: "601",
        CodigoPostalExpedicion: "64000",
        Serie: "F");
}
