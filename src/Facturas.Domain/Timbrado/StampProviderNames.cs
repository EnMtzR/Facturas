namespace Facturas.Domain.Timbrado;

/// <summary>
/// Nombres canónicos de los Proveedores de timbrado. Se guardan en los documentos y en los
/// Intentos de timbrado para enrutar las operaciones posteriores al proveedor que los emitió.
/// </summary>
public static class StampProviderNames
{
    public const string ConfigurationKey = "Timbrado:Provider";

    public const string Fiscalapi = "Fiscalapi";

    public const string Facturadigital = "Facturadigital";

    public const string Simulated = "Simulado";

    /// <summary>
    /// Nombre que se asigna a los documentos anteriores a la coexistencia de proveedores.
    /// </summary>
    public const string Default = Fiscalapi;

    public static readonly IReadOnlyList<string> All =
    [
        Fiscalapi,
        Facturadigital,
        Simulated,
    ];

    public static string? Normalize(string? value) =>
        All.FirstOrDefault(name => string.Equals(name, value?.Trim(), StringComparison.OrdinalIgnoreCase));
}
