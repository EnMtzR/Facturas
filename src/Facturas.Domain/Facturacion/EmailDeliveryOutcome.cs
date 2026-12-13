namespace Facturas.Domain.Facturacion;

/// <summary>
/// Resultado de intentar enviar una Factura por correo. El mensaje ya está redactado para
/// mostrarse al usuario en español.
/// </summary>
public sealed record EmailDeliveryOutcome(bool Sent, string Message)
{
    public static EmailDeliveryOutcome Success(string message) => new(true, message);

    public static EmailDeliveryOutcome NotSent(string message) => new(false, message);
}

/// <summary>
/// Mensajes del Envío por correo. Se muestran tal cual al usuario.
/// </summary>
public static class EmailMessages
{
    public const string MissingProviderInvoiceId =
        "Esta factura no tiene identificador del Proveedor de timbrado; no se puede enviar por correo.";

    public const string MissingClienteEmail =
        "El Cliente no tiene correo registrado. Agrega un correo al Cliente antes de enviar la factura.";

    public const string NotSupported =
        "El Proveedor de timbrado no permite enviar correo desde el sistema. " +
        "Descarga el XML y el PDF para entregar la factura por tu cuenta.";

    public const string Cancelled =
        "Una Factura cancelada no se puede enviar por correo.";

    public static string Sent(string email) => $"La factura se envió por correo a {email}.";

    public static string Failed(string? reason) =>
        string.IsNullOrWhiteSpace(reason)
            ? "No se pudo enviar la factura por correo."
            : $"No se pudo enviar la factura por correo. {reason}";
}
