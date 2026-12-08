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
    public async Task<EmailDeliveryOutcome> SendAsync(
        IssuedInvoice invoice,
        Cliente cliente,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(invoice.ProviderInvoiceId))
        {
            return EmailDeliveryOutcome.NotSent(EmailMessages.MissingProviderInvoiceId);
        }

        if (!stampProvider.Capabilities.CanSendEmail)
        {
            return EmailDeliveryOutcome.NotSent(EmailMessages.NotSupported);
        }

        if (string.IsNullOrWhiteSpace(cliente.Email))
        {
            return EmailDeliveryOutcome.NotSent(EmailMessages.MissingClienteEmail);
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
