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

public sealed record StampResult(StampStatus Status, string? Uuid, string? Folio, string? Message)
{
    public static StampResult Stamped(string uuid, string folio) =>
        new(StampStatus.Stamped, uuid, folio, null);

    public static StampResult Rejected(string message) =>
        new(StampStatus.Rejected, null, null, message);

    public static StampResult Uncertain(string message) =>
        new(StampStatus.Uncertain, null, null, message);
}
