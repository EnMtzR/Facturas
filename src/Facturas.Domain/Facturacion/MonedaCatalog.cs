namespace Facturas.Domain.Facturacion;

/// <summary>
/// Catálogo c_Moneda acotado a las monedas que esta aplicación puede timbrar.
/// </summary>
public static class MonedaCatalog
{
    public const string Mxn = "MXN";

    public static IReadOnlyList<SatCatalogItem> All { get; } =
    [
        new("MXN", "Peso mexicano"),
        new("USD", "Dólar estadounidense"),
        new("EUR", "Euro"),
    ];

    public static IReadOnlySet<string> Codes { get; } =
        All.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);

    public static SatCatalogItem? Find(string? code) =>
        All.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.Ordinal));

    public static string Describe(string? code)
    {
        var item = Find(code);
        return item is null ? code ?? string.Empty : $"{item.Code} — {item.Description}";
    }
}
