using System.Text.Json;
using Facturas.Domain.Clientes;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Cobranza;

/// <summary>
/// Orquesta el Timbrado del Complemento de pago con las mismas reglas que una Factura: nunca se
/// adivina ni se emite dos veces. Antes de enviar persiste el Intento de timbrado con su llave
/// UUID v4 y el cuerpo exacto; ante un resultado incierto reintenta una vez con esa llave y, si
/// sigue sin confirmarse, el Pago queda bloqueado hasta que alguien verifique.
/// </summary>
public sealed class PaymentStamper(
    IStampProvider stampProvider,
    IStampAttemptRepository attemptRepository,
    IPaymentRepository paymentRepository)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private enum StampOperation
    {
        Stamp,
        Verify,
    }

    public async Task<PaymentStampOutcome> StampAsync(
        Payment payment,
        Cliente cliente,
        Emisor emisor,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        if (payment.IsStampUncertain)
        {
            return Blocked(PaymentMessages.Locked);
        }

        if (payment.ActiveComplement is not null)
        {
            return Blocked(PaymentMessages.ActiveComplementExists);
        }

        if (await attemptRepository.GetUnresolvedForPaymentAsync(payment.Id, cancellationToken) is not null)
        {
            await LockAsync(payment, cancellationToken);
            return Blocked(PaymentMessages.Locked);
        }

        var request = BuildRequest(payment, cliente, emisor, now);
        var attempt = StampAttempt.StartForPayment(
            payment.Id,
            Guid.NewGuid(),
            JsonSerializer.Serialize(request, JsonOptions),
            now);

        // El intento se persiste antes de enviar. Si el proceso muere de aquí en adelante,
        // el Pago queda bloqueado y el intento se puede verificar al reiniciar.
        await attemptRepository.AddAsync(attempt, cancellationToken);
        await LockAsync(payment, cancellationToken);

        var result = await SendAsync(attempt, cancellationToken);
        if (result.Status == StampStatus.Uncertain)
        {
            result = await SendAsync(attempt, cancellationToken);
        }

        return await ApplyAsync(payment, attempt, result, now, StampOperation.Stamp, cancellationToken);
    }

    /// <summary>
    /// Verifica un resultado incierto: reintenta con la llave original y, si el proveedor aún no
    /// confirma, busca el Complemento ya timbrado. Nunca abre una llave nueva.
    /// </summary>
    public async Task<PaymentStampOutcome> VerifyAsync(
        Payment payment,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        var attempt = await attemptRepository.GetUnresolvedForPaymentAsync(payment.Id, cancellationToken);
        if (attempt is null)
        {
            return await RecoverResolvedStateAsync(payment, cancellationToken);
        }

        if (!payment.IsStampUncertain)
        {
            await LockAsync(payment, cancellationToken);
        }

        var result = await SendAsync(attempt, cancellationToken);
        if (result.Status != StampStatus.Uncertain)
        {
            return await ApplyAsync(payment, attempt, result, now, StampOperation.Verify, cancellationToken);
        }

        var request = Deserialize(attempt);
        var lookup = await FindAsync(attempt, request, now, cancellationToken);
        if (lookup.IsSuccess && lookup.Value is not null)
        {
            return await ResolveStampedAsync(
                payment,
                attempt,
                lookup.Value,
                attempt.CreatedAt,
                PaymentMessages.ResolvedFromLookup,
                cancellationToken);
        }

        var message = lookup.IsSuccess
            ? PaymentMessages.VerificationNotFound
            : lookup.Errors.FirstOrDefault()?.Message ?? PaymentMessages.VerificationLookupFailed;
        return await MarkUncertainAsync(attempt, message, cancellationToken);
    }

    private async Task<PaymentStampOutcome> RecoverResolvedStateAsync(
        Payment payment,
        CancellationToken cancellationToken)
    {
        var latest = await attemptRepository.GetLatestForPaymentAsync(payment.Id, cancellationToken);

        switch (latest?.Status)
        {
            case StampAttemptStatus.Rejected:
                payment.ClearStampUncertain();
                await paymentRepository.SaveAsync(payment, cancellationToken);
                return new PaymentStampOutcome(
                    PaymentStampOutcomeStatus.Rejected,
                    null,
                    PaymentMessages.PreviousRejectionRecovered);

            case StampAttemptStatus.Stamped
                when !string.IsNullOrWhiteSpace(latest.Uuid) && !string.IsNullOrWhiteSpace(latest.Folio):
                return await ResolveStampedAsync(
                    payment,
                    latest,
                    StampResult.Stamped(latest.Uuid!, latest.Folio!, latest.ProviderInvoiceId),
                    latest.CreatedAt,
                    PaymentMessages.ResolvedFromLookup,
                    cancellationToken);

            default:
                return Blocked(PaymentMessages.NothingToVerify);
        }
    }

    private Task<Result<StampResult?>> FindAsync(
        StampAttempt attempt,
        PaymentStampRequest request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var criteria = new PaymentLookupCriteria(
            request.EmisorRfc,
            request.ReceptorRfc,
            request.Total,
            request.Documents.Select(document => document.InvoiceUuid).ToList(),
            attempt.CreatedAt.AddHours(-1),
            now);

        return GuardAsync(
            () => stampProvider.FindStampedPaymentAsync(criteria, cancellationToken),
            () => Result<StampResult?>.Failure(
                [new("Timbrado", PaymentMessages.VerificationLookupFailed)]),
            cancellationToken);
    }

    private async Task<PaymentStampOutcome> ApplyAsync(
        Payment payment,
        StampAttempt attempt,
        StampResult result,
        DateTime resolvedAt,
        StampOperation operation,
        CancellationToken cancellationToken) =>
        result.Status switch
        {
            StampStatus.Stamped => await ResolveStampedAsync(
                payment,
                attempt,
                result,
                attempt.CreatedAt,
                operation == StampOperation.Verify
                    ? PaymentMessages.ResolvedFromLookup
                    : PaymentMessages.Stamped,
                cancellationToken),
            StampStatus.Rejected => await ResolveRejectedAsync(
                payment,
                attempt,
                operation == StampOperation.Verify
                    ? PaymentMessages.VerifiedRejected(result.Message)
                    : PaymentMessages.RejectionDetail(result.Message),
                resolvedAt,
                cancellationToken),
            _ => await MarkUncertainAsync(attempt, PaymentMessages.Uncertain, cancellationToken),
        };

    private Task<StampResult> SendAsync(StampAttempt attempt, CancellationToken cancellationToken)
    {
        var request = Deserialize(attempt);

        return GuardAsync(
            () => stampProvider.StampPaymentAsync(request, attempt.IdempotencyKey, cancellationToken),
            () => StampResult.Uncertain(PaymentMessages.Uncertain),
            cancellationToken);
    }

    private async Task<PaymentStampOutcome> ResolveStampedAsync(
        Payment payment,
        StampAttempt attempt,
        StampResult result,
        DateTime stampedAt,
        string message,
        CancellationToken cancellationToken)
    {
        payment.ClearStampUncertain();
        var complement = payment.MarkComplementStamped(
            result.Uuid!,
            result.Folio!,
            result.ProviderInvoiceId,
            stampedAt);
        if (!complement.IsSuccess)
        {
            payment.MarkStampUncertain();
            await paymentRepository.SaveAsync(payment, cancellationToken);
            return new PaymentStampOutcome(
                PaymentStampOutcomeStatus.Uncertain,
                null,
                string.Join(" ", complement.Errors.Select(error => error.Message)));
        }

        // El intento se resuelve antes de guardar el Complemento: si el proceso muere en medio,
        // la verificación recupera el desenlace desde el último intento guardado.
        attempt.MarkStamped(result.Uuid!, result.Folio!, result.ProviderInvoiceId, stampedAt);
        await attemptRepository.SaveAsync(attempt, cancellationToken);

        await paymentRepository.SaveAsync(payment, cancellationToken);

        return new PaymentStampOutcome(PaymentStampOutcomeStatus.Stamped, complement.Value, message);
    }

    private async Task<PaymentStampOutcome> ResolveRejectedAsync(
        Payment payment,
        StampAttempt attempt,
        string message,
        DateTime resolvedAt,
        CancellationToken cancellationToken)
    {
        attempt.MarkRejected(message, resolvedAt);
        await attemptRepository.SaveAsync(attempt, cancellationToken);

        payment.ClearStampUncertain();
        await paymentRepository.SaveAsync(payment, cancellationToken);

        return new PaymentStampOutcome(PaymentStampOutcomeStatus.Rejected, null, message);
    }

    private async Task<PaymentStampOutcome> MarkUncertainAsync(
        StampAttempt attempt,
        string message,
        CancellationToken cancellationToken)
    {
        attempt.MarkUncertain(message);
        await attemptRepository.SaveAsync(attempt, cancellationToken);
        return new PaymentStampOutcome(PaymentStampOutcomeStatus.Uncertain, null, message);
    }

    private async Task LockAsync(Payment payment, CancellationToken cancellationToken)
    {
        payment.MarkStampUncertain();
        await paymentRepository.SaveAsync(payment, cancellationToken);
    }

    private static PaymentStampRequest BuildRequest(
        Payment payment,
        Cliente cliente,
        Emisor emisor,
        DateTime issuedAt) => new(
        emisor.Rfc,
        emisor.LegalName,
        emisor.RegimenFiscal,
        emisor.ExpeditionPostalCode,
        emisor.Serie,
        cliente.Rfc,
        cliente.LegalName,
        cliente.PostalCode,
        cliente.RegimenFiscal,
        payment.Moneda,
        payment.Total,
        payment.PaymentDate,
        payment.FormaPago,
        payment.OperationNumber,
        issuedAt,
        payment.Documents
            .Select(document => new PaymentStampRequestDocument(
                document.InvoiceUuid,
                string.IsNullOrWhiteSpace(document.InvoiceSeries) ? emisor.Serie : document.InvoiceSeries,
                document.InvoiceFolio,
                document.InvoiceCurrency,
                document.Partiality,
                document.PreviousBalance,
                document.PaidAmount,
                document.RemainingBalance,
                document.TaxObjectCode,
                document.TaxBase,
                document.TaxRate))
            .ToList());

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
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return onTransportFailure();
        }
    }

    private static PaymentStampRequest Deserialize(StampAttempt attempt) =>
        JsonSerializer.Deserialize<PaymentStampRequest>(attempt.RequestBody, JsonOptions)
        ?? throw new InvalidOperationException(
            $"El Intento de timbrado con llave {attempt.IdempotencyKey} no tiene un cuerpo de pago válido.");

    private static PaymentStampOutcome Blocked(string message) =>
        new(PaymentStampOutcomeStatus.Blocked, null, message);

    private static bool IsTransportFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException or TimeoutException;
}
