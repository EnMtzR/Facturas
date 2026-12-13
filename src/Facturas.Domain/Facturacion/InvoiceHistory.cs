using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;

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

/// <summary>Tipo de documento que muestra una fila del Historial.</summary>
public enum InvoiceHistoryDocumentType
{
    Invoice = 0,
    UncertainDraft = 1,
    PaymentComplement = 2,
}

/// <summary>Filtro por tipo del Historial.</summary>
public enum InvoiceHistoryDocumentFilter
{
    All = 0,
    Invoices = 1,
    Complements = 2,
}

/// <summary>
/// Una fila del historial: una Factura emitida, un Borrador de factura con Timbrado incierto o
/// un Complemento de pago. El tipo decide a dónde lleva su detalle y qué acciones ofrece.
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
    InvoiceHistoryDocumentType DocumentType = InvoiceHistoryDocumentType.Invoice,
    int? PaymentId = null,
    int? ComplementId = null)
{
    public bool IsIssued => Status == InvoiceHistoryStatus.Issued;

    public bool IsPaymentComplement => DocumentType == InvoiceHistoryDocumentType.PaymentComplement;

    public string TypeLabel => DocumentType switch
    {
        InvoiceHistoryDocumentType.PaymentComplement => "Complemento de pago",
        InvoiceHistoryDocumentType.UncertainDraft => "Borrador en duda",
        _ => "Factura",
    };

    public string StatusLabel => IsIssued
        ? InvoiceStatusCatalog.DescribeShort(IssuedStatus)
        : "En duda";

    /// <summary>
    /// La entrada se puede cancelar solo si su XML está disponible y su estado lo permite. Un
    /// borrador en duda no es un CFDI y no se cancela.
    /// </summary>
    public bool CanCancel =>
        IsIssued && CanDownload && InvoiceStatusCatalog.CanBeCancelled(IssuedStatus);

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
        DocumentType: InvoiceHistoryDocumentType.Invoice);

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
        CanDownload: false,
        DocumentType: InvoiceHistoryDocumentType.UncertainDraft);

    /// <summary>
    /// Filas de los Complementos de pago de un Pago. Cada complemento es una entrada propia,
    /// incluidos los cancelados; <c>Id</c> es el del Pago y lleva a su detalle.
    /// </summary>
    public static IReadOnlyList<InvoiceHistoryEntry> FromPayment(Payment payment) =>
        payment.Complements
            .Select(complement => new InvoiceHistoryEntry(
                Id: payment.Id,
                Status: InvoiceHistoryStatus.Issued,
                Date: complement.StampedAt,
                Folio: complement.Folio,
                ClienteId: payment.ClienteId,
                ClienteName: payment.ClienteLegalName,
                ClienteRfc: payment.ClienteRfc,
                Total: payment.Total,
                Moneda: payment.Moneda,
                OriginCfdiUuid: null,
                CanDownload: !string.IsNullOrWhiteSpace(complement.ProviderInvoiceId),
                IssuedStatus: complement.Status,
                DocumentType: InvoiceHistoryDocumentType.PaymentComplement,
                PaymentId: payment.Id,
                ComplementId: complement.Id))
            .ToList();
}

/// <summary>
/// Filtros del historial. El rango de fechas incluye ambos días completos, el Cliente se
/// compara por su identificador y el tipo separa Facturas de Complementos de pago.
/// </summary>
public sealed record InvoiceHistoryFilter(
    DateTime? From,
    DateTime? To,
    int? ClienteId,
    InvoiceHistoryDocumentFilter Type = InvoiceHistoryDocumentFilter.All)
{
    public static readonly InvoiceHistoryFilter None = new(null, null, null);

    public bool HasFilters =>
        From is not null ||
        To is not null ||
        ClienteId is not null ||
        Type != InvoiceHistoryDocumentFilter.All;

    public IReadOnlyList<InvoiceHistoryEntry> Apply(IEnumerable<InvoiceHistoryEntry> entries) =>
        entries
            .Where(Matches)
            .OrderByDescending(entry => entry.Date)
            .ThenByDescending(entry => entry.Id)
            .ToList();

    private bool Matches(InvoiceHistoryEntry entry) =>
        (From is null || entry.Date.Date >= From.Value.Date) &&
        (To is null || entry.Date.Date <= To.Value.Date) &&
        (ClienteId is null || entry.ClienteId == ClienteId) &&
        MatchesType(entry);

    private bool MatchesType(InvoiceHistoryEntry entry) => Type switch
    {
        InvoiceHistoryDocumentFilter.Invoices =>
            entry.DocumentType is InvoiceHistoryDocumentType.Invoice or InvoiceHistoryDocumentType.UncertainDraft,
        InvoiceHistoryDocumentFilter.Complements =>
            entry.DocumentType == InvoiceHistoryDocumentType.PaymentComplement,
        _ => true,
    };
}
