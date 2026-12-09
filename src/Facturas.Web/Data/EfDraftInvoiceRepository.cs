using Facturas.Domain.Facturacion;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class EfDraftInvoiceRepository(FacturasDbContext context) : IDraftInvoiceRepository
{
    public Task<DraftInvoice> CreateAsync(CancellationToken cancellationToken = default) =>
        CreateAsync(DraftOrigin.Manual, factorValue: null, cancellationToken: cancellationToken);

    public async Task<DraftInvoice> CreateAsync(
        DraftOrigin origin,
        decimal? factorValue,
        string? originCfdiUuid = null,
        string? useCfdi = null,
        CancellationToken cancellationToken = default)
    {
        var record = new DraftInvoiceRecord
        {
            CreatedAt = DateTime.Now,
            Origin = origin,
            FactorValue = factorValue,
            OriginCfdiUuid = originCfdiUuid,
            UsoCfdi = string.IsNullOrWhiteSpace(useCfdi) ? DraftInvoice.DefaultUsoCfdi : useCfdi.Trim().ToUpperInvariant(),
            PaymentFormCode = PaymentFormCatalog.Cash,
            PaymentMethodCode = PaymentMethodCatalog.PaidInFull,
        };
        context.DraftInvoices.Add(record);
        await context.SaveChangesAsync(cancellationToken);

        return ToDomain(record);
    }

    public async Task<DraftInvoice?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var record = await context.DraftInvoices
            .Include(draft => draft.Concepts)
            .AsNoTracking()
            .FirstOrDefaultAsync(draft => draft.Id == id, cancellationToken);

        return record is null ? null : ToDomain(record);
    }

    public async Task<IReadOnlyList<DraftInvoice>> ListUncertainAsync(
        CancellationToken cancellationToken = default)
    {
        var records = await context.DraftInvoices
            .Include(draft => draft.Concepts)
            .AsNoTracking()
            .Where(draft => draft.IsStampUncertain)
            .ToListAsync(cancellationToken);

        return records.Select(ToDomain).ToList();
    }

    public async Task SaveAsync(DraftInvoice draft, CancellationToken cancellationToken = default)
    {
        var record = await context.DraftInvoices
            .Include(existing => existing.Concepts)
            .FirstOrDefaultAsync(existing => existing.Id == draft.Id, cancellationToken);

        if (record is null)
        {
            throw new InvalidOperationException($"El borrador {draft.Id} ya no existe.");
        }

        record.ClienteId = draft.ClienteId;
        record.Origin = draft.Origin;
        record.FactorValue = draft.FactorValue;
        record.IsFactorApplied = draft.IsFactorApplied;
        record.IsStampUncertain = draft.IsStampUncertain;
        record.OriginCfdiUuid = draft.OriginCfdiUuid;
        record.UsoCfdi = draft.UsoCfdi;
        record.PaymentFormCode = draft.PaymentFormCode;
        record.PaymentMethodCode = draft.PaymentMethodCode;
        record.PaymentConditions = draft.PaymentConditions;
        record.IsUsoCfdiChosen = draft.IsUsoCfdiChosen;

        foreach (var removed in record.Concepts.Where(line => draft.Concepts.All(candidate => candidate.Id != line.Id)).ToList())
        {
            context.DraftConcepts.Remove(removed);
        }

        var position = 0;
        foreach (var line in draft.Concepts)
        {
            var existing = record.Concepts.FirstOrDefault(candidate => candidate.Id == line.Id);
            if (existing is null)
            {
                var newRecord = ToRecord(line);
                newRecord.DraftInvoiceRecordId = record.Id;
                newRecord.Position = position;
                context.DraftConcepts.Add(newRecord);
                position++;
                continue;
            }

            existing.Position = position;
            existing.ProductSatKey = line.ProductSatKey;
            existing.UnitKey = line.UnitKey;
            existing.Description = line.Description;
            existing.Unit = line.Unit;
            existing.Quantity = line.Quantity;
            existing.UnitValue = line.UnitValue;
            existing.OriginalUnitValue = line.OriginalUnitValue;
            existing.TaxRate = line.TaxRate;
            position++;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var record = await context.DraftInvoices.FindAsync([id], cancellationToken);
        if (record is null)
        {
            return;
        }

        context.DraftInvoices.Remove(record);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static DraftInvoice ToDomain(DraftInvoiceRecord record) => DraftInvoice.Restore(
        record.Id,
        record.ClienteId,
        record.CreatedAt,
        record.Origin,
        record.FactorValue,
        record.IsFactorApplied,
        record.IsStampUncertain,
        record.Concepts
            .OrderBy(line => line.Position)
            .ThenBy(line => line.Id)
            .Select(line => new DraftConceptState(
                line.Id,
                line.ProductSatKey,
                line.UnitKey,
                line.Description,
                line.Quantity,
                line.UnitValue,
                line.TaxRate,
                line.Unit,
                line.OriginalUnitValue)),
        record.OriginCfdiUuid,
        record.UsoCfdi,
        record.PaymentFormCode,
        record.PaymentMethodCode,
        record.PaymentConditions,
        record.IsUsoCfdiChosen);

    private static DraftConceptRecord ToRecord(DraftConcept line) => new()
    {
        Id = line.Id,
        ProductSatKey = line.ProductSatKey,
        UnitKey = line.UnitKey,
        Description = line.Description,
        Unit = line.Unit,
        Quantity = line.Quantity,
        UnitValue = line.UnitValue,
        OriginalUnitValue = line.OriginalUnitValue,
        TaxRate = line.TaxRate,
    };
}
