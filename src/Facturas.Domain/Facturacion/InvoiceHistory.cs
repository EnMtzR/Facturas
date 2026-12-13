using Facturas.Domain.Clientes;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Estado con el que una entrada aparece en el historial. Una Factura en duda pudo haberse
/// timbrado, pero nadie lo confirmó todavía.
/// </summary>
public enum InvoiceHistoryStatus
{
    /// <summary>El Proveedor de timbrado confirmó el UUID y el folio.</summary>
    Issued = 0,

    /// <summary>El Timbrado quedó en duda; la entrada no ofrece descargas.</summary>
    Uncertain = 1,
}

/// <summary>
/// Una fila del historial: o una Factura emitida, o un Borrador de factura con Timbrado incierto.
/// El estado decide si la entrada lleva al detalle de la Factura o al panel de verificación.
/// </summary>
public sealed record InvoiceHistoryEntry(
    int Id,
    InvoiceHistoryStatus Status,
    DateTime Date,
    string Folio,
    int? ClienteId,
    string ClienteName,
    string ClienteRfc,
    decimal Total,
    string Moneda,
    string? OriginCfdiUuid,
    bool CanDownload,
    InvoiceStatus IssuedStatus = InvoiceStatus.Vigente,
    bool CanCancel = false)
{
    public bool IsIssued => Status == InvoiceHistoryStatus.Issued;

    public string StatusLabel => IsIssued
        ? IssuedStatus switch
        {
            InvoiceStatus.CancellationInProgress => "En trámite",
            InvoiceStatus.Cancelled => "Cancelada",
            InvoiceStatus.CancellationRejected => "Rechazada",
            _ => "Timbrada",
        }
        : "En duda";

    public string StatusBadgeClass => IsIssued
        ? IssuedStatus switch
        {
            InvoiceStatus.CancellationInProgress => "text-bg-info",
            InvoiceStatus.Cancelled => "text-bg-secondary",
            InvoiceStatus.CancellationRejected => "text-bg-danger",
            _ => "text-bg-success",
        }
        : "text-bg-warning";

    /// <summary>
    /// Fila de una Factura emitida. <c>Id</c> es el de la Factura y lleva a su detalle.
    /// </summary>
    public static InvoiceHistoryEntry FromIssued(IssuedInvoice invoice) => new(
        Id: invoice.Id,
        Status: InvoiceHistoryStatus.Issued,
        Date: invoice.IssuedAt,
        Folio: invoice.Folio,
        ClienteId: invoice.ClienteId,
        ClienteName: invoice.ClienteLegalName,
        ClienteRfc: invoice.ClienteRfc,
        Total: invoice.Total,
        Moneda: invoice.Moneda,
        OriginCfdiUuid: invoice.OriginCfdiUuid,
        CanDownload: !string.IsNullOrWhiteSpace(invoice.ProviderInvoiceId),
        IssuedStatus: invoice.Status,
        CanCancel: invoice.CanBeCancelled);

    /// <summary>
    /// Fila de un Borrador de factura con Timbrado incierto. <c>Id</c> es el del borrador y lleva
    /// a su panel de verificación; no tiene folio ni descargas porque la Factura no se confirmó.
    /// La fecha es la del Intento de timbrado; sin intento registrado, la de creación del borrador.
    /// </summary>
    public static InvoiceHistoryEntry FromUncertain(
        DraftInvoice draft,
        Cliente? cliente,
        DateTime? attemptDate = null) => new(
        Id: draft.Id,
        Status: InvoiceHistoryStatus.Uncertain,
        Date: attemptDate ?? draft.CreatedAt,
        Folio: string.Empty,
        ClienteId: draft.ClienteId,
        ClienteName: cliente?.LegalName ?? "Sin Cliente",
        ClienteRfc: cliente?.Rfc ?? string.Empty,
        Total: draft.Total,
        Moneda: draft.Moneda,
        OriginCfdiUuid: draft.OriginCfdiUuid,
        CanDownload: false);
}

/// <summary>
/// Filtros del historial. El rango de fechas incluye ambos días completos y el Cliente se
/// compara por su identificador, no por nombre.
/// </summary>
public sealed record InvoiceHistoryFilter(DateTime? From, DateTime? To, int? ClienteId)
{
    public static readonly InvoiceHistoryFilter None = new(null, null, null);

    public bool HasFilters => From is not null || To is not null || ClienteId is not null;

    public IReadOnlyList<InvoiceHistoryEntry> Apply(IEnumerable<InvoiceHistoryEntry> entries) =>
        entries
            .Where(Matches)
            .OrderByDescending(entry => entry.Date)
            .ThenByDescending(entry => entry.Id)
            .ToList();

    private bool Matches(InvoiceHistoryEntry entry) =>
        (From is null || entry.Date.Date >= From.Value.Date) &&
        (To is null || entry.Date.Date <= To.Value.Date) &&
        (ClienteId is null || entry.ClienteId == ClienteId);
}
