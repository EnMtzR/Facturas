using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Estado de un Intento de timbrado. Mientras no esté resuelto, la Factura no se puede
/// volver a timbrar ni editar.
/// </summary>
public enum StampAttemptStatus
{
    /// <summary>Persistido antes de enviar; el proceso pudo morir antes de recibir la respuesta.</summary>
    Pending = 0,

    /// <summary>El Proveedor de timbrado confirmó la Factura con UUID y folio.</summary>
    Stamped = 1,

    /// <summary>El Proveedor de timbrado rechazó la Factura; no se timbró nada.</summary>
    Rejected = 2,

    /// <summary>No se pudo saber qué pasó con el timbrado.</summary>
    Uncertain = 3,
}

/// <summary>
/// Intento de timbrado persistido antes de enviar. Guarda la llave de idempotencia y el
/// cuerpo exacto de la petición para que ningún reintento use datos distintos.
/// </summary>
public sealed class StampAttempt
{
    /// <summary>
    /// Estados que dejan el Intento sin resolver. Centraliza la regla que usan el dominio,
    /// la consulta de persistencia y el índice único de la base.
    /// </summary>
    public static readonly StampAttemptStatus[] UnresolvedStatuses =
    [
        StampAttemptStatus.Pending,
        StampAttemptStatus.Uncertain,
    ];

    public int Id { get; private set; }

    /// <summary>
    /// Borrador al que pertenece el intento. Pasa a <c>null</c> si el borrador se borra al
    /// registrar la Factura: el intento queda como bitácora de la llave y del UUID.
    /// </summary>
    public int? DraftInvoiceId { get; private set; }

    /// <summary>
    /// Pago al que pertenece el intento. Es la otra forma del Intento de timbrado: apunta a un
    /// Borrador de factura o a un Pago, nunca a los dos.
    /// </summary>
    public int? PaymentId { get; private set; }

    /// <summary>Llave UUID v4 del intento. Nunca cambia mientras el intento siga sin resolverse.</summary>
    public Guid IdempotencyKey { get; private set; }

    /// <summary>Nombre canónico del Proveedor de timbrado que atiende el intento.</summary>
    public string ProviderName { get; private set; } = StampProviderNames.Default;

    /// <summary>Cuerpo exacto de la petición, serializado. Se reenvía tal cual en cada reintento.</summary>
    public string RequestBody { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    public StampAttemptStatus Status { get; private set; }

    public DateTime? ResolvedAt { get; private set; }

    public string? Uuid { get; private set; }

    /// <summary>Serie reportada por el Proveedor de timbrado en un resultado incierto (5034).</summary>
    public string? Series { get; private set; }

    public string? Folio { get; private set; }

    public string? ProviderInvoiceId { get; private set; }

    public string? Message { get; private set; }

    public bool IsResolved => !UnresolvedStatuses.Contains(Status);

    private StampAttempt()
    {
    }

    /// <summary>
    /// Abre un Intento de timbrado nuevo. La llave la genera el llamador (UUID v4), para que
    /// el servicio pueda garantizar que solo se crea cuando no hay un intento sin resolver.
    /// </summary>
    public static StampAttempt Start(
        int draftInvoiceId,
        Guid idempotencyKey,
        string requestBody,
        DateTime createdAt,
        string? providerName = null) => new()
        {
            DraftInvoiceId = draftInvoiceId,
            IdempotencyKey = idempotencyKey,
            ProviderName = StampProviderNames.Normalize(providerName) ?? StampProviderNames.Default,
            RequestBody = requestBody,
            CreatedAt = createdAt,
            Status = StampAttemptStatus.Pending,
        };

    /// <summary>
    /// Abre el Intento de timbrado de un Pago. La llave la genera el llamador, igual que para
    /// un Borrador de factura, para que solo se abra cuando no hay otro sin resolver.
    /// </summary>
    public static StampAttempt StartForPayment(
        int paymentId,
        Guid idempotencyKey,
        string requestBody,
        DateTime createdAt,
        string? providerName = null) => new()
        {
            PaymentId = paymentId,
            IdempotencyKey = idempotencyKey,
            ProviderName = StampProviderNames.Normalize(providerName) ?? StampProviderNames.Default,
            RequestBody = requestBody,
            CreatedAt = createdAt,
            Status = StampAttemptStatus.Pending,
        };

    public static StampAttempt Restore(
        int id,
        int? draftInvoiceId,
        Guid idempotencyKey,
        string requestBody,
        DateTime createdAt,
        StampAttemptStatus status,
        DateTime? resolvedAt,
        string? uuid,
        string? folio,
        string? providerInvoiceId,
        string? message,
        int? paymentId = null,
        string? providerName = null,
        string? series = null) => new()
        {
            Id = id,
            DraftInvoiceId = draftInvoiceId,
            PaymentId = paymentId,
            IdempotencyKey = idempotencyKey,
            ProviderName = StampProviderNames.Normalize(providerName) ?? StampProviderNames.Default,
            RequestBody = requestBody,
            CreatedAt = createdAt,
            Status = status,
            ResolvedAt = resolvedAt,
            Uuid = uuid,
            Series = series,
            Folio = folio,
            ProviderInvoiceId = providerInvoiceId,
            Message = message,
        };

    public void MarkStamped(string uuid, string folio, string? providerInvoiceId, DateTime resolvedAt)
    {
        Status = StampAttemptStatus.Stamped;
        Uuid = uuid;
        Folio = folio;
        ProviderInvoiceId = providerInvoiceId;
        Message = null;
        ResolvedAt = resolvedAt;
    }

    public void MarkRejected(string message, DateTime resolvedAt)
    {
        Status = StampAttemptStatus.Rejected;
        Message = message;
        ResolvedAt = resolvedAt;
    }

    /// <summary>
    /// El intento sigue sin resolverse: la Factura queda bloqueada hasta que alguien verifique.
    /// Conserva la serie, el folio y el UUID que el proveedor haya reportado (por ejemplo en un
    /// 5034) para poder buscar o reintentar con folio explícito.
    /// </summary>
    public void MarkUncertain(
        string message,
        string? uuid = null,
        string? series = null,
        string? folio = null,
        string? providerInvoiceId = null)
    {
        Status = StampAttemptStatus.Uncertain;
        Message = message;
        ResolvedAt = null;

        if (!string.IsNullOrWhiteSpace(uuid))
        {
            Uuid = uuid.Trim();
        }

        if (!string.IsNullOrWhiteSpace(series))
        {
            Series = series.Trim();
        }

        if (!string.IsNullOrWhiteSpace(folio))
        {
            Folio = folio.Trim();
        }

        if (!string.IsNullOrWhiteSpace(providerInvoiceId))
        {
            ProviderInvoiceId = providerInvoiceId.Trim();
        }
    }
}
