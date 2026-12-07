namespace Facturas.Domain.Facturacion;

/// <summary>
/// Puerto de persistencia del <see cref="DraftInvoice"/>. La implementación vive fuera del dominio.
/// </summary>
public interface IDraftInvoiceRepository
{
    /// <summary>
    /// Crea y guarda un borrador vacío de captura manual.
    /// </summary>
    Task<DraftInvoice> CreateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Crea y guarda un borrador vacío con su origen y el valor del Factor vigente.
    /// </summary>
    Task<DraftInvoice> CreateAsync(
        DraftOrigin origin,
        decimal? factorValue,
        CancellationToken cancellationToken = default);

    Task<DraftInvoice?> GetAsync(int id, CancellationToken cancellationToken = default);

    Task SaveAsync(DraftInvoice draft, CancellationToken cancellationToken = default);

    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
