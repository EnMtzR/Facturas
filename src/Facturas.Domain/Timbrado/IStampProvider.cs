using Facturas.Domain;

namespace Facturas.Domain.Timbrado;

/// <summary>
/// Puerto del Proveedor de timbrado. La aplicación depende de esta interfaz, no de Fiscalapi.
/// Las implementaciones reales viven fuera del dominio.
/// </summary>
public interface IStampProvider
{
    /// <summary>
    /// Capacidades declaradas por el proveedor. El consumidor no debe asumir ninguna.
    /// </summary>
    StampProviderCapabilities Capabilities { get; }

    /// <summary>
    /// Envía la Factura a timbrar. Devuelve el UUID y el folio cuando el timbrado es exitoso.
    /// </summary>
    Task<StampResult> StampAsync(StampRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Descarga el XML timbrado de una Factura ya emitida.
    /// </summary>
    Task<Result<StampFile>> DownloadXmlAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Descarga la representación PDF de una Factura ya emitida.
    /// </summary>
    Task<Result<StampFile>> DownloadPdfAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default);
}
