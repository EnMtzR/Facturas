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
    /// Crea y guarda un borrador vacío con su origen, el valor del Factor vigente, su UUID y el
    /// Uso de CFDI cuando nace de un CFDI de origen. La forma y el método de pago arrancan en
    /// efectivo y pago en una sola exhibición.
    /// </summary>
    Task<DraftInvoice> CreateAsync(
        DraftOrigin origin,
        decimal? factorValue,
        string? originCfdiUuid = null,
        string? useCfdi = null,
        CancellationToken cancellationToken = default);

    Task<DraftInvoice?> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista los borradores con Timbrado incierto, con sus Conceptos para calcular su total.
    /// Son las entradas "en duda" del historial.
    /// </summary>
    Task<IReadOnlyList<DraftInvoice>> ListUncertainAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(DraftInvoice draft, CancellationToken cancellationToken = default);

    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
