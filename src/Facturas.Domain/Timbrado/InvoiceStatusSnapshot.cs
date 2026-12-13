namespace Facturas.Domain.Timbrado;

/// <summary>
/// Estado que el SAT reporta para una Factura al consultarla. El Proveedor de timbrado traduce
/// sus propios códigos a estos valores antes de entregarlos al dominio.
/// </summary>
public enum SatInvoiceStatus
{
    Unknown = 0,
    Vigente = 1,
    Cancelling = 2,
    Cancelled = 3,
    NotFound = 4,
}

/// <summary>
/// Fotografía del estado de una Factura en el SAT. La cancelabilidad es un dato vivo que se
/// muestra con la consulta, no parte del Estado de la Factura.
/// </summary>
public sealed record InvoiceStatusSnapshot(
    SatInvoiceStatus Status,
    string? CancellationStatus,
    string? CancelableStatus,
    string? Message = null);

/// <summary>
/// Resultado inmediato de pedir una cancelación al Proveedor de timbrado. Un <c>Requested</c>
/// solo significa que el SAT recibió la solicitud; el desenlace se conoce consultando el estado.
/// </summary>
public enum CancellationProviderStatus
{
    Requested,
    Rejected,
    Failed,
}

public sealed record CancellationProviderResult(
    CancellationProviderStatus Status,
    string Message,
    string? AcknowledgementBase64 = null)
{
    public static CancellationProviderResult Requested(string? acknowledgementBase64, string message) =>
        new(CancellationProviderStatus.Requested, message, acknowledgementBase64);

    public static CancellationProviderResult Rejected(string message, string? acknowledgementBase64 = null) =>
        new(CancellationProviderStatus.Rejected, message, acknowledgementBase64);

    public static CancellationProviderResult Failed(string message) =>
        new(CancellationProviderStatus.Failed, message);
}
