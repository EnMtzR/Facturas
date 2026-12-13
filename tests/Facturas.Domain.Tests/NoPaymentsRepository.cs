using Facturas.Domain.Cobranza;

namespace Facturas.Domain.Tests;

/// <summary>
/// Repositorio de Pagos vacío para las pruebas que no ejercitan la Cobranza.
/// </summary>
internal sealed class NoPaymentsRepository : IPaymentRepository
{
    public Task<IReadOnlyList<Payment>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Payment>>([]);

    public Task<Payment?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult<Payment?>(null);

    public Task<int> AddAsync(Payment payment, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task SaveAsync(Payment payment, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task DeleteAsync(int id, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
