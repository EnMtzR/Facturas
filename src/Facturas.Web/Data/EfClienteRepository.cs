using Facturas.Domain.Clientes;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class EfClienteRepository(FacturasDbContext context) : IClienteRepository
{
    public async Task<IReadOnlyList<Cliente>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.Clientes
            .AsNoTracking()
            .OrderBy(cliente => cliente.LegalName)
            .ToListAsync(cancellationToken);

    public Task<Cliente?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        context.Clientes.FirstOrDefaultAsync(cliente => cliente.Id == id, cancellationToken);

    public async Task SaveAsync(Cliente cliente, CancellationToken cancellationToken = default)
    {
        if (cliente.Id == 0)
        {
            context.Clientes.Add(cliente);
        }
        else
        {
            context.Clientes.Update(cliente);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
