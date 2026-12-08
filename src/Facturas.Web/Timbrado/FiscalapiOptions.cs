namespace Facturas.Web.Timbrado;

/// <summary>
/// Configuración de Fiscalapi que vive en la máquina, nunca en la base de datos ni en el repositorio.
/// </summary>
public sealed class FiscalapiOptions
{
    public const string SectionName = "Fiscalapi";

    /// <summary>Ambiente contra el que se timbra: <c>Test</c> (sandbox) o <c>Live</c>.</summary>
    public string Environment { get; set; } = "Test";

    public string ApiKey { get; set; } = string.Empty;

    public string Tenant { get; set; } = string.Empty;

    /// <summary>
    /// Id de la persona emisora en Fiscalapi. Con él, Fiscalapi sella usando el CSD que vive en su panel;
    /// la aplicación nunca recibe ni guarda el certificado.
    /// </summary>
    public string IssuerPersonId { get; set; } = string.Empty;

    /// <summary>Timeout del HttpClient propio. Debe superar el fijo de 30 segundos del SDK.</summary>
    public int TimeoutSeconds { get; set; } = 90;

    public string? ApiUrl => Environment?.Trim().ToLowerInvariant() switch
    {
        "test" or "sandbox" or "pruebas" => "https://test.fiscalapi.com",
        "live" or "produccion" or "producción" => "https://live.fiscalapi.com",
        _ => null,
    };

    public string? ConfigurationError
    {
        get
        {
            if (ApiUrl is null)
            {
                return $"El ambiente de Fiscalapi configurado no es válido: usa Test o Live (valor actual: \"{Environment}\").";
            }

            if (string.IsNullOrWhiteSpace(ApiKey) ||
                string.IsNullOrWhiteSpace(Tenant) ||
                string.IsNullOrWhiteSpace(IssuerPersonId))
            {
                return "Falta configurar Fiscalapi en esta máquina: define Fiscalapi:ApiKey, Fiscalapi:Tenant " +
                       "y Fiscalapi:IssuerPersonId con variables de entorno o con user-secrets.";
            }

            return null;
        }
    }

    public bool IsConfigured => ConfigurationError is null;

    /// <summary>
    /// El SDK fija 30 segundos; se asegura un margen mayor incluso si la configuración trae menos.
    /// </summary>
    private const int MinimumTimeoutSeconds = 31;

    public TimeSpan Timeout => TimeSpan.FromSeconds(Math.Max(MinimumTimeoutSeconds, TimeoutSeconds));
}
