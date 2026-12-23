namespace Facturas.Web.Timbrado;

/// <summary>
/// Nombres del Proveedor de timbrado que se eligen en configuración. Conserva los alias del
/// espacio de nombres web para los consumidores existentes.
/// </summary>
public static class StampProviderNames
{
    public const string ConfigurationKey = Facturas.Domain.Timbrado.StampProviderNames.ConfigurationKey;
    public const string Fiscalapi = Facturas.Domain.Timbrado.StampProviderNames.Fiscalapi;
    public const string Facturadigital = Facturas.Domain.Timbrado.StampProviderNames.Facturadigital;
    public const string Simulated = Facturas.Domain.Timbrado.StampProviderNames.Simulated;
}
