using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

/// <summary>
/// Detalle de una Factura emitida. Incluye lo necesario para ofrecer o explicar el Envío por
/// correo, la Cancelación y la consulta de estado.
/// </summary>
public sealed class IssuedInvoiceViewModel
{
    public required IssuedInvoice Invoice { get; init; }

    public required Cliente? Cliente { get; init; }

    /// <summary>El Proveedor de timbrado declara que puede enviar correo.</summary>
    public required bool ProviderCanSendEmail { get; init; }

    /// <summary>El Proveedor de timbrado declara que puede consultar el estado.</summary>
    public required bool ProviderCanQueryStatus { get; init; }

    /// <summary>Facturas que se pueden elegir como sustituta con el motivo 01.</summary>
    public required IReadOnlyList<IssuedInvoice> CancellationCandidates { get; init; }

    public string ClienteEmail => Cliente?.Email ?? string.Empty;

    public EmailSendBlocker Blocker =>
        InvoiceEmailSender.BlockerFor(Invoice, Cliente, ProviderCanSendEmail);

    public bool CanSendEmail => Blocker == EmailSendBlocker.None && !Invoice.IsCancelled;

    public bool CanCancel => Invoice.CanBeCancelled;

    public bool CanQueryStatus =>
        ProviderCanQueryStatus && !Invoice.IsCancelled && !string.IsNullOrWhiteSpace(Invoice.ProviderInvoiceId);

    public string StatusLabel => InvoiceStatusCatalog.Describe(Invoice.Status);

    public string StatusBadgeClass => Invoice.Status switch
    {
        InvoiceStatus.CancellationInProgress => "text-bg-info",
        InvoiceStatus.Cancelled => "text-bg-secondary",
        InvoiceStatus.CancellationRejected => "text-bg-danger",
        _ => "text-bg-success",
    };

    public string CancellationReasonLabel => CancellationReasonCatalog.Describe(Invoice.CancellationReason);
}
