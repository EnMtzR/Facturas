namespace Facturas.Domain.Facturacion;

/// <summary>
/// Catálogo c_FormaPago del SAT: cómo se cubrió el pago.
/// </summary>
public sealed record PaymentFormSat(string Code, string Description);

public static class PaymentFormCatalog
{
    public const string Cash = "01";

    public const string Undefined = "99";

    public static IReadOnlyList<PaymentFormSat> All { get; } =
    [
        new("01", "Efectivo"),
        new("02", "Cheque nominativo"),
        new("03", "Transferencia electrónica de fondos"),
        new("04", "Tarjeta de crédito"),
        new("05", "Monedero electrónico"),
        new("06", "Dinero electrónico"),
        new("08", "Vales de despensa"),
        new("12", "Dación en pago"),
        new("13", "Pago por subrogación"),
        new("14", "Pago por consignación"),
        new("15", "Condonación"),
        new("17", "Compensación"),
        new("23", "Novación"),
        new("24", "Confusión"),
        new("25", "Remisión de deuda"),
        new("26", "Prescripción o caducidad"),
        new("27", "A satisfacción del acreedor"),
        new("28", "Tarjeta de débito"),
        new("29", "Tarjeta de servicios"),
        new("30", "Aplicación de anticipos"),
        new("31", "Intermediario pagos"),
        new("98", "NA"),
        new("99", "Por definir"),
    ];

    public static IReadOnlySet<string> Codes { get; } = All.Select(form => form.Code).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// La forma de pago solo se puede usar con el método indicado. Las formas 98 y 99 existen
    /// únicamente para el método PPD; con PUE solo aplican de la 01 a la 31.
    /// </summary>
    public static bool AppliesTo(string code, string paymentMethodCode) => paymentMethodCode switch
    {
        PaymentMethodCatalog.PaidInFull => code is not (PaymentMethodCatalog.DeferredForm or Undefined)
            && Codes.Contains(code),
        PaymentMethodCatalog.Installments => Codes.Contains(code),
        _ => false,
    };
}

/// <summary>
/// Catálogo c_MetodoPago del SAT: si el pago se cubre en una sola exhibición o en varias.
/// </summary>
public sealed record PaymentMethodSat(string Code, string Description);

public static class PaymentMethodCatalog
{
    public const string PaidInFull = "PUE";

    public const string Installments = "PPD";

    /// <summary>Forma de pago reservada al método PPD.</summary>
    public const string DeferredForm = "98";

    public static IReadOnlyList<PaymentMethodSat> All { get; } =
    [
        new(PaidInFull, "Pago en una sola exhibición"),
        new(Installments, "Pago en parcialidades o diferido"),
    ];

    public static IReadOnlySet<string> Codes { get; } = All.Select(method => method.Code).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// El método PPD exige Condiciones de pago porque la fecha de pago todavía no se conoce.
    /// </summary>
    public static bool RequiresPaymentConditions(string code) => code == Installments;
}
