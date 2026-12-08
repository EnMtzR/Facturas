namespace Facturas.Domain.Facturacion;

/// <summary>
/// Estado del último intento de Envío por correo de una Factura emitida.
/// </summary>
public enum EmailStatus
{
    /// <summary>La Factura todavía no se ha enviado por correo.</summary>
    NotSent,

    /// <summary>El Proveedor de timbrado aceptó el envío.</summary>
    Sent,

    /// <summary>El Proveedor de timbrado no pudo enviar el correo.</summary>
    Failed,
}
