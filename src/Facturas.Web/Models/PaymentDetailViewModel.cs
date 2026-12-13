using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

/// <summary>
/// Detalle de un Pago: sus Facturas, su Complemento vigente y las acciones que ofrece.
/// </summary>
public sealed class PaymentDetailViewModel
{
    public required Payment Payment { get; init; }

    public required Cliente? Cliente { get; init; }

    public required bool ProviderCanSendEmail { get; init; }

    public required bool ProviderCanQueryStatus { get; init; }

    public PaymentComplement? Complement => Payment.CurrentComplement;

    public bool IsStampUncertain => Payment.IsStampUncertain;

    public string StatusLabel => PaymentStatusCatalog.Describe(Payment.Status);

    public string ComplementStatusLabel =>
        Complement is null ? "Sin complemento" : InvoiceStatusCatalog.Describe(Complement.Status);

    public string ClienteEmail => Cliente?.Email ?? string.Empty;

    public EmailSendBlocker Blocker =>
        InvoiceEmailSender.BlockerFor(Complement, Cliente, ProviderCanSendEmail);

    public bool HasActiveComplement => Payment.ActiveComplement is not null;

    public bool CanSendEmail =>
        HasActiveComplement && Blocker == EmailSendBlocker.None;

    public bool CanCancel => Payment.ActiveComplement?.CanBeCancelled == true;

    public bool CanQueryStatus =>
        ProviderCanQueryStatus &&
        Payment.ActiveComplement is not null &&
        !Payment.ActiveComplement.IsCancelled;

    public bool CanStamp => Payment.CanStamp;
}
