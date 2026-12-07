using Facturas.Domain.Productos;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class EfProductoRepository(FacturasDbContext context) : IProductoRepository
{
    public async Task<IReadOnlyList<Producto>> ListAsync(
        string? search = null,
        bool? isBlacklisted = null,
        CancellationToken cancellationToken = default)
    {
        var query = context.Productos.AsNoTracking();
        if (isBlacklisted is bool blacklisted)
        {
            query = query.Where(producto => producto.IsBlacklisted == blacklisted);
        }

        var productos = await query
            .OrderBy(producto => producto.Sku)
            .ToListAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(search))
        {
            return productos;
        }

        var term = search.Trim();
        return productos
            .Where(producto =>
                producto.Sku.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                producto.Description.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public Task<Producto?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        context.Productos.FirstOrDefaultAsync(producto => producto.Id == id, cancellationToken);

    public Task<Producto?> GetBySkuAsync(string sku, CancellationToken cancellationToken = default)
    {
        var normalized = Producto.NormalizeSku(sku);
        return context.Productos.FirstOrDefaultAsync(producto => producto.Sku == normalized, cancellationToken);
    }

    public async Task SaveAsync(Producto producto, CancellationToken cancellationToken = default)
    {
        if (producto.Id == 0)
        {
            context.Productos.Add(producto);
        }
        else
        {
            context.Productos.Update(producto);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
