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

    /// <summary>A dónde vuelve el controlador después de cancelar: <c>history</c> o <c>detail</c>.</summary>
    public required string ReturnTo { get; init; }

    public IReadOnlyList<SatCatalogItem> Reasons => CancellationReasonCatalog.All;
}
