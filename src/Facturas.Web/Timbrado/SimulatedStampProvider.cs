using Facturas.Domain.Timbrado;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Proveedor de timbrado simulado: devuelve un UUID y un folio sin salir a la red.
/// Permite recorrer el flujo completo y se usa en las pruebas.
/// </summary>
public sealed class SimulatedStampProvider : IStampProvider
{
    private static int _folio;

    public Task<StampResult> StampAsync(StampRequest request, CancellationToken cancellationToken = default)
    {
        var uuid = Guid.NewGuid().ToString().ToUpperInvariant();
        var folio = $"SIM-{Interlocked.Increment(ref _folio):D6}";
        return Task.FromResult(StampResult.Stamped(uuid, folio));
    }
}
