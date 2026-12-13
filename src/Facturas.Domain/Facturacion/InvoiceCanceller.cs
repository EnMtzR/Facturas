using Facturas.Domain.Cobranza;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Resultado de pedir una cancelación. <c>Requested</c> y <c>Rejected</c> ya quedaron guardados
/// en el documento; <c>NotSent</c> no cambió su estado.
/// </summary>
public enum CancellationOutcomeStatus
{
    Requested,
    Rejected,
    NotSent,
}

public sealed record CancellationOutcome(CancellationOutcomeStatus Status, string Message)
{
    public bool Requested => Status == CancellationOutcomeStatus.Requested;

    public bool Rejected => Status == CancellationOutcomeStatus.Rejected;
}

/// <summary>
/// Resultado de consultar el estado de una Factura en el SAT.
/// </summary>
public sealed record StatusRefreshOutcome(bool Succeeded, string Message);

/// <summary>
/// Orquesta la Cancelación de una Factura o de un Complemento de pago con una regla central: el
/// estado solo llega a Cancelada por una consulta al SAT. Pedir la cancelación no bloquea nada y
/// es idempotente; un rechazo conserva el mensaje del SAT y permite reintentar. Una Factura con
/// Pagos registrados no se puede cancelar.
/// </summary>
public sealed class InvoiceCanceller(
    IStampProvider stampProvider,
    IIssuedInvoiceRepository issuedInvoiceRepository,
    IPaymentRepository paymentRepository)
{
    public async Task<CancellationOutcome> CancelAsync(
        IssuedInvoice invoice,
        string? reasonCode,
        string? replacementUuid,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        if (invoice.IsCancelled)
        {
            return NotSent(CancellationMessages.AlreadyCancelled);
        }

        if (invoice.Status == InvoiceStatus.CancellationInProgress)
        {
            return NotSent(CancellationMessages.AlreadyInProgress);
        }

        if (await BlockedByPaymentsAsync(invoice, cancellationToken) is string blocked)
        {
            return NotSent(blocked);
        }

        return await CancelCoreAsync(
            invoice,
            InvoiceWording,
            token => issuedInvoiceRepository.SaveAsync(invoice, token),
            reasonCode,
            replacementUuid,
            now,
            cancellationToken);
    }

    /// <summary>
    /// Cancela el Complemento de pago vigente del Pago. Si se cancela, el Pago vuelve a
    /// *Complemento cancelado* y puede reemitirse.
    /// </summary>
    public Task<CancellationOutcome> CancelAsync(
        Payment payment,
        string? reasonCode,
        string? replacementUuid,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        var complement = payment.ActiveComplement;
        if (complement is null)
        {
            return Task.FromResult(NotSent(PaymentMessages.MissingComplement));
        }

        return CancelCoreAsync(
            complement,
            ComplementWording,
            token => paymentRepository.SaveAsync(payment, token),
            reasonCode,
            replacementUuid,
            now,
            cancellationToken);
    }

    public async Task<StatusRefreshOutcome> RefreshStatusAsync(
        IssuedInvoice invoice,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        if (invoice.IsCancelled)
        {
            return new StatusRefreshOutcome(false, CancellationMessages.AlreadyCancelled);
        }

        return await RefreshStatusCoreAsync(
            invoice,
            InvoiceWording,
            token => issuedInvoiceRepository.SaveAsync(invoice, token),
            now,
            cancellationToken);
    }

    public async Task<StatusRefreshOutcome> RefreshStatusAsync(
        Payment payment,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        var complement = payment.ActiveComplement ?? payment.LatestComplement;
        if (complement is null)
        {
            return new StatusRefreshOutcome(false, PaymentMessages.MissingComplement);
        }

        if (complement.IsCancelled)
        {
            return new StatusRefreshOutcome(false, PaymentMessages.ComplementAlreadyCancelled);
        }

        return await RefreshStatusCoreAsync(
            complement,
            ComplementWording,
            token => paymentRepository.SaveAsync(payment, token),
            now,
            cancellationToken);
    }

    /// <summary>
    /// Una Factura con Pagos registrados no se cancela: el complemento vigente ampara un cobro
    /// que quedaría sin sustento. Se dice exactamente cuántos Pagos faltan por resolver.
    /// </summary>
    private async Task<string?> BlockedByPaymentsAsync(
        IssuedInvoice invoice,
        CancellationToken cancellationToken)
    {
        var payments = await paymentRepository.ListAsync(cancellationToken);
        var related = payments
            .Where(payment => payment.Documents.Any(document => document.IssuedInvoiceId == invoice.Id))
            .ToList();

        var activeComplements = related.Count(payment => payment.ActiveComplement is not null);
        var withoutComplement = related.Count(payment => payment.Status == PaymentStatus.WithoutComplement);
        if (activeComplements == 0 && withoutComplement == 0)
        {
            return null;
        }

        return PaymentMessages.CancellationBlockedByPayments(
            invoice.Folio,
            activeComplements,
            withoutComplement);
    }

    private async Task<CancellationOutcome> CancelCoreAsync(
        ICancellableCfdi document,
        CancellationWording wording,
        Func<CancellationToken, Task> save,
        string? reasonCode,
        string? replacementUuid,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (document.IsCancelled)
        {
            return NotSent(wording.AlreadyCancelled);
        }

        if (document.Status == InvoiceStatus.CancellationInProgress)
        {
            return NotSent(wording.AlreadyInProgress);
        }

        if (string.IsNullOrWhiteSpace(document.ProviderInvoiceId))
        {
            return NotSent(wording.MissingProviderInvoiceId);
        }

        var reason = reasonCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(reason))
        {
            return NotSent(CancellationMessages.MissingReason);
        }

        if (!CancellationReasonCatalog.IsValid(reason))
        {
            return NotSent(CancellationMessages.InvalidReason);
        }

        string? replacement = null;
        if (CancellationReasonCatalog.RequiresReplacementUuid(reason))
        {
            var trimmed = replacementUuid?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return NotSent(CancellationMessages.MissingReplacementUuid);
            }

            if (!Guid.TryParse(trimmed, out var parsed))
            {
                return NotSent(CancellationMessages.InvalidReplacementUuid);
            }

            replacement = parsed.ToString().ToUpperInvariant();
        }

        var result = await GuardAsync(
            () => stampProvider.CancelAsync(document.ProviderInvoiceId, reason, replacement, cancellationToken),
            () => CancellationProviderResult.Failed(wording.TransportFailure),
            cancellationToken);

        switch (result.Status)
        {
            case CancellationProviderStatus.Requested:
                document.MarkCancellationRequested(
                    reason,
                    replacement,
                    now,
                    result.AcknowledgementBase64,
                    wording.Requested);
                await save(cancellationToken);
                return new CancellationOutcome(CancellationOutcomeStatus.Requested, wording.Requested);

            case CancellationProviderStatus.Rejected:
                document.MarkCancellationRejected(
                    reason,
                    replacement,
                    now,
                    result.AcknowledgementBase64,
                    result.Message);
                await save(cancellationToken);
                return new CancellationOutcome(CancellationOutcomeStatus.Rejected, result.Message);

            default:
                return NotSent(result.Message);
        }
    }

    private async Task<StatusRefreshOutcome> RefreshStatusCoreAsync(
        ICancellableCfdi document,
        CancellationWording wording,
        Func<CancellationToken, Task> save,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (!stampProvider.Capabilities.CanQueryStatus)
        {
            return new StatusRefreshOutcome(false, wording.ProviderCannotQueryStatus);
        }

        if (string.IsNullOrWhiteSpace(document.ProviderInvoiceId))
        {
            return new StatusRefreshOutcome(false, wording.MissingProviderInvoiceIdForStatus);
        }

        var result = await GuardAsync(
            () => stampProvider.GetStatusAsync(document.ProviderInvoiceId, cancellationToken),
            () => Result<InvoiceStatusSnapshot>.Failure(
                [new("Cancelación", wording.StatusTransportFailure)]),
            cancellationToken);

        if (!result.IsSuccess || result.Value is null)
        {
            var detail = string.Join(" ", result.Errors.Select(error => error.Message));
            return new StatusRefreshOutcome(false, $"{wording.StatusUnavailable} {detail}".Trim());
        }

        document.ApplyStatus(result.Value, now);
        await save(cancellationToken);
        return new StatusRefreshOutcome(true, wording.StatusChecked);
    }

    private static CancellationOutcome NotSent(string message) =>
        new(CancellationOutcomeStatus.NotSent, message);

    private static async Task<T> GuardAsync<T>(
        Func<Task<T>> action,
        Func<T> onTransportFailure,
        CancellationToken cancellationToken)
    {
        try
        {
            return await action();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return onTransportFailure();
        }
    }

    private static readonly CancellationWording InvoiceWording = new(
        CancellationMessages.AlreadyCancelled,
        CancellationMessages.AlreadyInProgress,
        CancellationMessages.MissingProviderInvoiceId,
        CancellationMessages.MissingProviderInvoiceIdForStatus,
        CancellationMessages.ProviderCannotQueryStatus,
        CancellationMessages.StatusChecked,
        CancellationMessages.Requested,
        CancellationMessages.CancellationTransportFailure,
        CancellationMessages.StatusTransportFailure,
        CancellationMessages.StatusUnavailable);

    private static readonly CancellationWording ComplementWording = new(
        PaymentMessages.ComplementAlreadyCancelled,
        PaymentMessages.ComplementAlreadyInProgress,
        PaymentMessages.ComplementMissingProviderInvoiceId,
        PaymentMessages.ComplementMissingProviderInvoiceIdForStatus,
        PaymentMessages.ComplementProviderCannotQueryStatus,
        PaymentMessages.ComplementStatusChecked,
        PaymentMessages.ComplementCancellationRequested,
        PaymentMessages.ComplementCancellationTransportFailure,
        PaymentMessages.ComplementStatusTransportFailure,
        PaymentMessages.ComplementStatusUnavailable);

    private sealed record CancellationWording(
        string AlreadyCancelled,
        string AlreadyInProgress,
        string MissingProviderInvoiceId,
        string MissingProviderInvoiceIdForStatus,
        string ProviderCannotQueryStatus,
        string StatusChecked,
        string Requested,
        string TransportFailure,
        string StatusTransportFailure,
        string StatusUnavailable);
}
