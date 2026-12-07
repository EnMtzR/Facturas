namespace Facturas.Domain.Timbrado;

/// <summary>
/// Puerto del Proveedor de timbrado. La aplicación depende de esta interfaz, no de Fiscalapi.
/// Las implementaciones reales viven fuera del dominio.
/// </summary>
public interface IStampProvider
{
    /// <summary>
    /// Envía la Factura a timbrar. Devuelve el UUID y el folio cuando el timbrado es exitoso.
    /// </summary>
    Task<StampResult> StampAsync(StampRequest request, CancellationToken cancellationToken = default);
}
