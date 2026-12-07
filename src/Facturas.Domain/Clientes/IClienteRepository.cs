namespace Facturas.Domain.Clientes;

/// <summary>
/// Puerto de persistencia del <see cref="Cliente"/>. La implementación vive fuera del dominio.
/// </summary>
public interface IClienteRepository
{
    Task<IReadOnlyList<Cliente>> ListAsync(CancellationToken cancellationToken = default);

    Task<Cliente?> GetAsync(int id, CancellationToken cancellationToken = default);

    Task SaveAsync(Cliente cliente, CancellationToken cancellationToken = default);
}
