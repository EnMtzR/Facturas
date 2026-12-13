namespace Facturas.Domain.Facturacion;

/// <summary>
/// Catálogo c_MotivoCancelacion del SAT. El motivo 01 exige el UUID de la Factura que sustituye
/// a la original; los demás no llevan sustituta.
/// </summary>
public static class CancellationReasonCatalog
{
    public const string ComprobanteConErroresConSustitucion = "01";

    public const string ComprobanteConErroresSinSustitucion = "02";

    public const string OperacionNoSeLlevoACabo = "03";

    public const string OperacionNombradaEnFacturaGlobal = "04";

    public static IReadOnlyList<SatCatalogItem> All { get; } =
    [
        new("01", "Comprobante emitido con errores con relación"),
        new("02", "Comprobante emitido con errores sin relación"),
        new("03", "No se llevó a cabo la operación"),
        new("04", "Operación nominativa relacionada en una factura global"),
    ];

    public static IReadOnlySet<string> Codes { get; } =
        All.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);

    public static SatCatalogItem? Find(string? code) =>
        All.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.Ordinal));

    public static bool IsValid(string? code) => Find(code) is not null;

    public static bool RequiresReplacementUuid(string? code) =>
        string.Equals(code, ComprobanteConErroresConSustitucion, StringComparison.Ordinal);

    public static string Describe(string? code)
    {
        var item = Find(code);
        return item is null ? code ?? string.Empty : $"{item.Code} — {item.Description}";
    }
}
