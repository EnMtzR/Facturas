namespace Facturas.Domain.Timbrado;

/// <summary>
/// Capacidades que declara el Proveedor de timbrado. Quien consume la interfaz debe consultarlas
/// antes de ofrecer correo o consulta de estado: ninguna se asume.
/// </summary>
public sealed record StampProviderCapabilities(
    bool CanSendEmail,
    bool CanQueryStatus,
    bool SupportsIdempotentRetry = true)
{
    public static StampProviderCapabilities None => new(CanSendEmail: false, CanQueryStatus: false);
}
