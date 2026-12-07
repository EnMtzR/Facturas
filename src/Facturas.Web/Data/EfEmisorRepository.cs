using Facturas.Domain.Emisores;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class EfEmisorRepository(FacturasDbContext context) : IEmisorRepository
{
    public Task<Emisor?> GetAsync(CancellationToken cancellationToken = default) =>
        context.Emisores.OrderBy(e => e.Id).FirstOrDefaultAsync(cancellationToken);

    public async Task SaveAsync(Emisor emisor, CancellationToken cancellationToken = default)
    {
        if (emisor.Id == 0)
        {
            context.Emisores.Add(emisor);
        }
        else
        {
            context.Emisores.Update(emisor);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
