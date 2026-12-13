namespace Facturas.Domain.Facturacion;

/// <summary>
/// Estado de la Factura frente al SAT. La cancelabilidad que reporta el Proveedor de timbrado
/// no es parte del estado: es un dato vivo que solo se muestra al consultar.
/// </summary>
public enum InvoiceStatus
{
    /// <summary>La Factura es válida y acepta una solicitud de cancelación.</summary>
    Vigente = 0,

    /// <summary>El SAT recibió la solicitud y todavía no la resuelve.</summary>
    CancellationInProgress = 1,

    /// <summary>El SAT confirmó la cancelación; la Factura no vuelve a otro estado.</summary>
    Cancelled = 2,

    /// <summary>La cancelación no procedió; la Factura sigue vigente y se puede reintentar.</summary>
    CancellationRejected = 3,
}

/// <summary>
/// Descripciones del Estado de la Factura y la regla de cuándo se puede volver a cancelar.
/// </summary>
public static class InvoiceStatusCatalog
{
    public static string Describe(InvoiceStatus status) => status switch
    {
        InvoiceStatus.CancellationInProgress => "Cancelación en trámite",
        InvoiceStatus.Cancelled => "Cancelada",
        InvoiceStatus.CancellationRejected => "Cancelación rechazada",
        _ => "Vigente",
    };

    /// <summary>Etiqueta corta que usa el Historial.</summary>
    public static string DescribeShort(InvoiceStatus status) => status switch
    {
        InvoiceStatus.CancellationInProgress => "En trámite",
        InvoiceStatus.Cancelled => "Cancelada",
        InvoiceStatus.CancellationRejected => "Rechazada",
        _ => "Timbrada",
    };

    /// <summary>
    /// Una Factura cancelada o con cancelación en trámite no ofrece la acción de cancelar.
    /// Una rechazada sí, porque el SAT permite reintentar.
    /// </summary>
    public static bool CanBeCancelled(InvoiceStatus status) =>
        status is InvoiceStatus.Vigente or InvoiceStatus.CancellationRejected;
}
