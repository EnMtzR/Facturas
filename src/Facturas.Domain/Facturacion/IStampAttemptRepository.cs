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

    /// <summary>
    /// Devuelve el último Intento de timbrado del borrador, resuelto o no. Sirve para recuperar
    /// un estado que quedó a medias si la aplicación se reinició entre dos escrituras.
    /// </summary>
    Task<StampAttempt?> GetLatestAsync(int draftInvoiceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Devuelve el Intento de timbrado que aún no se resolvió para un Pago, si existe.
    /// </summary>
    Task<StampAttempt?> GetUnresolvedForPaymentAsync(int paymentId, CancellationToken cancellationToken = default);

    /// <summary>Devuelve el último Intento de timbrado del Pago, resuelto o no.</summary>
    Task<StampAttempt?> GetLatestForPaymentAsync(int paymentId, CancellationToken cancellationToken = default);

    Task AddAsync(StampAttempt attempt, CancellationToken cancellationToken = default);

    Task SaveAsync(StampAttempt attempt, CancellationToken cancellationToken = default);
}
