using Facturas.Domain.Facturacion;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class EfStampAttemptRepository(FacturasDbContext context) : IStampAttemptRepository
{
    public async Task<StampAttempt?> GetUnresolvedAsync(
        int draftInvoiceId,
        CancellationToken cancellationToken = default)
    {
        var record = await context.StampAttempts
            .AsNoTracking()
            .Where(attempt =>
                attempt.DraftInvoiceRecordId == draftInvoiceId &&
                StampAttempt.UnresolvedStatuses.Contains(attempt.Status))
            .OrderByDescending(attempt => attempt.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return record is null ? null : ToDomain(record);
    }

    public async Task<StampAttempt?> GetLatestAsync(
        int draftInvoiceId,
        CancellationToken cancellationToken = default)
    {
        var record = await context.StampAttempts
            .AsNoTracking()
            .Where(attempt => attempt.DraftInvoiceRecordId == draftInvoiceId)
            .OrderByDescending(attempt => attempt.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return record is null ? null : ToDomain(record);
    }

    public async Task<StampAttempt?> GetUnresolvedForPaymentAsync(
        int paymentId,
        CancellationToken cancellationToken = default)
    {
        var record = await context.StampAttempts
            .AsNoTracking()
            .Where(attempt =>
                attempt.PaymentRecordId == paymentId &&
                StampAttempt.UnresolvedStatuses.Contains(attempt.Status))
            .OrderByDescending(attempt => attempt.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return record is null ? null : ToDomain(record);
    }

    public async Task<StampAttempt?> GetLatestForPaymentAsync(
        int paymentId,
        CancellationToken cancellationToken = default)
    {
        var record = await context.StampAttempts
            .AsNoTracking()
            .Where(attempt => attempt.PaymentRecordId == paymentId)
            .OrderByDescending(attempt => attempt.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return record is null ? null : ToDomain(record);
    }

    public async Task AddAsync(StampAttempt attempt, CancellationToken cancellationToken = default)
    {
        context.StampAttempts.Add(ToRecord(attempt));
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveAsync(StampAttempt attempt, CancellationToken cancellationToken = default)
    {
        var record = await context.StampAttempts
            .FirstOrDefaultAsync(
                candidate => candidate.IdempotencyKey == attempt.IdempotencyKey,
                cancellationToken);

        if (record is null)
        {
            throw new InvalidOperationException(
                $"El Intento de timbrado con llave {attempt.IdempotencyKey} ya no existe.");
        }

        record.Status = attempt.Status;
        record.ResolvedAt = attempt.ResolvedAt;
        record.Uuid = attempt.Uuid;
        record.Series = attempt.Series;
        record.Folio = attempt.Folio;
        record.ProviderInvoiceId = attempt.ProviderInvoiceId;
        record.Message = attempt.Message;

        await context.SaveChangesAsync(cancellationToken);
    }

    private static StampAttempt ToDomain(StampAttemptRecord record) => StampAttempt.Restore(
        record.Id,
        record.DraftInvoiceRecordId,
        record.IdempotencyKey,
        record.RequestBody,
        record.CreatedAt,
        record.Status,
        record.ResolvedAt,
        record.Uuid,
        record.Folio,
        record.ProviderInvoiceId,
        record.Message,
        record.PaymentRecordId,
        record.ProviderName,
        record.Series);

    private static StampAttemptRecord ToRecord(StampAttempt attempt) => new()
    {
        DraftInvoiceRecordId = attempt.DraftInvoiceId,
        PaymentRecordId = attempt.PaymentId,
        IdempotencyKey = attempt.IdempotencyKey,
        ProviderName = attempt.ProviderName,
        RequestBody = attempt.RequestBody,
        CreatedAt = attempt.CreatedAt,
        Status = attempt.Status,
        ResolvedAt = attempt.ResolvedAt,
        Uuid = attempt.Uuid,
        Series = attempt.Series,
        Folio = attempt.Folio,
        ProviderInvoiceId = attempt.ProviderInvoiceId,
        Message = attempt.Message,
    };
}
