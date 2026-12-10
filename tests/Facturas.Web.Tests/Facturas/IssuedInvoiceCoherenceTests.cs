using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;
using Facturas.Web.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Tests.Facturas;

public sealed class IssuedInvoiceCoherenceTests : IDisposable
{
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"facturas-coherencia-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task Create_rejects_a_client_that_does_not_match_the_draft()
    {
        await using var context = NewContext();
        await context.Database.MigrateAsync();
        var repository = new EfClienteRepository(context);

        var draftCliente = Cliente.Create(ValidData("XAXX010101000", "Cliente del borrador")).Value!;
        var otherCliente = Cliente.Create(ValidData("ABC120101AB1", "Otro cliente")).Value!;
        await repository.SaveAsync(draftCliente);
        await repository.SaveAsync(otherCliente);

        var draft = DraftInvoice.Create(DateTime.Now);
        draft.SetCliente(draftCliente.Id, draftCliente.UsoCfdi);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        var result = IssuedInvoice.Create(
            draft,
            otherCliente,
            StampResult.Stamped("UUID-1", "F-1"),
            DateTime.Now);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error =>
            error.Field == nameof(DraftInvoice.ClienteId) &&
            error.Message == "El Cliente no coincide con el del borrador.");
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

    private static ClienteData ValidData(string rfc, string legalName) => new(
        Rfc: rfc,
        LegalName: legalName,
        PostalCode: "64000",
        RegimenFiscal: "601",
        UsoCfdi: "G03",
        Email: "");
}
