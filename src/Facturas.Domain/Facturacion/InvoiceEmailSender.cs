using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Envía por correo una Factura timbrada o un Complemento de pago al Cliente. El envío solo se
/// intenta cuando el Proveedor de timbrado declara la capacidad y el Cliente tiene correo
/// registrado; en otro caso no se llama al proveedor y se explica qué falta.
/// </summary>
public sealed class InvoiceEmailSender(
    IStampProvider stampProvider,
    IIssuedInvoiceRepository issuedInvoiceRepository,
    IPaymentRepository paymentRepository)
{
    /// <summary>
    /// La única regla de si una Factura se puede enviar. La pantalla la usa para ofrecer el
    /// botón o explicar qué falta, y el envío la repite antes de llamar al proveedor.
    /// </summary>
    public static EmailSendBlocker BlockerFor(
        IssuedInvoice invoice,
        Cliente? cliente,
        bool providerCanSendEmail)
    {
        if (invoice.IsCancelled)
        {
            return EmailSendBlocker.Cancelled;
        }

        if (!providerCanSendEmail)
        {
            return EmailSendBlocker.ProviderCannotSendEmail;
        }

        if (cliente is null || string.IsNullOrWhiteSpace(cliente.Email))
        {
            return EmailSendBlocker.MissingClienteEmail;
        }

        if (string.IsNullOrWhiteSpace(invoice.ProviderInvoiceId))
        {
            return EmailSendBlocker.MissingProviderInvoiceId;
        }

        return EmailSendBlocker.None;
    }

    /// <summary>La misma regla para el Complemento de pago vigente de un Pago.</summary>
    public static EmailSendBlocker BlockerFor(
        PaymentComplement? complement,
        Cliente? cliente,
        bool providerCanSendEmail)
    {
        if (complement is null)
        {
            return EmailSendBlocker.MissingProviderInvoiceId;
        }

        if (complement.IsCancelled)
        {
            return EmailSendBlocker.Cancelled;
        }

        if (!providerCanSendEmail)
        {
            return EmailSendBlocker.ProviderCannotSendEmail;
        }

        if (cliente is null || string.IsNullOrWhiteSpace(cliente.Email))
        {
            return EmailSendBlocker.MissingClienteEmail;
        }

        if (string.IsNullOrWhiteSpace(complement.ProviderInvoiceId))
        {
            return EmailSendBlocker.MissingProviderInvoiceId;
        }

        return EmailSendBlocker.None;
    }

    public async Task<EmailDeliveryOutcome> SendAsync(
        IssuedInvoice invoice,
        Cliente cliente,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        switch (BlockerFor(
                    invoice,
                    cliente,
                    stampProvider.CapabilitiesFor(invoice.ProviderName).CanSendEmail))
        {
            case EmailSendBlocker.Cancelled:
                return EmailDeliveryOutcome.NotSent(EmailMessages.Cancelled);
            case EmailSendBlocker.ProviderCannotSendEmail:
                return EmailDeliveryOutcome.NotSent(EmailMessages.NotSupported);
            case EmailSendBlocker.MissingClienteEmail:
                return EmailDeliveryOutcome.NotSent(EmailMessages.MissingClienteEmail);
            case EmailSendBlocker.MissingProviderInvoiceId:
                return EmailDeliveryOutcome.NotSent(EmailMessages.MissingProviderInvoiceId);
        }

        var email = cliente.Email.Trim();
        var result = await stampProvider.SendEmailAsync(
            invoice.ToStampReference(),
            email,
            cancellationToken);
        if (result.IsSuccess)
        {
            invoice.MarkEmailSent(email, now);
            await issuedInvoiceRepository.SaveAsync(invoice, cancellationToken);
            return EmailDeliveryOutcome.Success(EmailMessages.Sent(email));
        }

        var reason = string.Join(" ", result.Errors.Select(error => error.Message));
        invoice.MarkEmailFailed(email, reason);
        await issuedInvoiceRepository.SaveAsync(invoice, cancellationToken);
        return EmailDeliveryOutcome.NotSent(EmailMessages.Failed(reason));
    }

    /// <summary>
    /// Envía el Complemento de pago vigente del Pago al correo del Cliente. Un complemento
    /// cancelado no se envía.
    /// </summary>
    public async Task<EmailDeliveryOutcome> SendAsync(
        Payment payment,
        Cliente cliente,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        var complement = payment.ActiveComplement;
        var blocker = BlockerFor(
            complement,
            cliente,
            stampProvider.CapabilitiesFor(complement?.ProviderName ?? stampProvider.CurrentProviderName).CanSendEmail);
        switch (blocker)
        {
            case EmailSendBlocker.Cancelled:
                return EmailDeliveryOutcome.NotSent(PaymentMessages.ComplementCancelledEmail);
            case EmailSendBlocker.ProviderCannotSendEmail:
                return EmailDeliveryOutcome.NotSent(PaymentMessages.ComplementNotSupported);
            case EmailSendBlocker.MissingClienteEmail:
                return EmailDeliveryOutcome.NotSent(EmailMessages.MissingClienteEmail);
            case EmailSendBlocker.MissingProviderInvoiceId when complement is null:
                return EmailDeliveryOutcome.NotSent(PaymentMessages.MissingComplementForEmail);
            case EmailSendBlocker.MissingProviderInvoiceId:
                return EmailDeliveryOutcome.NotSent(EmailMessages.MissingProviderInvoiceId);
        }

        var email = cliente.Email.Trim();
        var result = await stampProvider.SendEmailAsync(
            complement!.ToStampReference(),
            email,
            cancellationToken);
        if (result.IsSuccess)
        {
            payment.MarkComplementEmailSent(email, now);
            await paymentRepository.SaveAsync(payment, cancellationToken);
            return EmailDeliveryOutcome.Success(PaymentMessages.ComplementSent(email));
        }

        var reason = string.Join(" ", result.Errors.Select(error => error.Message));
        payment.MarkComplementEmailFailed(email, reason);
        await paymentRepository.SaveAsync(payment, cancellationToken);
        return EmailDeliveryOutcome.NotSent(PaymentMessages.ComplementFailed(reason));
    }
}
