using Facturas.Domain.Configuracion;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class EfFactorRepository(FacturasDbContext context) : IFactorRepository
{
    public Task<Factor?> GetAsync(CancellationToken cancellationToken = default) =>
        context.Factores.OrderBy(factor => factor.Id).FirstOrDefaultAsync(cancellationToken);

    public async Task SaveAsync(Factor factor, CancellationToken cancellationToken = default)
    {
        if (factor.Id == 0)
        {
            context.Factores.Add(factor);
        }
        else
        {
            context.Factores.Update(factor);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
