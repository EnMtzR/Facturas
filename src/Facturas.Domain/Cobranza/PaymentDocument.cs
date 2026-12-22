using Facturas.Domain;
using Facturas.Domain.Facturacion;

namespace Facturas.Domain.Cobranza;

/// <summary>
/// Una Factura que cubre un Pago, con los datos que el SAT pide en el documento relacionado
/// del Complemento de pago: parcialidad, saldos, importe pagado y base de IVA.
/// </summary>
public sealed class PaymentDocument
{
    public const int MaxDecimals = 6;

    public const int MinPartiality = 1;

    public const int MaxPartiality = 999;

    public int Id { get; private set; }

    public int Position { get; private set; }

    /// <summary>Factura que se paga. El Complemento apunta a su UUID ya timbrado.</summary>
    public int IssuedInvoiceId { get; private set; }

    public string InvoiceUuid { get; private set; } = string.Empty;

    public string InvoiceFolio { get; private set; } = string.Empty;

    public string InvoiceSeries { get; private set; } = string.Empty;

    public string InvoiceCurrency { get; private set; } = string.Empty;

    /// <summary>Número consecutivo del Pago sobre esta Factura, contando solo complementos vigentes.</summary>
    public int Partiality { get; private set; }

    /// <summary>Saldo insoluto de la Factura antes de aplicar este Pago.</summary>
    public decimal PreviousBalance { get; private set; }

    /// <summary>Importe que este Pago aplica a la Factura.</summary>
    public decimal PaidAmount { get; private set; }

    /// <summary>Saldo insoluto que queda después de este Pago.</summary>
    public decimal RemainingBalance { get; private set; }

    /// <summary>Base de IVA proporcional al importe pagado.</summary>
    public decimal TaxBase { get; private set; }

    /// <summary>Tasa de IVA de la Factura; cero cuando la Factura no lleva impuestos.</summary>
    public decimal TaxRate { get; private set; }

    /// <summary>Clave c_ObjetoImp del documento relacionado.</summary>
    public string TaxObjectCode => TaxRate > 0m ? "02" : "01";

    /// <summary>Asigna el identificador que generó la persistencia. Solo lo usa el adaptador de datos.</summary>
    public void AssignId(int id) => Id = id;

    private PaymentDocument()
    {
    }

