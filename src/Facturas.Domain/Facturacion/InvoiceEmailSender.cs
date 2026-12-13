using Facturas.Domain.Clientes;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Envía por correo una Factura timbrada al Cliente. El envío solo se intenta cuando el
/// Proveedor de timbrado declara la capacidad y el Cliente tiene correo registrado; en otro
/// caso no se llama al proveedor y se explica qué falta. El resultado se guarda en la Factura
/// para mostrarlo en su detalle.
/// </summary>
public sealed class InvoiceEmailSender(
    IStampProvider stampProvider,
    IIssuedInvoiceRepository issuedInvoiceRepository)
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

    public async Task<EmailDeliveryOutcome> SendAsync(
        IssuedInvoice invoice,
        Cliente cliente,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        switch (BlockerFor(invoice, cliente, stampProvider.Capabilities.CanSendEmail))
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
        var result = await stampProvider.SendEmailAsync(invoice.ProviderInvoiceId, email, cancellationToken);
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
}
