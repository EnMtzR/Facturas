namespace Facturas.Web.Timbrado;

/// <summary>
/// Configuración de Factura Digital que vive en la máquina, nunca en la base de datos ni en el
/// repositorio. Cada ambiente (Sandbox o Producción) tiene su propia cuenta y llave.
/// </summary>
public sealed class FacturadigitalOptions
{
    public const string SectionName = "Facturadigital";

    /// <summary>Ambiente contra el que se timbra: <c>Sandbox</c> por omisión o <c>Produccion</c>.</summary>
    public string Environment { get; set; } = "Sandbox";

    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// La API puede esperar hasta 120 segundos al proveedor de timbrado; por omisión se usan
    /// 180 segundos y nunca menos de 150.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 180;

    public string? ApiUrl => Environment?.Trim().ToLowerInvariant() switch
    {
        "sandbox" or "pruebas" or "test" => "https://sandbox-app.facturadigital.com.mx/api/v5",
        "produccion" or "producción" or "production" or "live" => "https://app.facturadigital.com.mx/api/v5",
        _ => null,
    };

    public string? ConfigurationError
    {
        get
        {
            if (ApiUrl is null)
            {
                return $"El ambiente de Factura Digital configurado no es válido: usa Sandbox o Produccion " +
                       $"(valor actual: \"{Environment}\").";
            }

            if (string.IsNullOrWhiteSpace(ApiKey))
            {
                return "Falta configurar Factura Digital en esta máquina: define Facturadigital:ApiKey " +
                       "con variables de entorno o con user-secrets.";
            }

            return null;
        }
    }

    public bool IsConfigured => ConfigurationError is null;

    private const int MinimumTimeoutSeconds = 150;

    public TimeSpan Timeout => TimeSpan.FromSeconds(Math.Max(MinimumTimeoutSeconds, TimeoutSeconds));
}