    internal static Result<PaymentDocument> Create(
        int position,
        IssuedInvoice invoice,
        string invoiceSeries,
        int partiality,
        decimal previousBalance,
        decimal paidAmount,
        decimal remainingBalance,
        decimal taxBase)
    {
        var errors = new List<ValidationError>();

        if (invoice.MetodoPago != MetodoPagoCatalog.Ppd)
        {
            errors.Add(new(
                nameof(IssuedInvoice),
                $"La Factura {invoice.Folio} no es PPD; solo las Facturas PPD llevan complemento de pago."));
        }

        if (invoice.IsCancelled)
        {
            errors.Add(new(
                nameof(IssuedInvoice),
                $"La Factura {invoice.Folio} está cancelada y no puede pagarse."));
        }
        else if (invoice.Status is not (InvoiceStatus.Vigente or InvoiceStatus.CancellationRejected))
        {
            errors.Add(new(
                nameof(IssuedInvoice),
                $"La Factura {invoice.Folio} no está vigente y no puede pagarse."));
        }

        if (invoice.HasMixedTaxRates)
        {
            errors.Add(new(
                nameof(IssuedInvoice),
                $"La Factura {invoice.Folio} mezcla tasas de IVA distintas o no conserva el detalle " +
                "de sus Conceptos; el complemento de pago todavía no sabe desglosarlas."));
        }

        if (partiality < MinPartiality || partiality > MaxPartiality)
        {
            errors.Add(new(
                nameof(Partiality),
                $"La parcialidad de la Factura {invoice.Folio} debe estar entre {MinPartiality} y {MaxPartiality}."));
        }

        ValidateAmount(nameof(PreviousBalance), previousBalance, "El saldo anterior", errors);
        ValidateAmount(nameof(PaidAmount), paidAmount, "El importe pagado", errors);
        ValidateAmount(nameof(RemainingBalance), remainingBalance, "El saldo insoluto", errors);
        ValidateAmount(nameof(TaxBase), taxBase, "La base de IVA", errors);

        if (previousBalance <= 0m)
        {
            errors.Add(new(
                nameof(PreviousBalance),
                $"El saldo anterior de la Factura {invoice.Folio} debe ser mayor que cero."));
        }

        if (paidAmount <= 0m)
        {
            errors.Add(new(
                nameof(PaidAmount),
                $"El importe pagado de la Factura {invoice.Folio} debe ser mayor que cero."));
        }

        if (paidAmount > previousBalance)
        {
            errors.Add(new(
                nameof(PaidAmount),
                $"El importe pagado de la Factura {invoice.Folio} no puede ser mayor que su saldo anterior."));
        }

        if (remainingBalance < 0m)
        {
            errors.Add(new(
                nameof(RemainingBalance),
                $"El saldo insoluto de la Factura {invoice.Folio} no puede ser negativo."));
        }

        if (decimal.Round(previousBalance - paidAmount, MaxDecimals) != decimal.Round(remainingBalance, MaxDecimals))
        {
            errors.Add(new(
                nameof(RemainingBalance),
                $"El saldo insoluto de la Factura {invoice.Folio} debe ser el saldo anterior menos el importe pagado."));
        }

        var taxRate = invoice.TaxRate ?? 0m;
        if (decimal.Round(taxRate, MaxDecimals) != taxRate)
        {
            errors.Add(new(
                nameof(TaxRate),
                $"La tasa de IVA de la Factura {invoice.Folio} no debe tener más de {MaxDecimals} decimales."));
        }

        if (taxRate > 0m)
        {
            if (taxBase <= 0m)
            {
                errors.Add(new(
                    nameof(TaxBase),
                    $"La base de IVA de la Factura {invoice.Folio} debe ser mayor que cero."));
            }

            if (taxBase > paidAmount)
            {
                errors.Add(new(
                    nameof(TaxBase),
                    $"La base de IVA de la Factura {invoice.Folio} no puede ser mayor que el importe pagado."));
            }

            var expectedTax = decimal.Round(taxBase * taxRate, MaxDecimals, MidpointRounding.AwayFromZero);
            if (decimal.Round(taxBase + expectedTax, MaxDecimals) != decimal.Round(paidAmount, MaxDecimals))
            {
                errors.Add(new(
                    nameof(TaxBase),
                    $"La base de IVA de la Factura {invoice.Folio} no corresponde al importe pagado " +
                    $"con la tasa de IVA {taxRate:0.######}."));
            }
        }
        else if (taxBase != 0m)
        {
            errors.Add(new(
                nameof(TaxBase),
                $"La Factura {invoice.Folio} no lleva IVA; su base de IVA debe ser cero."));
        }

        if (errors.Count > 0)
        {
            return Result<PaymentDocument>.Failure(errors);
        }

        return Result<PaymentDocument>.Success(new PaymentDocument
        {
            Position = position,
            IssuedInvoiceId = invoice.Id,
            InvoiceUuid = invoice.Uuid,
            InvoiceFolio = invoice.Folio,
            InvoiceSeries = invoiceSeries,
            InvoiceCurrency = invoice.Moneda,
            Partiality = partiality,
            PreviousBalance = previousBalance,
            PaidAmount = paidAmount,
            RemainingBalance = remainingBalance,
            TaxBase = taxBase,
            TaxRate = taxRate,
        });
    }

    public static PaymentDocument Restore(
        int id,
        int position,
        int issuedInvoiceId,
        string invoiceUuid,
        string invoiceFolio,
        string invoiceSeries,
        string invoiceCurrency,
        int partiality,
        decimal previousBalance,
        decimal paidAmount,
        decimal remainingBalance,
        decimal taxBase,
        decimal taxRate) => new()
        {
            Id = id,
            Position = position,
            IssuedInvoiceId = issuedInvoiceId,
            InvoiceUuid = invoiceUuid,
            InvoiceFolio = invoiceFolio,
            InvoiceSeries = invoiceSeries,
            InvoiceCurrency = invoiceCurrency,
            Partiality = partiality,
            PreviousBalance = previousBalance,
            PaidAmount = paidAmount,
            RemainingBalance = remainingBalance,
            TaxBase = taxBase,
            TaxRate = taxRate,
        };

    /// <summary>Base de IVA proporcional al primer pago de una Factura.</summary>
    public static decimal DefaultTaxBase(decimal paidAmount, decimal taxRate) =>
        taxRate <= 0m
            ? 0m
            : decimal.Round(paidAmount / (1m + taxRate), MaxDecimals, MidpointRounding.AwayFromZero);

    private static void ValidateAmount(
        string field,
        decimal value,
        string label,
        List<ValidationError> errors)
    {
        if (value < 0m)
        {
            errors.Add(new(field, $"{label} no puede ser negativo."));
        }

        if (decimal.Round(value, MaxDecimals) != value)
        {
            errors.Add(new(field, $"{label} no debe tener más de {MaxDecimals} decimales."));
        }
    }
}
