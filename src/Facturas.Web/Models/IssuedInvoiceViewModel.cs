using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

/// <summary>
/// Detalle de una Factura emitida. Incluye lo necesario para ofrecer o explicar el Envío por correo.
/// </summary>
public sealed class IssuedInvoiceViewModel
{
    public required IssuedInvoice Invoice { get; init; }

    public required Cliente? Cliente { get; init; }

    /// <summary>El Proveedor de timbrado declara que puede enviar correo.</summary>
    public required bool ProviderCanSendEmail { get; init; }

    public string ClienteEmail => Cliente?.Email ?? string.Empty;

    public EmailSendBlocker Blocker =>
        InvoiceEmailSender.BlockerFor(Invoice, Cliente, ProviderCanSendEmail);

    public bool CanSendEmail => Blocker == EmailSendBlocker.None;
}
