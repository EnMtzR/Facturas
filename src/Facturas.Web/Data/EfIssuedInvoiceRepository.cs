using Facturas.Domain.Facturacion;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class EfIssuedInvoiceRepository(FacturasDbContext context) : IIssuedInvoiceRepository
{
    public async Task<IReadOnlyList<IssuedInvoice>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.IssuedInvoices
            .AsNoTracking()
            .Include(invoice => invoice.Concepts)
            .OrderByDescending(invoice => invoice.IssuedAt)
            .ThenByDescending(invoice => invoice.Id)
            .ToListAsync(cancellationToken);

    public Task<IssuedInvoice?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        context.IssuedInvoices
            .AsNoTracking()
            .Include(invoice => invoice.Concepts)
            .FirstOrDefaultAsync(invoice => invoice.Id == id, cancellationToken);

    public Task<IssuedInvoice?> GetByUuidAsync(string uuid, CancellationToken cancellationToken = default) =>
        context.IssuedInvoices
            .AsNoTracking()
            .Include(invoice => invoice.Concepts)
            .FirstOrDefaultAsync(invoice => invoice.Uuid == uuid, cancellationToken);

    public async Task AddAsync(IssuedInvoice invoice, CancellationToken cancellationToken = default)
    {
        context.IssuedInvoices.Add(invoice);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveAsync(IssuedInvoice invoice, CancellationToken cancellationToken = default)
    {
        context.IssuedInvoices.Update(invoice);
        await context.SaveChangesAsync(cancellationToken);
    }
}
