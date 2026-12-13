namespace Facturas.Domain.Facturacion;

/// <summary>
/// Catálogo c_FormaPago acotado a las claves de uso habitual en esta aplicación.
/// </summary>
public static class FormaPagoCatalog
{
    public const string Efectivo = "01";

    public const string Transferencia = "03";

    public const string PorDefinir = "99";

    public static IReadOnlyList<SatCatalogItem> All { get; } =
    [
        new("01", "Efectivo"),
        new("02", "Cheque nominativo"),
        new("03", "Transferencia electrónica de fondos"),
        new("04", "Tarjeta de crédito"),
        new("05", "Monedero electrónico"),
        new("06", "Dinero electrónico"),
        new("08", "Vales de despensa"),
        new("28", "Tarjeta de débito"),
        new("29", "Tarjeta de servicios"),
        new("99", "Por definir"),
    ];

    public static IReadOnlySet<string> Codes { get; } =
        All.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Formas de pago que puede llevar un Pago. La clave 99 (Por definir) solo aplica a la
    /// Factura PPD; el Pago siempre conoce cómo se cobró.
    /// </summary>
    public static IReadOnlyList<SatCatalogItem> PaymentForms { get; } =
        All.Where(item => item.Code != PorDefinir).ToList();

    public static IReadOnlySet<string> PaymentCodes { get; } =
        PaymentForms.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);

    public static SatCatalogItem? Find(string? code) =>
        All.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.Ordinal));

    public static string Describe(string? code)
    {
        var item = Find(code);
        return item is null ? code ?? string.Empty : $"{item.Code} — {item.Description}";
    }
}
