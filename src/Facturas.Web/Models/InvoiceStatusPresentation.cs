using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

/// <summary>
/// Clases de Bootstrap para el Estado de la Factura. Vive en la capa web para que el dominio no
/// dependa de la presentación.
/// </summary>
public static class InvoiceStatusPresentation
{
    public static string BadgeClass(InvoiceStatus status) => status switch
    {
        InvoiceStatus.CancellationInProgress => "text-bg-info",
        InvoiceStatus.Cancelled => "text-bg-secondary",
        InvoiceStatus.CancellationRejected => "text-bg-danger",
        _ => "text-bg-success",
    };

    public static string HistoryBadgeClass(InvoiceHistoryEntry entry) =>
        entry.IsIssued ? BadgeClass(entry.IssuedStatus) : "text-bg-warning";
}
