namespace Facturas.Domain.Timbrado;

/// <summary>
/// Resultado de enviar una Factura al Proveedor de timbrado. Timbrada, rechazada e incierta
/// son estados de primera clase: un fallo de red no significa que no se timbró.
/// </summary>
public enum StampStatus
{
    Stamped,
    Rejected,
    Uncertain,
}

public sealed record StampResult(
    StampStatus Status,
    string? Uuid,
    string? Folio,
    string? Message,
    string? ProviderInvoiceId = null,
    string? Series = null,
    StampFile? XmlFile = null,
    StampFile? PdfFile = null)
{
    public static StampResult Stamped(
        string uuid,
        string folio,
        string? providerInvoiceId = null,
        string? series = null,
        StampFile? xmlFile = null,
        StampFile? pdfFile = null) =>
        new(StampStatus.Stamped, uuid, folio, null, providerInvoiceId, series, xmlFile, pdfFile);

    public static StampResult Rejected(string message) =>
        new(StampStatus.Rejected, null, null, message);

    public static StampResult Uncertain(
        string message,
        string? uuid = null,
        string? series = null,
        string? folio = null,
        string? providerInvoiceId = null) =>
        new(StampStatus.Uncertain, uuid, folio, message, providerInvoiceId, series);
}
