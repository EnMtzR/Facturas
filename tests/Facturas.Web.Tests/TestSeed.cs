using Facturas.Domain.Configuracion;
using Facturas.Domain.Productos;
using Facturas.Web.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests;

/// <summary>
/// Datos de prueba compartidos por las suites web, persistidos contra la base temporal.
/// </summary>
internal static class TestSeed
{
    public static async Task<Producto> ProductoAsync(
        WebApplicationFactory<Program> factory,
        string sku = "MARTILLO",
        string description = "Martillo de acero",
        string productSatKey = "01010101",
        string unitKey = "H87",
        bool blacklisted = false)
    {
        using var scope = factory.Services.CreateScope();
        var producto = Producto.Create(new ProductoData(
            Sku: sku,
            ProductSatKey: productSatKey,
            UnitKey: unitKey,
            Description: description,
            Unit: "Pieza")).Value!;
        if (blacklisted)
        {
            producto.AddToBlacklist();
        }

        await scope.ServiceProvider.GetRequiredService<IProductoRepository>().SaveAsync(producto);
        return producto;
    }

    public static async Task FactorAsync(WebApplicationFactory<Program> factory, decimal value)
    {
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IFactorRepository>();
        var existing = await repository.GetAsync();
        var factor = existing ?? Factor.Create(value).Value!;
        if (existing is not null)
        {
            factor.Update(value);
        }

        await repository.SaveAsync(factor);
    }
}
