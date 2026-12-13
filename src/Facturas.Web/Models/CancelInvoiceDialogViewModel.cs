using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

/// <summary>
/// Datos del diálogo de Cancelación que comparten el Historial y el detalle de la Factura.
/// El motivo 01 ofrece las Facturas del Historial como candidatas a sustituir, pero el UUID
/// también se puede escribir a mano.
/// </summary>
public sealed class CancelInvoiceDialogViewModel
{
    public required IReadOnlyList<IssuedInvoice> Candidates { get; init; }

    /// <summary>A dónde vuelve el controlador después de cancelar: <c>history</c>, <c>detail</c> o <c>payment</c>.</summary>
    public required string ReturnTo { get; init; }

    /// <summary>Nombre del documento con artículo, para el título y el texto del diálogo.</summary>
    public string DocumentName { get; init; } = "la factura";

    /// <summary>Etiqueta del UUID de sustitución cuando el motivo es 01.</summary>
    public string ReplacementLabel { get; init; } = "UUID de la Factura que sustituye a esta";

    public IReadOnlyList<SatCatalogItem> Reasons => CancellationReasonCatalog.All;
}
