using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Resultado de pedir una cancelación. <c>Requested</c> y <c>Rejected</c> ya quedaron guardados
/// en la Factura; <c>NotSent</c> no cambió su estado.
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
/// Orquesta la Cancelación de una Factura con una regla central: el estado solo llega a
/// Cancelada por una consulta al SAT. Pedir la cancelación no bloquea nada y es idempotente;
/// un rechazo conserva el mensaje del SAT y permite reintentar.
/// </summary>
public sealed class InvoiceCanceller(
    IStampProvider stampProvider,
    IIssuedInvoiceRepository issuedInvoiceRepository)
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

        if (string.IsNullOrWhiteSpace(invoice.ProviderInvoiceId))
        {
            return NotSent(CancellationMessages.MissingProviderInvoiceId);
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
            () => stampProvider.CancelAsync(invoice.ProviderInvoiceId, reason, replacement, cancellationToken),
            () => CancellationProviderResult.Failed(
                "No se pudo confirmar la cancelación: no hubo respuesta del Proveedor de timbrado. " +
                "Consulta el estado de la Factura antes de volver a intentar."),
            cancellationToken);

        switch (result.Status)
        {
            case CancellationProviderStatus.Requested:
                invoice.MarkCancellationRequested(
                    reason,
                    replacement,
                    now,
                    result.AcknowledgementBase64,
                    CancellationMessages.Requested);
                await issuedInvoiceRepository.SaveAsync(invoice, cancellationToken);
                return new CancellationOutcome(CancellationOutcomeStatus.Requested, CancellationMessages.Requested);

            case CancellationProviderStatus.Rejected:
                invoice.MarkCancellationRejected(
                    reason,
                    replacement,
                    now,
                    result.AcknowledgementBase64,
                    result.Message);
                await issuedInvoiceRepository.SaveAsync(invoice, cancellationToken);
                return new CancellationOutcome(CancellationOutcomeStatus.Rejected, result.Message);

            default:
                return NotSent(result.Message);
        }
    }

    public async Task<StatusRefreshOutcome> RefreshStatusAsync(
        IssuedInvoice invoice,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        if (invoice.IsCancelled)
        {
            return new StatusRefreshOutcome(false, CancellationMessages.CancelledFacturaCannotBeQueried);
        }

        if (!stampProvider.Capabilities.CanQueryStatus)
        {
            return new StatusRefreshOutcome(false, CancellationMessages.ProviderCannotQueryStatus);
        }

        if (string.IsNullOrWhiteSpace(invoice.ProviderInvoiceId))
        {
            return new StatusRefreshOutcome(false, CancellationMessages.MissingProviderInvoiceId);
        }

        var result = await GuardAsync(
            () => stampProvider.GetStatusAsync(invoice.ProviderInvoiceId, cancellationToken),
            () => Result<InvoiceStatusSnapshot>.Failure(
                [new("Cancelación", "No se pudo consultar el estado: no hubo respuesta del Proveedor de timbrado.")]),
            cancellationToken);

        if (!result.IsSuccess || result.Value is null)
        {
            var detail = string.Join(" ", result.Errors.Select(error => error.Message));
            return new StatusRefreshOutcome(false, CancellationMessages.StatusFailed(detail));
        }

        invoice.ApplyStatus(result.Value, now);
        await issuedInvoiceRepository.SaveAsync(invoice, cancellationToken);
        return new StatusRefreshOutcome(true, CancellationMessages.StatusChecked);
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
}
