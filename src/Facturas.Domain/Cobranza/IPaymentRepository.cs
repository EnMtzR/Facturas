namespace Facturas.Domain.Cobranza;

/// <summary>
/// Puerto de persistencia de los Pagos y sus Complementos. La implementación vive fuera del dominio.
/// </summary>
public interface IPaymentRepository
{
    Task<IReadOnlyList<Payment>> ListAsync(CancellationToken cancellationToken = default);

    Task<Payment?> GetAsync(int id, CancellationToken cancellationToken = default);

    Task<int> AddAsync(Payment payment, CancellationToken cancellationToken = default);

    Task SaveAsync(Payment payment, CancellationToken cancellationToken = default);

    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
