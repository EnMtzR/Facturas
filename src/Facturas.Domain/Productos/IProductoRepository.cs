namespace Facturas.Domain.Productos;

/// <summary>
/// Puerto de persistencia del <see cref="Producto"/>. La implementación vive fuera del dominio.
/// </summary>
public interface IProductoRepository
{
    /// <summary>
    /// Lista los productos, opcionalmente filtrados por SKU o descripción y por su estado de lista negra.
    /// </summary>
    Task<IReadOnlyList<Producto>> ListAsync(
        string? search = null,
        bool? isBlacklisted = null,
        CancellationToken cancellationToken = default);

    Task<Producto?> GetAsync(int id, CancellationToken cancellationToken = default);

    Task<Producto?> GetBySkuAsync(string sku, CancellationToken cancellationToken = default);

    Task SaveAsync(Producto producto, CancellationToken cancellationToken = default);
}
