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
    /// Envía la Factura a timbrar. La llave de idempotencia acompaña siempre a la petición:
    /// reenviar la misma llave con el mismo cuerpo devuelve el resultado original sin timbrar
    /// otra vez. Devuelve el UUID y el folio cuando el timbrado es exitoso.
    /// </summary>
    Task<StampResult> StampAsync(
        StampRequest request,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca una Factura ya timbrada por RFC del Receptor y rango de fechas. Se usa cuando la
    /// llave de idempotencia expiró y el reintento no pudo confirmar el resultado.
    /// Devuelve <c>null</c> cuando no encontró ninguna.
    /// </summary>
    Task<Result<StampResult?>> FindStampedAsync(
        StampLookupCriteria criteria,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Emite el Complemento de pago (CFDI tipo P) de un Pago. La llave de idempotencia se
    /// comporta igual que en una Factura: reenviar la misma llave devuelve el resultado original.
    /// </summary>
    Task<StampResult> StampPaymentAsync(
        PaymentStampRequest request,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca un Complemento de pago ya timbrado por RFC del Receptor, importe del Pago, Facturas
    /// relacionadas y rango de fechas. Devuelve <c>null</c> cuando no encontró ninguno.
    /// </summary>
    Task<Result<StampResult?>> FindStampedPaymentAsync(
        PaymentLookupCriteria criteria,
        CancellationToken cancellationToken = default);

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

    /// <summary>
    /// Envía la Factura timbrada al correo indicado. El correo es del Cliente, no del Emisor.
    /// Solo se ofrece cuando <see cref="StampProviderCapabilities.CanSendEmail"/> es verdadero.
    /// </summary>
    Task<Result> SendEmailAsync(
        string providerInvoiceId,
        string email,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Pide la cancelación de una Factura por su identificador en el Proveedor de timbrado. El
    /// proveedor firma con el CSD de su panel. Un resultado <c>Requested</c> solo confirma que el
    /// SAT recibió la solicitud; el estado final se conoce con <see cref="GetStatusAsync"/>.
    /// </summary>
    Task<CancellationProviderResult> CancelAsync(
        string providerInvoiceId,
        string reasonCode,
        string? replacementUuid,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Consulta directamente al SAT el estado de una Factura. Es la única vía para confirmar una
    /// cancelación. Solo se ofrece cuando <see cref="StampProviderCapabilities.CanQueryStatus"/>
    /// es verdadero.
    /// </summary>
    Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default);
}
