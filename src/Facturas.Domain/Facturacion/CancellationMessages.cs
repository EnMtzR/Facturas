namespace Facturas.Domain.Facturacion;

/// <summary>
/// Mensajes de la Cancelación. Se muestran tal cual al usuario, sin lenguaje técnico.
/// </summary>
public static class CancellationMessages
{
    public const string Requested =
        "El SAT recibió la solicitud de cancelación. La Factura queda en trámite: " +
        "consulta su estado para confirmar si el Receptor tiene que aceptarla.";

    public const string Rejected =
        "El SAT rechazó la cancelación. La Factura sigue vigente y puedes reintentar.";

    public const string AlreadyCancelled =
        "Esta Factura ya está cancelada.";

    public const string AlreadyInProgress =
        "La cancelación de esta Factura ya está en trámite. Consulta su estado para confirmarla.";

    public const string MissingProviderInvoiceId =
        "Esta Factura no tiene identificador del Proveedor de timbrado; no se puede cancelar.";

    public const string MissingReason =
        "Selecciona el motivo de la cancelación.";

    public const string InvalidReason =
        "El motivo de la cancelación no es válido.";

    public const string MissingReplacementUuid =
        "Con el motivo 01 debes indicar el UUID de la Factura que sustituye a esta.";

    public const string InvalidReplacementUuid =
        "El UUID de sustitución no tiene un formato válido.";

    public const string ProviderCannotQueryStatus =
        "El Proveedor de timbrado no puede consultar el estado de la Factura.";

    public const string StatusUnavailable =
        "No se pudo consultar el estado de la Factura.";

    public const string StatusChecked =
        "Se consultó el estado de la Factura.";

    public const string Cancelled =
        "El SAT confirmó la cancelación.";

    public const string InProgress =
        "El SAT tiene la solicitud de cancelación en proceso.";

    public const string CancelledFacturaCannotBeQueried =
        "Esta Factura ya está cancelada.";

    public static string RequestedWithDetail(string? providerDetail) =>
        string.IsNullOrWhiteSpace(providerDetail) ? Requested : $"{Requested} Detalle del proveedor: {providerDetail}";

    public static string RejectedWithDetail(string? providerDetail) =>
        string.IsNullOrWhiteSpace(providerDetail) ? Rejected : $"{Rejected} Detalle del SAT: {providerDetail}";

    public static string StatusFailed(string? providerDetail) =>
        string.IsNullOrWhiteSpace(providerDetail)
            ? StatusUnavailable
            : $"{StatusUnavailable} Detalle del proveedor: {providerDetail}";
}
