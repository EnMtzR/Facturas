using Facturas.Domain.Facturacion;

namespace Facturas.Domain.Cobranza;

/// <summary>
/// Saldos y parcialidades por Factura calculados solo con los Pagos cuyo Complemento de pago
/// sigue vigente. Un Complemento cancelado devuelve su importe al saldo insoluto.
/// </summary>
public sealed class PaymentLedger
{
    private readonly Dictionary<int, decimal> _paid = [];
    private readonly Dictionary<int, int> _documents = [];

    public PaymentLedger(IEnumerable<Payment> payments)
    {
        foreach (var payment in payments)
        {
            if (payment.ActiveComplement is null)
            {
                continue;
            }

            foreach (var document in payment.Documents)
            {
                _paid[document.IssuedInvoiceId] =
                    _paid.GetValueOrDefault(document.IssuedInvoiceId) + document.PaidAmount;
                _documents[document.IssuedInvoiceId] =
                    _documents.GetValueOrDefault(document.IssuedInvoiceId) + 1;
            }
        }
    }

    public decimal PaidAmount(int invoiceId) => _paid.GetValueOrDefault(invoiceId);

    public int ActiveDocumentCount(int invoiceId) => _documents.GetValueOrDefault(invoiceId);

    /// <summary>Saldo insoluto de la Factura: su total menos lo que cubren los complementos vigentes.</summary>
    public decimal RemainingBalance(IssuedInvoice invoice) =>
        decimal.Round(invoice.Total - PaidAmount(invoice.Id), PaymentDocument.MaxDecimals);

    /// <summary>Parcialidad que corresponde al siguiente Complemento vigente de la Factura.</summary>
    public int NextPartiality(int invoiceId) => ActiveDocumentCount(invoiceId) + 1;

    public bool HasActiveDocuments(int invoiceId) => ActiveDocumentCount(invoiceId) > 0;
}
