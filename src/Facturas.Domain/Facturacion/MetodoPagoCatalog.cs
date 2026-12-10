namespace Facturas.Domain.Facturacion;

/// <summary>
/// Catálogo c_MetodoPago del SAT: la forma en que se paga la Factura.
/// </summary>
public static class MetodoPagoCatalog
{
    public const string Pue = "PUE";

    public const string Ppd = "PPD";

    public static IReadOnlyList<SatCatalogItem> All { get; } =
    [
        new("PUE", "Pago en una sola exhibición"),
        new("PPD", "Pago en parcialidades o diferido"),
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
