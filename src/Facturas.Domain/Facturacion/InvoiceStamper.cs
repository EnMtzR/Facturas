using System.Text.Json;
using Facturas.Domain.Clientes;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Orquesta el Timbrado de un Borrador de factura con una regla central: nunca se adivina ni se
/// emite dos veces. Antes de enviar se persiste el Intento de timbrado con su llave UUID v4 y el
/// cuerpo exacto de la petición; ante un resultado incierto se reintenta una vez con esa misma
/// llave y, si sigue sin confirmarse, el borrador queda bloqueado hasta que alguien verifique.
/// </summary>
public sealed class InvoiceStamper(
    IStampProvider stampProvider,
    IStampAttemptRepository attemptRepository,
    IIssuedInvoiceRepository issuedInvoiceRepository,
    IDraftInvoiceRepository draftRepository)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private enum StampOperation
    {
        Stamp,
        Verify,
    }

    /// <summary>
    /// Timbra un borrador listo. Si no se puede confirmar el resultado tras un reintento
    /// idempotente, deja el borrador bloqueado en estado incierto.
    /// </summary>
    public async Task<StampOutcome> StampAsync(
        DraftInvoice draft,
        Cliente cliente,
        StampRequest request,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        if (draft.IsStampUncertain)
        {
            return Blocked(StampMessages.Locked);
        }

        // Un intento sin resolver manda: se verifica, nunca se abre una llave nueva.
        if (await attemptRepository.GetUnresolvedAsync(draft.Id, cancellationToken) is not null)
        {
            await LockAsync(draft, cancellationToken);
            return Blocked(StampMessages.Locked);
        }

        var attempt = StampAttempt.Start(
            draft.Id,
            Guid.NewGuid(),
            JsonSerializer.Serialize(request, JsonOptions),
            now);

        // El intento se persiste antes de enviar. Si el proceso muere de aquí en adelante,
        // el borrador queda bloqueado y el intento se puede verificar al reiniciar.
        await attemptRepository.AddAsync(attempt, cancellationToken);
        await LockAsync(draft, cancellationToken);

        var result = await SendAsync(attempt, cancellationToken);
        if (result.Status == StampStatus.Uncertain)
        {
            // Un reintento, siempre con la misma llave y el mismo cuerpo. El proveedor
            // devuelve el resultado original si ya se timbró.
            result = await SendAsync(attempt, cancellationToken);
        }

        return await ApplyAsync(draft, cliente, attempt, result, now, StampOperation.Stamp, cancellationToken);
    }

    /// <summary>
    /// Verifica un resultado incierto: reintenta con la llave original y, si el proveedor aún no
    /// confirma, busca la Factura por Emisor, Receptor, Conceptos y fechas. Nunca abre una llave nueva.
    /// </summary>
    public async Task<StampOutcome> VerifyAsync(
        DraftInvoice draft,
        Cliente cliente,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        var attempt = await attemptRepository.GetUnresolvedAsync(draft.Id, cancellationToken);
        if (attempt is null)
        {
            return await RecoverResolvedStateAsync(draft, cliente, cancellationToken);
        }

        await SeedUsoCfdiFromAttemptAsync(draft, attempt, cliente, cancellationToken);

        if (!draft.IsStampUncertain)
        {
            await LockAsync(draft, cancellationToken);
        }

        var result = await SendAsync(attempt, cancellationToken);
        if (result.Status != StampStatus.Uncertain)
        {
            return await ApplyAsync(draft, cliente, attempt, result, now, StampOperation.Verify, cancellationToken);
        }

        // La llave pudo expirar: se busca la Factura ya timbrada.
        var request = Deserialize(attempt);
        var lookup = await FindAsync(attempt, request, now, cancellationToken);
        if (lookup.IsSuccess && lookup.Value is not null)
        {
            return await ResolveStampedAsync(
                draft,
                cliente,
                attempt,
                lookup.Value,
                attempt.CreatedAt,
                StampMessages.ResolvedFromLookup,
                cancellationToken);
        }

        var message = lookup.IsSuccess
            ? StampMessages.VerificationNotFound
            : lookup.Errors.FirstOrDefault()?.Message ?? StampMessages.VerificationLookupFailed;
        return await MarkUncertainAsync(attempt, message, cancellationToken);
    }

    /// <summary>
    /// Si el proceso se reinició entre dos escrituras, el borrador puede seguir bloqueado sin un
    /// intento sin resolver. Se reconstruye el desenlace a partir del último intento guardado:
    /// un rechazo lo desbloquea; un timbrado ya resuelto se registra. Sin bitácora, sigue bloqueado.
    /// </summary>
    private async Task<StampOutcome> RecoverResolvedStateAsync(
        DraftInvoice draft,
        Cliente cliente,
        CancellationToken cancellationToken)
    {
        var latest = await attemptRepository.GetLatestAsync(draft.Id, cancellationToken);
        if (latest is not null)
        {
            await SeedUsoCfdiFromAttemptAsync(draft, latest, cliente, cancellationToken);
        }

        switch (latest?.Status)
        {
            case StampAttemptStatus.Rejected:
                draft.ClearStampUncertain();
                await draftRepository.SaveAsync(draft, cancellationToken);
                return new StampOutcome(
                    StampOutcomeStatus.Rejected,
                    null,
                    StampMessages.PreviousRejectionRecovered);

            case StampAttemptStatus.Stamped
                when !string.IsNullOrWhiteSpace(latest.Uuid) && !string.IsNullOrWhiteSpace(latest.Folio):
                return await ResolveStampedAsync(
                    draft,
                    cliente,
                    latest,
                    StampResult.Stamped(latest.Uuid!, latest.Folio!, latest.ProviderInvoiceId),
                    latest.CreatedAt,
                    StampMessages.ResolvedFromLookup,
                    cancellationToken);

            default:
                return Blocked(StampMessages.NothingToVerify);
        }
    }

    /// <summary>
    /// Un borrador persistido antes de que el Uso de CFDI fuera propio de la factura no lo
    /// tiene. Al verificar, se recupera del cuerpo del Intento original (o, si el cuerpo tampoco
    /// lo trae, del Cliente actual) para que la Factura recuperada conserve el dato que se envió.
    /// </summary>
    private async Task SeedUsoCfdiFromAttemptAsync(
        DraftInvoice draft,
        StampAttempt attempt,
        Cliente cliente,
        CancellationToken cancellationToken)
    {
        if (draft.UsoCfdi is not null)
        {
            return;
        }

        var request = Deserialize(attempt);
        var use = string.IsNullOrWhiteSpace(request.CfdiUseCode)
            ? cliente.UsoCfdi
            : request.CfdiUseCode;
        if (draft.SeedUsoCfdi(use))
        {
            await draftRepository.SaveAsync(draft, cancellationToken);
        }
    }

    private Task<Result<StampResult?>> FindAsync(
        StampAttempt attempt,
        StampRequest request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var criteria = new StampLookupCriteria(
            request.EmisorRfc,
            request.ReceptorRfc,
            request.Total,
            request.Concepts,
            attempt.CreatedAt.AddHours(-1),
            now);

        return GuardAsync(
            () => stampProvider.FindStampedAsync(criteria, cancellationToken),
            () => Result<StampResult?>.Failure([new("Timbrado", StampMessages.VerificationLookupFailed)]),
            cancellationToken);
    }

    private async Task<StampOutcome> ApplyAsync(
        DraftInvoice draft,
        Cliente cliente,
        StampAttempt attempt,
        StampResult result,
        DateTime resolvedAt,
        StampOperation operation,
        CancellationToken cancellationToken) =>
        result.Status switch
        {
            StampStatus.Stamped => await ResolveStampedAsync(
                draft,
                cliente,
                attempt,
                result,
                attempt.CreatedAt,
                operation == StampOperation.Verify
                    ? StampMessages.ResolvedFromLookup
                    : StampMessages.Stamped,
                cancellationToken),
            StampStatus.Rejected => await ResolveRejectedAsync(
                draft,
                attempt,
                operation == StampOperation.Verify
                    ? StampMessages.VerifiedRejected(result.Message)
                    : StampMessages.RejectionDetail(result.Message),
                resolvedAt,
                cancellationToken),
            _ => await MarkUncertainAsync(attempt, StampMessages.Uncertain, cancellationToken),
        };

    private Task<StampResult> SendAsync(StampAttempt attempt, CancellationToken cancellationToken)
    {
        var request = Deserialize(attempt);

        return GuardAsync(
            () => stampProvider.StampAsync(request, attempt.IdempotencyKey, cancellationToken),
            () => StampResult.Uncertain(StampMessages.Uncertain),
            cancellationToken);
    }

    private async Task<StampOutcome> ResolveStampedAsync(
        DraftInvoice draft,
        Cliente cliente,
        StampAttempt attempt,
        StampResult result,
        DateTime stampedAt,
        string message,
        CancellationToken cancellationToken)
    {
        draft.ClearStampUncertain();
        var request = Deserialize(attempt);
        var issued = IssuedInvoice.Create(draft, cliente, result, stampedAt, request.EmisorSerie);
        if (!issued.IsSuccess)
        {
            draft.MarkStampUncertain();
            return new StampOutcome(
                StampOutcomeStatus.Uncertain,
                null,
                string.Join(" ", issued.Errors.Select(error => error.Message)));
        }

        attempt.MarkStamped(result.Uuid!, result.Folio!, result.ProviderInvoiceId, stampedAt);
        await attemptRepository.SaveAsync(attempt, cancellationToken);

        // Si la aplicación se reinició entre registrar la Factura y borrar el borrador, el
        // reintento vuelve a caer aquí. Se reutiliza la Factura ya registrada, no se duplica.
        var invoice = await issuedInvoiceRepository.GetByUuidAsync(issued.Value!.Uuid, cancellationToken);
        if (invoice is null)
        {
            await issuedInvoiceRepository.AddAsync(issued.Value, cancellationToken);
            invoice = issued.Value;
        }

        await draftRepository.DeleteAsync(draft.Id, cancellationToken);

        return new StampOutcome(StampOutcomeStatus.Stamped, invoice, message);
    }

    private async Task<StampOutcome> ResolveRejectedAsync(
        DraftInvoice draft,
        StampAttempt attempt,
        string message,
        DateTime resolvedAt,
        CancellationToken cancellationToken)
    {
        attempt.MarkRejected(message, resolvedAt);
        await attemptRepository.SaveAsync(attempt, cancellationToken);

        draft.ClearStampUncertain();
        await draftRepository.SaveAsync(draft, cancellationToken);

        return new StampOutcome(StampOutcomeStatus.Rejected, null, message);
    }

    private async Task<StampOutcome> MarkUncertainAsync(
        StampAttempt attempt,
        string message,
        CancellationToken cancellationToken)
    {
        attempt.MarkUncertain(message);
        await attemptRepository.SaveAsync(attempt, cancellationToken);
        return new StampOutcome(StampOutcomeStatus.Uncertain, null, message);
    }

    private async Task LockAsync(DraftInvoice draft, CancellationToken cancellationToken)
    {
        draft.MarkStampUncertain();
        await draftRepository.SaveAsync(draft, cancellationToken);
    }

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

    private static StampRequest Deserialize(StampAttempt attempt) =>
        JsonSerializer.Deserialize<StampRequest>(attempt.RequestBody, JsonOptions)
        ?? throw new InvalidOperationException(
            $"El Intento de timbrado con llave {attempt.IdempotencyKey} no tiene un cuerpo de petición válido.");

    private static StampOutcome Blocked(string message) =>
        new(StampOutcomeStatus.Blocked, null, message);

    private static bool IsTransportFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException or TimeoutException;
}
