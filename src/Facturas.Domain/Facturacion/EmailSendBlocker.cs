namespace Facturas.Domain.Facturacion;

/// <summary>
/// Motivo por el que una Factura no se puede enviar por correo. La misma regla la usan
/// la pantalla y el envío, para que el mensaje no cambie según la puerta de entrada.
/// </summary>
public enum EmailSendBlocker
{
    None,
    Cancelled,
    ProviderCannotSendEmail,
    MissingClienteEmail,
    MissingProviderInvoiceId,
}
