namespace Facturas.Domain.Facturacion;

/// <summary>
/// Puerto de persistencia de los Intentos de timbrado. La implementación vive fuera del dominio.
/// </summary>
public interface IStampAttemptRepository
{
    /// <summary>
    /// Devuelve el Intento de timbrado que aún no se resolvió para un borrador, si existe.
    /// Nunca debe haber más de uno en ese estado.
    /// </summary>
    Task<StampAttempt?> GetUnresolvedAsync(int draftInvoiceId, CancellationToken cancellationToken = default);

    Task AddAsync(StampAttempt attempt, CancellationToken cancellationToken = default);

    Task SaveAsync(StampAttempt attempt, CancellationToken cancellationToken = default);
}
