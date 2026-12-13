using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

/// <summary>
/// Formulario de alta y edición de un Pago: la transferencia y una fila por Factura candidata.
/// Las filas no incluidas no entran al Pago aunque viajen en el POST.
/// </summary>
public sealed class PaymentFormModel
{
    public int? Id { get; set; }

    public int? ClienteId { get; set; }

    public DateTime? PaymentDate { get; set; } = DateTime.Today;

    public string FormaPago { get; set; } = FormaPagoCatalog.Transferencia;

    public string Moneda { get; set; } = MonedaCatalog.Mxn;

    public decimal? Total { get; set; }

    public string OperationNumber { get; set; } = string.Empty;

    public List<PaymentDocumentFormModel> Documents { get; set; } = [];
}

/// <summary>
/// Una fila del formulario de Pago. Incluye los datos de la Factura solo para mostrarlos; el
/// servidor los vuelve a leer de la Factura antes de guardar.
/// </summary>
public sealed class PaymentDocumentFormModel
{
    public int InvoiceId { get; set; }

    public bool Included { get; set; }

    public int? Partiality { get; set; }

    public decimal? PreviousBalance { get; set; }

    public decimal? PaidAmount { get; set; }

    public decimal? RemainingBalance { get; set; }

    public decimal? TaxBase { get; set; }

    public string InvoiceFolio { get; set; } = string.Empty;

    public string InvoiceUuid { get; set; } = string.Empty;

    public string InvoiceCurrency { get; set; } = string.Empty;

    public decimal InvoiceTotal { get; set; }

    public decimal InvoiceRemaining { get; set; }
}

/// <summary>
/// Datos para pintar el formulario de Pago: Clientes, catálogos y las filas de Facturas que
/// admite el Pago según su Cliente y su moneda.
/// </summary>
public sealed class PaymentFormViewModel
{
    public required PaymentFormModel Form { get; init; }

    public required IReadOnlyList<Cliente> Clientes { get; init; }

    public required string ClienteLabel { get; init; }

    public required bool IsEdit { get; init; }

    public required bool CanEmit { get; init; }

    public IReadOnlyList<SatCatalogItem> FormasPago => FormaPagoCatalog.PaymentForms;

    public IReadOnlyList<SatCatalogItem> Monedas => MonedaCatalog.All;

    public decimal PaidSum =>
        Form.Documents.Where(document => document.Included).Sum(document => document.PaidAmount ?? 0m);

    public bool HasCandidates => Form.Documents.Count > 0;
}
