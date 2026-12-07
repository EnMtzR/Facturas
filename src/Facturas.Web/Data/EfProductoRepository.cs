using Facturas.Domain.Productos;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class EfProductoRepository(FacturasDbContext context) : IProductoRepository
{
    public async Task<IReadOnlyList<Producto>> ListAsync(string? search = null, CancellationToken cancellationToken = default)
    {
        var query = context.Productos.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(producto =>
                EF.Functions.Like(producto.Sku, pattern) ||
                EF.Functions.Like(producto.Description, pattern));
        }

        return await query
            .OrderBy(producto => producto.Sku)
            .ToListAsync(cancellationToken);
    }

    public Task<Producto?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        context.Productos.FirstOrDefaultAsync(producto => producto.Id == id, cancellationToken);

    public Task<Producto?> GetBySkuAsync(string sku, CancellationToken cancellationToken = default) =>
        context.Productos.FirstOrDefaultAsync(producto => producto.Sku == sku, cancellationToken);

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
