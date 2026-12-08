using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

/// <summary>
/// Detalle de una Factura emitida. Incluye lo necesario para ofrecer o explicar el Envío por correo.
/// </summary>
public sealed class IssuedInvoiceViewModel
{
    public required IssuedInvoice Invoice { get; init; }

    /// <summary>El Proveedor de timbrado declara que puede enviar correo.</summary>
    public required bool ProviderCanSendEmail { get; init; }

    /// <summary>Correo vigente del Cliente, vacío si no tiene.</summary>
    public required string ClienteEmail { get; init; }

    public bool HasClienteEmail => !string.IsNullOrWhiteSpace(ClienteEmail);

    public bool HasProviderInvoiceId => !string.IsNullOrWhiteSpace(Invoice.ProviderInvoiceId);

    public bool CanSendEmail => ProviderCanSendEmail && HasClienteEmail && HasProviderInvoiceId;
}
