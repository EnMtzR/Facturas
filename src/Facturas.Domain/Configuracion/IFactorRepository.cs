namespace Facturas.Domain.Configuracion;

/// <summary>
/// Puerto de persistencia del valor global del <see cref="Factor"/>. La implementación
/// vive fuera del dominio.
/// </summary>
public interface IFactorRepository
{
    Task<Factor?> GetAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(Factor factor, CancellationToken cancellationToken = default);
}
