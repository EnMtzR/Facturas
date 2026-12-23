using Facturas.Domain.Cobranza;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class EfPaymentRepository(FacturasDbContext context) : IPaymentRepository
{
    public async Task<IReadOnlyList<Payment>> ListAsync(CancellationToken cancellationToken = default)
    {
        var records = await context.Payments
            .Include(payment => payment.Documents)
            .Include(payment => payment.Complements)
            .AsNoTracking()
            .OrderByDescending(payment => payment.PaymentDate)
            .ThenByDescending(payment => payment.Id)
            .ToListAsync(cancellationToken);

        return records.Select(ToDomain).ToList();
    }

    public async Task<Payment?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var record = await context.Payments
            .Include(payment => payment.Documents)
            .Include(payment => payment.Complements)
            .AsNoTracking()
            .FirstOrDefaultAsync(payment => payment.Id == id, cancellationToken);

        return record is null ? null : ToDomain(record);
    }

    public async Task<int> AddAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        var record = new PaymentRecord();
        ApplyScalars(payment, record);
        foreach (var document in payment.Documents)
        {
            var documentRecord = new PaymentDocumentRecord();
            Apply(document, documentRecord);
            record.Documents.Add(documentRecord);
        }

        foreach (var complement in payment.Complements)
        {
            var complementRecord = new PaymentComplementRecord();
            Apply(complement, complementRecord);
            record.Complements.Add(complementRecord);
        }

        context.Payments.Add(record);
        await context.SaveChangesAsync(cancellationToken);

        payment.AssignId(record.Id);
        AssignChildIds(payment, record);
        return record.Id;
    }

    public async Task SaveAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        var record = await context.Payments
            .Include(existing => existing.Documents)
            .Include(existing => existing.Complements)
            .FirstOrDefaultAsync(existing => existing.Id == payment.Id, cancellationToken);

        if (record is null)
        {
            throw new InvalidOperationException($"El Pago {payment.Id} ya no existe.");
        }

        ApplyScalars(payment, record);

        var incomingDocuments = payment.Documents
            .Where(document => document.Id > 0)
            .Select(document => document.Id)
            .ToHashSet();
        var incomingNewInvoices = payment.Documents
            .Where(document => document.Id == 0)
            .Select(document => document.IssuedInvoiceId)
            .ToHashSet();
        foreach (var removed in record.Documents
                     .Where(document =>
                         !incomingDocuments.Contains(document.Id) &&
                         !incomingNewInvoices.Contains(document.IssuedInvoiceId))
                     .ToList())
        {
            context.PaymentDocuments.Remove(removed);
        }

        foreach (var document in payment.Documents)
        {
            var existing = document.Id > 0
                ? record.Documents.FirstOrDefault(candidate => candidate.Id == document.Id)
                : record.Documents.FirstOrDefault(candidate => candidate.IssuedInvoiceId == document.IssuedInvoiceId);
            if (existing is null)
            {
                existing = new PaymentDocumentRecord();
                record.Documents.Add(existing);
            }

            Apply(document, existing);
        }

        foreach (var complement in payment.Complements)
        {
            var existing = complement.Id > 0
                ? record.Complements.FirstOrDefault(candidate => candidate.Id == complement.Id)
                : record.Complements.FirstOrDefault(candidate =>
                    string.Equals(candidate.Uuid, complement.Uuid, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                existing = new PaymentComplementRecord();
                record.Complements.Add(existing);
            }

            Apply(complement, existing);
        }

        await context.SaveChangesAsync(cancellationToken);
        AssignChildIds(payment, record);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var record = await context.Payments.FindAsync([id], cancellationToken);
        if (record is null)
        {
            return;
        }

        context.Payments.Remove(record);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static void ApplyScalars(Payment payment, PaymentRecord record)
    {
        record.ClienteId = payment.ClienteId;
        record.ClienteRfc = payment.ClienteRfc;
        record.ClienteLegalName = payment.ClienteLegalName;
        record.PaymentDate = payment.PaymentDate;
        record.FormaPago = payment.FormaPago;
        record.Moneda = payment.Moneda;
        record.Total = payment.Total;
        record.OperationNumber = payment.OperationNumber;
        record.IsStampUncertain = payment.IsStampUncertain;
        record.CreatedAt = payment.CreatedAt;
    }

    private static void Apply(PaymentDocument document, PaymentDocumentRecord record)
    {
        record.Position = document.Position;
        record.IssuedInvoiceId = document.IssuedInvoiceId;
        record.InvoiceUuid = document.InvoiceUuid;
        record.InvoiceFolio = document.InvoiceFolio;
        record.InvoiceSeries = document.InvoiceSeries;
        record.InvoiceCurrency = document.InvoiceCurrency;
        record.Partiality = document.Partiality;
        record.PreviousBalance = document.PreviousBalance;
        record.PaidAmount = document.PaidAmount;
        record.RemainingBalance = document.RemainingBalance;
        record.TaxBase = document.TaxBase;
        record.TaxRate = document.TaxRate;
    }

    private static void Apply(PaymentComplement complement, PaymentComplementRecord record)
    {
        record.Uuid = complement.Uuid;
        record.Folio = complement.Folio;
        record.ProviderInvoiceId = complement.ProviderInvoiceId;
        record.ProviderName = complement.ProviderName;
        record.EmisorRfc = complement.EmisorRfc;
        record.ReceptorRfc = complement.ReceptorRfc;
        record.Total = complement.Total;
        record.XmlContent = complement.XmlContent;
        record.PdfContent = complement.PdfContent;
        record.StampedAt = complement.StampedAt;
        record.Status = complement.Status;
        record.CancellationReason = complement.CancellationReason;
        record.ReplacementUuid = complement.ReplacementUuid;
        record.CancellationRequestedAt = complement.CancellationRequestedAt;
        record.CancellationMessage = complement.CancellationMessage;
        record.CancellationAcknowledgement = complement.CancellationAcknowledgement;
        record.CancelableStatus = complement.CancelableStatus;
        record.StatusCheckedAt = complement.StatusCheckedAt;
        record.EmailStatus = complement.EmailStatus;
        record.EmailRecipient = complement.EmailRecipient;
        record.EmailFailureReason = complement.EmailFailureReason;
        record.EmailSentAt = complement.EmailSentAt;
    }

    private static Payment ToDomain(PaymentRecord record) => Payment.Restore(
        record.Id,
        record.ClienteId,
        record.ClienteRfc,
        record.ClienteLegalName,
        record.PaymentDate,
        record.FormaPago,
        record.Moneda,
        record.Total,
        record.OperationNumber,
        record.IsStampUncertain,
        record.CreatedAt,
        record.Documents
            .OrderBy(document => document.Position)
            .ThenBy(document => document.Id)
            .Select(document => PaymentDocument.Restore(
                document.Id,
                document.Position,
                document.IssuedInvoiceId,
                document.InvoiceUuid,
                document.InvoiceFolio,
                document.InvoiceSeries,
                document.InvoiceCurrency,
                document.Partiality,
                document.PreviousBalance,
                document.PaidAmount,
                document.RemainingBalance,
                document.TaxBase,
                document.TaxRate)),
        record.Complements
            .OrderBy(complement => complement.Id)
            .Select(complement => PaymentComplement.Restore(
                complement.Id,
                complement.Uuid,
                complement.Folio,
                complement.ProviderInvoiceId,
                complement.StampedAt,
                complement.Status,
                complement.CancellationReason,
                complement.ReplacementUuid,
                complement.CancellationRequestedAt,
                complement.CancellationMessage,
                complement.CancellationAcknowledgement,
                complement.CancelableStatus,
                complement.StatusCheckedAt,
                complement.EmailStatus,
                complement.EmailRecipient,
                complement.EmailFailureReason,
                complement.EmailSentAt,
                complement.ProviderName,
                complement.EmisorRfc,
                complement.ReceptorRfc,
                complement.Total,
                complement.XmlContent,
                complement.PdfContent)));

    private static void AssignChildIds(Payment payment, PaymentRecord record)
    {
        foreach (var document in payment.Documents.Where(document => document.Id == 0))
        {
            var match = record.Documents.FirstOrDefault(candidate =>
                candidate.Position == document.Position &&
                candidate.IssuedInvoiceId == document.IssuedInvoiceId);
            if (match is not null)
            {
                document.AssignId(match.Id);
            }
        }

        foreach (var complement in payment.Complements.Where(complement => complement.Id == 0))
        {
            var match = record.Complements.FirstOrDefault(candidate =>
                string.Equals(candidate.Uuid, complement.Uuid, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                complement.AssignId(match.Id);
            }
        }
    }
}
