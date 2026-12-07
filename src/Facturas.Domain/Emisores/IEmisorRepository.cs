namespace Facturas.Domain.Emisores;

/// <summary>
/// Puerto de persistencia del <see cref="Emisor"/>. La implementación vive fuera del dominio.
/// </summary>
public interface IEmisorRepository
{
    /// <summary>
    /// Devuelve el emisor configurado, o <c>null</c> si todavía no se ha capturado.
    /// </summary>
    Task<Emisor?> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Guarda un emisor nuevo o actualiza el existente.
    /// </summary>
    Task SaveAsync(Emisor emisor, CancellationToken cancellationToken = default);
}
