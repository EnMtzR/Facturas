using Facturas.Domain.Facturacion;

namespace Facturas.Web.Data;

/// <summary>
/// Registro persistido de un Pago. La lógica vive en el dominio; este registro solo existe para
/// que EF Core pueda rastrear los cambios de un agregado con colecciones.
/// </summary>
public sealed class PaymentRecord
{
    public int Id { get; set; }

    public int ClienteId { get; set; }

    public string ClienteRfc { get; set; } = string.Empty;

    public string ClienteLegalName { get; set; } = string.Empty;

    public DateTime PaymentDate { get; set; }

    public string FormaPago { get; set; } = string.Empty;

    public string Moneda { get; set; } = string.Empty;

    public decimal Total { get; set; }

    public string OperationNumber { get; set; } = string.Empty;

    public bool IsStampUncertain { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<PaymentDocumentRecord> Documents { get; set; } = [];

    public List<PaymentComplementRecord> Complements { get; set; } = [];
}

/// <summary>Registro persistido de una Factura cubierta por un Pago.</summary>
public sealed class PaymentDocumentRecord
{
    public int Id { get; set; }

    public int PaymentRecordId { get; set; }

    public int Position { get; set; }

    public int IssuedInvoiceId { get; set; }

    public string InvoiceUuid { get; set; } = string.Empty;

    public string InvoiceFolio { get; set; } = string.Empty;

    public string InvoiceSeries { get; set; } = string.Empty;

    public string InvoiceCurrency { get; set; } = string.Empty;

    public int Partiality { get; set; }

    public decimal PreviousBalance { get; set; }

    public decimal PaidAmount { get; set; }

    public decimal RemainingBalance { get; set; }

    public decimal TaxBase { get; set; }

    public decimal TaxRate { get; set; }
}

/// <summary>Registro persistido de un Complemento de pago emitido.</summary>
public sealed class PaymentComplementRecord
{
    public int Id { get; set; }

    public int PaymentRecordId { get; set; }

    public string Uuid { get; set; } = string.Empty;

    public string Folio { get; set; } = string.Empty;

    public string ProviderInvoiceId { get; set; } = string.Empty;

    public string ProviderName { get; set; } = string.Empty;

    public string EmisorRfc { get; set; } = string.Empty;

    public string ReceptorRfc { get; set; } = string.Empty;

    public decimal Total { get; set; }

    public byte[]? XmlContent { get; set; }

    public byte[]? PdfContent { get; set; }

    public DateTime StampedAt { get; set; }

    public InvoiceStatus Status { get; set; }

    public string? CancellationReason { get; set; }

    public string? ReplacementUuid { get; set; }

    public DateTime? CancellationRequestedAt { get; set; }

    public string? CancellationMessage { get; set; }

    public string? CancellationAcknowledgement { get; set; }

    public string? CancelableStatus { get; set; }

    public DateTime? StatusCheckedAt { get; set; }

    public EmailStatus EmailStatus { get; set; }

    public string? EmailRecipient { get; set; }

    public string? EmailFailureReason { get; set; }

    public DateTime? EmailSentAt { get; set; }
}
