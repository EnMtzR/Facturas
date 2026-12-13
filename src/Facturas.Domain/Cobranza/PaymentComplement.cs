using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Cobranza;

/// <summary>
/// El Complemento de pago timbrado de un Pago: el CFDI tipo P que ampara el cobro. Un Pago
/// puede tener varios si el anterior se cancela y se reemite; solo el vigente cuenta para el
/// saldo insoluto y la Parcialidad de las Facturas.
/// </summary>
public sealed class PaymentComplement : ICancellableCfdi
{
    public int Id { get; private set; }

    public string Uuid { get; private set; } = string.Empty;

    public string Folio { get; private set; } = string.Empty;

    /// <summary>Identificador del Complemento en el Proveedor de timbrado, para XML, PDF y correo.</summary>
    public string ProviderInvoiceId { get; private set; } = string.Empty;

    public DateTime StampedAt { get; private set; }

    /// <summary>Estado del Complemento frente al SAT.</summary>
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Vigente;

    public string? CancellationReason { get; private set; }

    public string? ReplacementUuid { get; private set; }

    public DateTime? CancellationRequestedAt { get; private set; }

    public string? CancellationMessage { get; private set; }

    public string? CancellationAcknowledgement { get; private set; }

    public string? CancelableStatus { get; private set; }

    public DateTime? StatusCheckedAt { get; private set; }

    public EmailStatus EmailStatus { get; private set; } = EmailStatus.NotSent;

    public string? EmailRecipient { get; private set; }

    public string? EmailFailureReason { get; private set; }

    public DateTime? EmailSentAt { get; private set; }

    public bool IsCancelled => Status == InvoiceStatus.Cancelled;

    /// <summary>El Complemento sigue amparando el Pago hasta que el SAT confirme su cancelación.</summary>
    public bool IsActive => !IsCancelled;

    public bool CanBeCancelled =>
        InvoiceStatusCatalog.CanBeCancelled(Status) && !string.IsNullOrWhiteSpace(ProviderInvoiceId);

    public bool HasCancellationAcknowledgement =>
        !string.IsNullOrWhiteSpace(CancellationAcknowledgement);

    /// <summary>Asigna el identificador que generó la persistencia. Solo lo usa el adaptador de datos.</summary>
    public void AssignId(int id) => Id = id;

    private PaymentComplement()
    {
    }

    internal static PaymentComplement Create(StampResult stamp, DateTime stampedAt) => new()
    {
        Uuid = stamp.Uuid!.Trim(),
        Folio = stamp.Folio!.Trim(),
        ProviderInvoiceId = stamp.ProviderInvoiceId?.Trim() ?? string.Empty,
        StampedAt = stampedAt,
    };

    public static PaymentComplement Restore(
        int id,
        string uuid,
        string folio,
        string providerInvoiceId,
        DateTime stampedAt,
        InvoiceStatus status,
        string? cancellationReason,
        string? replacementUuid,
        DateTime? cancellationRequestedAt,
        string? cancellationMessage,
        string? cancellationAcknowledgement,
        string? cancelableStatus,
        DateTime? statusCheckedAt,
        EmailStatus emailStatus,
        string? emailRecipient,
        string? emailFailureReason,
        DateTime? emailSentAt) => new()
        {
            Id = id,
            Uuid = uuid,
            Folio = folio,
            ProviderInvoiceId = providerInvoiceId,
            StampedAt = stampedAt,
            Status = status,
            CancellationReason = cancellationReason,
            ReplacementUuid = replacementUuid,
            CancellationRequestedAt = cancellationRequestedAt,
            CancellationMessage = cancellationMessage,
            CancellationAcknowledgement = cancellationAcknowledgement,
            CancelableStatus = cancelableStatus,
            StatusCheckedAt = statusCheckedAt,
            EmailStatus = emailStatus,
            EmailRecipient = emailRecipient,
            EmailFailureReason = emailFailureReason,
            EmailSentAt = emailSentAt,
        };

