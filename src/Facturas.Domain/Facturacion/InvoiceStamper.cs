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

        return await ApplyAsync(draft, cliente, attempt, result, now, isVerification: false, cancellationToken);
    }

    /// <summary>
    /// Verifica un resultado incierto: reintenta con la llave original y, si el proveedor aún no
    /// confirma, busca la Factura por RFC del Receptor y rango de fechas. Nunca abre una llave nueva.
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
            return Blocked(StampMessages.NothingToVerify);
        }

        if (!draft.IsStampUncertain)
        {
            await LockAsync(draft, cancellationToken);
        }

        var result = await SendAsync(attempt, cancellationToken);
        if (result.Status != StampStatus.Uncertain)
        {
            return await ApplyAsync(draft, cliente, attempt, result, now, isVerification: true, cancellationToken);
        }

        // La llave pudo expirar: se busca la Factura ya timbrada por Receptor y fechas.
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
            : StampMessages.VerificationLookupFailed;
        return await MarkUncertainAsync(attempt, message, cancellationToken);
    }

    private async Task<Result<StampResult?>> FindAsync(
        StampAttempt attempt,
        StampRequest request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var criteria = new StampLookupCriteria(
            request.ReceptorRfc,
            request.Total,
            attempt.CreatedAt.AddHours(-1),
            now);

        try
        {
            return await stampProvider.FindStampedAsync(criteria, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return Result<StampResult?>.Failure([new("Timbrado", StampMessages.VerificationLookupFailed)]);
        }
    }

    private async Task<StampOutcome> ApplyAsync(
        DraftInvoice draft,
        Cliente cliente,
        StampAttempt attempt,
        StampResult result,
        DateTime now,
        bool isVerification,
        CancellationToken cancellationToken) =>
        result.Status switch
        {
            StampStatus.Stamped => await ResolveStampedAsync(
                draft,
                cliente,
                attempt,
                result,
                attempt.CreatedAt,
                StampMessages.Stamped,
                cancellationToken),
            StampStatus.Rejected => await ResolveRejectedAsync(
                draft,
                attempt,
                isVerification ? StampMessages.VerifiedRejected(result.Message) : StampMessages.RejectionDetail(result.Message),
                now,
                cancellationToken),
            _ => await MarkUncertainAsync(attempt, StampMessages.Uncertain, cancellationToken),
        };

    private async Task<StampResult> SendAsync(StampAttempt attempt, CancellationToken cancellationToken)
    {
        var request = Deserialize(attempt);

        try
        {
            return await stampProvider.StampAsync(request, attempt.IdempotencyKey, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return StampResult.Uncertain(StampMessages.Uncertain);
        }
    }

    private async Task<StampOutcome> ResolveStampedAsync(
        DraftInvoice draft,
        Cliente cliente,
        StampAttempt attempt,
        StampResult result,
        DateTime now,
        string message,
        CancellationToken cancellationToken)
    {
        draft.ClearStampUncertain();
        var issued = IssuedInvoice.Create(draft, cliente, result, now);
        if (!issued.IsSuccess)
        {
            draft.MarkStampUncertain();
            return new StampOutcome(
                StampOutcomeStatus.Uncertain,
                null,
                string.Join(" ", issued.Errors.Select(error => error.Message)));
        }

        attempt.MarkStamped(result.Uuid!, result.Folio!, result.ProviderInvoiceId, now);

        // Si la aplicación se reinició entre registrar la Factura y borrar el borrador, el
        // borrador sigue bloqueado y el reintento vuelve a caer aquí. Se reutiliza la Factura
        // ya registrada en vez de duplicarla.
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
        DateTime now,
        CancellationToken cancellationToken)
    {
        attempt.MarkRejected(message, now);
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

    private static StampRequest Deserialize(StampAttempt attempt) =>
        JsonSerializer.Deserialize<StampRequest>(attempt.RequestBody, JsonOptions)
        ?? throw new InvalidOperationException(
            $"El Intento de timbrado con llave {attempt.IdempotencyKey} no tiene un cuerpo de petición válido.");

    private static StampOutcome Blocked(string message) =>
        new(StampOutcomeStatus.Blocked, null, message);

    private static bool IsTransportFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException or TimeoutException;
}
