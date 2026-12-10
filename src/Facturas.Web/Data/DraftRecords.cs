using Facturas.Domain.Facturacion;

namespace Facturas.Web.Data;

/// <summary>
/// Registro persistido de un Borrador de factura. La lógica vive en el dominio.
/// </summary>
public sealed class DraftInvoiceRecord
{
    public int Id { get; set; }

    public int? ClienteId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DraftOrigin Origin { get; set; }

    public decimal? FactorValue { get; set; }

    public bool IsFactorApplied { get; set; }

    /// <summary>
    /// UUID del CFDI de origen, cuando el borrador nació de uno. Nulo en la captura manual y
    /// en los CFDI sin Timbre Fiscal Digital.
    /// </summary>
    public string? OriginCfdiUuid { get; set; }

    /// <summary>
    /// El timbrado quedó en duda y nadie lo verificó: el borrador está bloqueado.
    /// </summary>
    public bool IsStampUncertain { get; set; }

    /// <summary>
    /// Uso de CFDI de esta factura. Nulo cuando el borrador todavía no lo ha recibido del
    /// Cliente; así se distingue "nunca sembrado" de un valor ya elegido.
    /// </summary>
    public string? UsoCfdi { get; set; }

    public string FormaPago { get; set; } = FormaPagoCatalog.Efectivo;

    public string MetodoPago { get; set; } = MetodoPagoCatalog.Pue;

    public string Moneda { get; set; } = MonedaCatalog.Mxn;

    public decimal? TipoCambio { get; set; } = 1m;

    public List<DraftConceptRecord> Concepts { get; set; } = [];
}

/// <summary>
/// Registro persistido de un Concepto del Borrador de factura.
/// </summary>
public sealed class DraftConceptRecord
{
    public Guid Id { get; set; }

    public int DraftInvoiceRecordId { get; set; }

    public int Position { get; set; }

    public string ProductSatKey { get; set; } = string.Empty;

    public string UnitKey { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Unit { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal UnitValue { get; set; }

    public decimal OriginalUnitValue { get; set; }

    public decimal TaxRate { get; set; }
}