    public void MarkEmailSent(string recipient, DateTime sentAt)
    {
        EmailStatus = EmailStatus.Sent;
        EmailRecipient = recipient;
        EmailFailureReason = null;
        EmailSentAt = sentAt;
    }

    public void MarkEmailFailed(string recipient, string reason)
    {
        EmailStatus = EmailStatus.Failed;
        EmailRecipient = recipient;
        EmailFailureReason = reason;
        EmailSentAt = null;
    }

    public void MarkCancellationRequested(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message)
    {
        Status = InvoiceStatus.CancellationInProgress;
        SetCancellationRequest(reason, replacementUuid, requestedAt, acknowledgementBase64, message);
    }

    public void MarkCancellationRejected(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message)
    {
        Status = InvoiceStatus.CancellationRejected;
        SetCancellationRequest(reason, replacementUuid, requestedAt, acknowledgementBase64, message);
    }

    /// <summary>
    /// Aplica el estado que reportó el SAT. Solo esta vía deja el Complemento cancelado y
    /// devuelve el saldo insoluto a las Facturas.
    /// </summary>
    public void ApplyStatus(InvoiceStatusSnapshot snapshot, DateTime checkedAt)
    {
        StatusCheckedAt = checkedAt;
        CancelableStatus = snapshot.CancelableStatus;

        switch (snapshot.Status)
        {
            case SatInvoiceStatus.Cancelled:
                Status = InvoiceStatus.Cancelled;
                CancellationMessage = FirstFilled(
                    snapshot.CancellationStatusText,
                    snapshot.Message,
                    CancellationMessages.Cancelled);
                break;

            case SatInvoiceStatus.Cancelling:
                Status = InvoiceStatus.CancellationInProgress;
                CancellationMessage = FirstFilled(
                    snapshot.CancellationStatusText,
                    snapshot.Message,
                    CancellationMessages.InProgress);
                break;

            case SatInvoiceStatus.Vigente:
                switch (snapshot.CancellationState)
                {
                    case SatCancellationStatus.Rejected:
                    case SatCancellationStatus.Expired:
                        if (Status != InvoiceStatus.CancellationRejected ||
                            string.IsNullOrWhiteSpace(CancellationMessage))
                        {
                            CancellationMessage = FirstFilled(
                                snapshot.CancellationStatusText,
                                snapshot.Message,
                                CancellationMessages.Rejected);
                        }

                        Status = InvoiceStatus.CancellationRejected;
                        break;

                    case SatCancellationStatus.InProcess:
                        Status = InvoiceStatus.CancellationInProgress;
                        CancellationMessage = FirstFilled(
                            snapshot.CancellationStatusText,
                            snapshot.Message,
                            CancellationMessages.InProgress);
                        break;

                    case SatCancellationStatus.None:
                        if (Status == InvoiceStatus.CancellationInProgress)
                        {
                            Status = InvoiceStatus.Vigente;
                            CancellationMessage = CancellationMessages.NotRequested;
                        }
                        else if (Status == InvoiceStatus.Vigente)
                        {
                            CancellationMessage = snapshot.Message;
                        }

                        break;

                    case SatCancellationStatus.Unknown:
                        if (Status == InvoiceStatus.Vigente)
                        {
                            CancellationMessage = snapshot.Message;
                        }

                        break;
                }

                break;
        }
    }

    private void SetCancellationRequest(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message)
    {
        CancellationReason = reason;
        ReplacementUuid = replacementUuid;
        CancellationRequestedAt = requestedAt;
        CancellationAcknowledgement = acknowledgementBase64;
        CancellationMessage = message;
    }

    private static string FirstFilled(string? first, string? second, string fallback) =>
        !string.IsNullOrWhiteSpace(first) ? first
        : !string.IsNullOrWhiteSpace(second) ? second
        : fallback;
}
