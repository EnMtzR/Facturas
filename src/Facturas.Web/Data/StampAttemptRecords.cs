using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Web.Data;

/// <summary>
/// Registro persistido de un Intento de timbrado. La lógica vive en el dominio.
/// </summary>
public sealed class StampAttemptRecord
{
    public int Id { get; set; }

    public int? DraftInvoiceRecordId { get; set; }

    /// <summary>Pago al que pertenece el intento, cuando el Timbrado es de un Complemento de pago.</summary>
    public int? PaymentRecordId { get; set; }

    public Guid IdempotencyKey { get; set; }

    public string ProviderName { get; set; } = StampProviderNames.Default;

    public string RequestBody { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public StampAttemptStatus Status { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public string? Uuid { get; set; }

    public string? Series { get; set; }

    public string? Folio { get; set; }

    public string? ProviderInvoiceId { get; set; }

    public string? Message { get; set; }
}
