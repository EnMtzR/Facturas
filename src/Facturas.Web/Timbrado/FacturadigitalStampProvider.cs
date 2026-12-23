using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Facturas.Domain;
using Facturas.Domain.Common;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Adaptador del Proveedor de timbrado Factura Digital sobre su API REST v5 con un
/// <see cref="HttpClient"/> propio. No hay SDK .NET. Los valores del CFDI viajan como texto,
/// las tasas con seis decimales y la API no recalcula importes ni totales.
/// </summary>
public sealed class FacturadigitalStampProvider : IStampProvider
{
    private readonly FacturadigitalOptions _options;
    private readonly HttpClient? _http;

    public FacturadigitalStampProvider(FacturadigitalOptions options, HttpMessageHandler? handler = null)
    {
        _options = options;
        if (options.ApiUrl is string apiUrl)
        {
            _http = handler is null ? new HttpClient() : new HttpClient(handler);
            _http.Timeout = options.Timeout;
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (!string.IsNullOrWhiteSpace(options.ApiKey))
            {
                _http.DefaultRequestHeaders.Add("X-Api-Key", options.ApiKey);
            }
        }
    }

    public FacturadigitalStampProvider(FacturadigitalOptions options, HttpClient httpClient)
    {
        _options = options;
        _http = httpClient;
        if (_http.DefaultRequestHeaders.Accept.Count == 0)
        {
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        if (!string.IsNullOrWhiteSpace(options.ApiKey) &&
            !_http.DefaultRequestHeaders.Contains("X-Api-Key"))
        {
            _http.DefaultRequestHeaders.Add("X-Api-Key", options.ApiKey);
        }
    }

    public string CurrentProviderName => StampProviderNames.Facturadigital;

    public StampProviderCapabilities Capabilities =>
        new(CanSendEmail: true, CanQueryStatus: true, SupportsIdempotentRetry: false);

    public async Task<StampResult> StampAsync(
        StampRequest request,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return StampResult.Rejected(configurationError);
        }

        if (string.IsNullOrWhiteSpace(request.EmisorSerie))
        {
            return StampResult.Rejected(
                "Configura la Serie del Emisor antes de timbrar con Factura Digital: es obligatoria para " +
                "usar el folio automático y tener un rango de folios configurado.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var json = BuildInvoiceJson(request);
            var response = await PostFormAsync("invoice/create", json, headers: null, cancellationToken);
            return await InterpretCreateAsync(response, request.Folio, request.EmisorSerie, "factura", cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return StampResult.Uncertain(
                "No se recibió respuesta del Proveedor de timbrado: la factura pudo haberse timbrado. " +
                "No vuelvas a timbrar hasta verificar el resultado.");
        }
    }

    public async Task<Result<StampResult?>> FindStampedAsync(
        StampLookupCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return Failure<StampResult?>(configurationError);
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var documents = await ListDocumentsAsync("I", criteria, cancellationToken);
            if (!documents.IsSuccess)
            {
                return Result<StampResult?>.Failure(documents.Errors);
            }

            var matches = documents.Value!
                .Where(document => MatchesInvoice(document, criteria))
                .GroupBy(document => document.Uuid, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList();

            if (matches.Count > 1)
            {
                return Failure<StampResult?>(
                    "Se encontraron varias facturas con los mismos datos y no se puede saber cuál corresponde. " +
                    "No emitas otra factura: contacta a soporte de tu Proveedor de timbrado.");
            }

            var match = matches.SingleOrDefault();
            return Result<StampResult?>.Success(match is null
                ? null
                : StampResult.Stamped(match.Uuid, match.Folio, match.Uuid, match.Series));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return Failure<StampResult?>(
                "No se pudo buscar la factura: no hubo respuesta del Proveedor de timbrado.");
        }
    }

    public async Task<StampResult> StampPaymentAsync(
        PaymentStampRequest request,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return StampResult.Rejected(configurationError);
        }

        if (string.IsNullOrWhiteSpace(request.EmisorSerie))
        {
            return StampResult.Rejected(
                "Configura la Serie del Emisor antes de emitir el complemento con Factura Digital: es obligatoria " +
                "para usar el folio automático y tener un rango de folios del tipo P configurado.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var json = BuildPaymentJson(request);
            var response = await PostFormAsync("invoice/create", json, headers: null, cancellationToken);
            return await InterpretCreateAsync(
                response,
                request.Folio,
                request.EmisorSerie,
                "complemento de pago",
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return StampResult.Uncertain(
                "No se recibió respuesta del Proveedor de timbrado: el complemento de pago pudo haberse timbrado. " +
                "No vuelvas a timbrar hasta verificar el resultado.");
        }
    }

    public async Task<Result<StampResult?>> FindStampedPaymentAsync(
        PaymentLookupCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return Failure<StampResult?>(configurationError);
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var filters = BaseFilters("P", criteria.EmisorRfc, criteria.ReceptorRfc, criteria.From, criteria.To, criteria.Series, criteria.Folio);
            var response = await SendAsync(
                HttpMethod.Get,
                "invoice/listwithfilters",
                headers: new() { ["Filters"] = filters.ToJsonString(), ["Documentorigin"] = "issued" },
                content: null,
                cancellationToken);
            if (!response.IsSuccessCode)
            {
                return Failure<StampResult?>(DescribeFailure(
                    response,
                    "No se pudo buscar el complemento de pago en el Proveedor de timbrado."));
            }

            var matches = ReadDocuments(response.Root)
                .Where(document => MatchesPaymentDocument(document, criteria))
                .GroupBy(document => document.Uuid, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList();

            if (matches.Count > 1)
            {
                return Failure<StampResult?>(
                    "Se encontraron varios complementos de pago con los mismos datos y no se puede saber cuál corresponde. " +
                    "No emitas otro complemento: contacta a soporte de tu Proveedor de timbrado.");
            }

            var match = matches.SingleOrDefault();
            return Result<StampResult?>.Success(match is null
                ? null
                : StampResult.Stamped(match.Uuid, match.Folio, match.Uuid, match.Series));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return Failure<StampResult?>(
                "No se pudo buscar el complemento de pago: no hubo respuesta del Proveedor de timbrado.");
        }
    }

    public Task<Result<StampFile>> DownloadXmlAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Failure<StampFile>(
            "Factura Digital no permite descargar el XML por UUID después del timbrado y este archivo no se " +
            "guardó localmente al timbrar."));

    public Task<Result<StampFile>> DownloadPdfAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Failure<StampFile>(
            "Factura Digital no permite descargar el PDF por UUID después del timbrado y este archivo no se " +
            "guardó localmente al timbrar."));

    public async Task<Result> SendEmailAsync(
        string providerInvoiceId,
        string email,
        CancellationToken cancellationToken = default) =>
        await SendEmailCoreAsync(providerInvoiceId, email, cancellationToken);

    public async Task<Result> SendEmailAsync(
        StampDocumentReference reference,
        string email,
        CancellationToken cancellationToken = default) =>
        await SendEmailCoreAsync(
            string.IsNullOrWhiteSpace(reference.Uuid) ? reference.ProviderInvoiceId : reference.Uuid,
            email,
            cancellationToken);

    private async Task<Result> SendEmailCoreAsync(
        string uuid,
        string email,
        CancellationToken cancellationToken)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return Failure(configurationError);
        }

        if (string.IsNullOrWhiteSpace(uuid))
        {
            return Failure("El documento no tiene UUID en Factura Digital; no se puede enviar el correo.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var response = await SendAsync(
                HttpMethod.Post,
                "invoice/send",
                headers: new() { ["UUID"] = uuid, ["RECIPIENT"] = email },
                content: null,
                cancellationToken);

            var code = response.Code;
            if ((int)response.HttpStatus == 200 && code == 200)
            {
                return Result.Success();
            }

            return Failure(code switch
            {
                625 => "Factura Digital no encontró el UUID en la cuenta; no se puede enviar el correo.",
                601 => "Factura Digital no tiene saldo disponible en la cuenta; no se puede enviar el correo.",
                501 => "Factura Digital rechazó la API key o pertenece a otro ambiente. Revisa la configuración de esta máquina.",
                4290 => "Factura Digital detuvo el envío por uso justo; no se reintentó.",
                _ => response.Message is string message
                    ? $"Factura Digital rechazó el envío del correo. Detalle del proveedor: {message}"
                    : "Factura Digital rechazó el envío del correo.",
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return Failure("No hubo respuesta del Proveedor de timbrado al enviar el correo.");
        }
    }

    public Task<CancellationProviderResult> CancelAsync(
        string providerInvoiceId,
        string reasonCode,
        string? replacementUuid,
        CancellationToken cancellationToken = default) =>
        CancelCoreAsync(
            new StampDocumentReference(CurrentProviderName, providerInvoiceId, providerInvoiceId, "", "", 0m),
            reasonCode,
            replacementUuid,
            cancellationToken);

    public Task<CancellationProviderResult> CancelAsync(
        StampDocumentReference reference,
        string reasonCode,
        string? replacementUuid,
        CancellationToken cancellationToken = default) =>
        CancelCoreAsync(reference, reasonCode, replacementUuid, cancellationToken);

    private async Task<CancellationProviderResult> CancelCoreAsync(
        StampDocumentReference reference,
        string reasonCode,
        string? replacementUuid,
        CancellationToken cancellationToken)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return CancellationProviderResult.Failed(configurationError);
        }

        var uuid = string.IsNullOrWhiteSpace(reference.Uuid)
            ? reference.ProviderInvoiceId
            : reference.Uuid;
        if (string.IsNullOrWhiteSpace(uuid))
        {
            return CancellationProviderResult.Failed(CancellationMessages.MissingProviderInvoiceId);
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var headers = new Dictionary<string, string>
            {
                ["UUID"] = uuid,
                ["MOTIVO"] = reasonCode,
            };
            if (string.Equals(reasonCode, "01", StringComparison.Ordinal) &&
                !string.IsNullOrWhiteSpace(replacementUuid))
            {
                headers["FOLIOSUSTITUCION"] = replacementUuid;
            }

            var response = await SendAsync(
                HttpMethod.Post,
                "invoice/cancel",
                headers,
                content: null,
                cancellationToken);

            var code = response.Code;
            var acknowledgement = response.String("acuse");
            var detail = CancellationDetail(response);

            if (code == 200)
            {
                return CancellationProviderResult.Requested(
                    acknowledgement,
                    "El SAT recibió la solicitud de cancelación.");
            }

            if (code == 202)
            {
                return CancellationProviderResult.Requested(
                    acknowledgement,
                    "El folio fiscal ya estaba cancelado ante el SAT; consulta su estado para confirmarlo.");
            }

            if (code == 501)
            {
                return CancellationProviderResult.Failed(
                    "Factura Digital rechazó la API key o pertenece a otro ambiente. Revisa la configuración de esta máquina.");
            }

            if (code == 601)
            {
                return CancellationProviderResult.Failed(
                    "Factura Digital no tiene saldo disponible en la cuenta; no se puede cancelar.");
            }

            if (code == 602)
            {
                return CancellationProviderResult.Failed(
                    "Factura Digital no tiene un CSD activo en la cuenta; no se puede cancelar.");
            }

            if (code == 625)
            {
                return CancellationProviderResult.Failed(
                    "Factura Digital no encontró el UUID en la cuenta; no se puede cancelar.");
            }

            if (code == 706)
            {
                return CancellationProviderResult.Failed(
                    "Factura Digital no pudo abrir la llave privada del CSD. Vuelve a cargar el CSD en el panel.");
            }

            if (code == 4290)
            {
                return CancellationProviderResult.Failed(
                    "Factura Digital detuvo la solicitud por uso justo; no se reintentó.");
            }

            if (code is >= 600 and < 700)
            {
                return CancellationProviderResult.Failed(
                    "Factura Digital no pudo procesar la cancelación. " +
                    (string.IsNullOrWhiteSpace(detail) ? string.Empty : $"Detalle del proveedor: {detail}"));
            }

            if ((int)response.HttpStatus is >= 200 and < 300 && code is not null)
            {
                return CancellationProviderResult.Rejected(
                    "El SAT rechazó la cancelación." +
                    (string.IsNullOrWhiteSpace(detail) ? string.Empty : $" Detalle del SAT: {detail}"),
                    acknowledgement);
            }

            return CancellationProviderResult.Failed(
                (int)response.HttpStatus >= 500
                    ? CancellationMessages.CancellationTransportFailure
                    : "No se pudo cancelar la factura." +
                      (string.IsNullOrWhiteSpace(detail) ? string.Empty : $" Detalle del proveedor: {detail}"));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return CancellationProviderResult.Failed(CancellationMessages.CancellationTransportFailure);
        }
    }

    public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Failure<InvoiceStatusSnapshot>(
            "Factura Digital requiere UUID, RFC del emisor, RFC del receptor y total para consultar el estado."));

    public async Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
        StampDocumentReference reference,
        CancellationToken cancellationToken = default)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return Failure<InvoiceStatusSnapshot>(configurationError);
        }

        var uuid = string.IsNullOrWhiteSpace(reference.Uuid) ? reference.ProviderInvoiceId : reference.Uuid;
        if (string.IsNullOrWhiteSpace(uuid) ||
            string.IsNullOrWhiteSpace(reference.EmisorRfc) ||
            string.IsNullOrWhiteSpace(reference.ReceptorRfc))
        {
            return Failure<InvoiceStatusSnapshot>(
                "Factura Digital requiere UUID, RFC del emisor, RFC del receptor y total para consultar el estado.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var query = new StringBuilder("validator/cfdi?")
                .Append("uuid=").Append(Uri.EscapeDataString(uuid))
                .Append("&rfcemisor=").Append(Uri.EscapeDataString(reference.EmisorRfc))
                .Append("&rfcreceptor=").Append(Uri.EscapeDataString(reference.ReceptorRfc))
                .Append("&total=").Append(Uri.EscapeDataString(
                    reference.Total.ToString("0.00", CultureInfo.InvariantCulture)));

            var response = await SendAsync(
                HttpMethod.Get,
                query.ToString(),
                headers: null,
                content: null,
                cancellationToken);

            if (!response.IsSuccessCode)
            {
                return Failure<InvoiceStatusSnapshot>(DescribeFailure(
                    response,
                    "No se pudo consultar el estado de la factura."));
            }

            if (!response.TryObject("sat_response", out var sat))
            {
                return Failure<InvoiceStatusSnapshot>(
                    "Factura Digital no devolvió el estado de la factura.");
            }

            var satStatus = GetString(sat, "estado");
            var cancellationStatus = GetString(sat, "estatuscancelacion");
            var cancelableStatus = GetString(sat, "escancelable");
            var status = ToSatStatus(satStatus);
            var message = status == SatInvoiceStatus.NotFound
                ? "El SAT no encontró la Factura con los datos de la consulta. " +
                  "Una Factura recién timbrada puede tardar en aparecer."
                : null;

            return Result<InvoiceStatusSnapshot>.Success(new InvoiceStatusSnapshot(
                status,
                ToSatCancellationStatus(cancellationStatus),
                cancellationStatus,
                cancelableStatus,
                message));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return Failure<InvoiceStatusSnapshot>(CancellationMessages.StatusTransportFailure);
        }
    }

    private async Task<StampResult> InterpretCreateAsync(
        ProviderResponse response,
        string? explicitFolio,
        string requestSeries,
        string documentNoun,
        CancellationToken cancellationToken)
    {
        var root = response.Root;
        var code = response.Code;

        if ((int)response.HttpStatus == 200 && code == 200)
        {
            response.TryObject("cfdi", out var cfdi);
            var uuid = cfdi.ValueKind == JsonValueKind.Object
                ? GetString(cfdi, "UUID") ?? GetString(cfdi, "uuid")
                : null;
            var folio = (cfdi.ValueKind == JsonValueKind.Object
                            ? GetString(cfdi, "Folio") ?? GetString(cfdi, "folio")
                            : null)
                        ?? response.String("Folio")
                        ?? explicitFolio
                        ?? uuid;
            var responseSeries = (cfdi.ValueKind == JsonValueKind.Object
                                     ? GetString(cfdi, "Serie") ?? GetString(cfdi, "serie")
                                     : null)
                                 ?? response.String("Serie")
                                 ?? requestSeries;

            if (string.IsNullOrWhiteSpace(uuid))
            {
                return StampResult.Uncertain(
                    $"Factura Digital respondió que el {documentNoun} se timbró, pero no devolvió UUID y folio. " +
                    "No vuelvas a timbrar hasta verificar el resultado con el Proveedor de timbrado.");
            }

            var xmlFile = DecodeXml(cfdi, uuid);
            var pdfUrl = cfdi.ValueKind == JsonValueKind.Object
                ? GetString(cfdi, "PDF") ?? GetString(cfdi, "pdf")
                : null;
            var pdfFile = await TryDownloadPdfAsync(pdfUrl, uuid, cancellationToken);

            return StampResult.Stamped(
                uuid,
                string.IsNullOrWhiteSpace(folio) ? uuid : folio,
                uuid,
                responseSeries,
                xmlFile,
                pdfFile);
        }

        var errorType = response.String("errorType");
        var message = response.Message ?? string.Empty;

        if (IsTimbrePrevious(errorType, message))
        {
            response.TryObject("context", out var context);
            var uuid = (context.ValueKind == JsonValueKind.Object
                           ? GetString(context, "uuid") ?? GetString(context, "UUID")
                           : null)
                       ?? response.String("UUID")
                       ?? response.String("uuid");
            var responseSeries = response.String("Serie") ?? response.String("serie") ?? requestSeries;
            var folio = response.String("Folio")
                        ?? response.String("folio")
                        ?? explicitFolio
                        ?? uuid;
            if (string.IsNullOrWhiteSpace(uuid))
            {
                return StampResult.Uncertain(
                    "Factura Digital indicó que el CFDI ya estaba timbrado (timbre_previo), pero no devolvió el UUID. " +
                    "No vuelvas a timbrar hasta verificar el resultado.",
                    series: responseSeries,
                    folio: folio);
            }

            return StampResult.Stamped(uuid, folio!, uuid, responseSeries);
        }

        if (code == 5034)
        {
            response.TryObject("context", out var context);
            var uuid = context.ValueKind == JsonValueKind.Object
                ? GetString(context, "uuid") ?? GetString(context, "UUID")
                : null;
            var responseSeries = response.String("Serie")
                                 ?? response.String("serie")
                                 ?? (context.ValueKind == JsonValueKind.Object ? GetString(context, "Serie") ?? GetString(context, "serie") : null);
            var folio = response.String("Folio")
                        ?? response.String("folio")
                        ?? (context.ValueKind == JsonValueKind.Object ? GetString(context, "Folio") ?? GetString(context, "folio") : null);
            var uncertainMessage = string.IsNullOrWhiteSpace(message)
                ? "El Proveedor de timbrado no confirmó el resultado: el CFDI pudo haberse timbrado. " +
                  "No vuelvas a timbrar hasta verificar el resultado."
                : message;
            return StampResult.Uncertain(uncertainMessage, uuid, responseSeries, folio, uuid);
        }

        if (code == 5037)
        {
            return StampResult.Rejected(
                "Factura Digital no pudo conectarse con el proveedor de timbrado y no se envió nada al SAT. " +
                "Puedes intentar de nuevo en unos minutos.");
        }

        if (code == 5040)
        {
            return StampResult.Rejected(
                "Factura Digital no pudo timbrar por un problema del servidor antes de timbrar; no se envió nada " +
                "al SAT. Avisa a soporte.");
        }

        if (code == 4290)
        {
            return StampResult.Rejected(
                "Factura Digital detuvo la petición por uso justo; no se reintentó. Corrige la petición o revisa la " +
                "cuenta antes de volver a intentar.");
        }

        if ((int)response.HttpStatus >= 500 && code is null)
        {
            return StampResult.Uncertain(
                $"El Proveedor de timbrado no confirmó el resultado: el {documentNoun} pudo haberse timbrado. " +
                "No vuelvas a timbrar hasta verificar el resultado.");
        }

        return StampResult.Rejected(DescribeRejection(response, documentNoun));
    }

    /// <summary>
    /// Solicitud de Factura Digital: formulario urlencoded con el JSON en el campo <c>json</c>.
    /// No envía Emisor.Rfc ni Emisor.Nombre y usa Folio AUTO y la Fecha fija del Intento.
    /// </summary>
    private string BuildInvoiceJson(StampRequest request)
    {
        var concepts = request.Concepts.Select(concept =>
        {
            var amount = Money.Round(concept.Quantity * concept.UnitValue);
            var tax = Money.Round(amount * concept.TaxRate);
            return new ComputedConcept(concept, amount, tax);
        }).ToList();

        var subtotal = concepts.Sum(concept => concept.Amount);
        var taxes = concepts.Sum(concept => concept.Tax);
        var total = subtotal + taxes;

        var root = new JsonObject
        {
            ["Version"] = "4.0",
            ["Serie"] = request.EmisorSerie,
            ["Folio"] = string.IsNullOrWhiteSpace(request.Folio) ? "AUTO" : request.Folio,
            ["Fecha"] = request.IssuedAt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            ["FormaPago"] = request.PaymentFormCode,
            ["MetodoPago"] = request.PaymentMethodCode,
            ["Moneda"] = request.CurrencyCode,
            ["TipoDeComprobante"] = "I",
            ["Exportacion"] = "01",
            ["LugarExpedicion"] = request.EmisorExpeditionPostalCode,
            ["SubTotal"] = FormatAmount(subtotal),
            ["Total"] = FormatAmount(total),
            ["Emisor"] = new JsonObject
            {
                ["RegimenFiscal"] = request.EmisorRegimenFiscal,
            },
            ["Receptor"] = new JsonObject
            {
                ["Rfc"] = request.ReceptorRfc,
                ["Nombre"] = request.ReceptorLegalName,
                ["DomicilioFiscalReceptor"] = request.ReceptorPostalCode,
                ["RegimenFiscalReceptor"] = request.ReceptorRegimenFiscal,
                ["UsoCFDI"] = request.UsoCfdi,
            },
            ["Conceptos"] = new JsonArray(concepts.Select(concept => (JsonNode)ToConceptNode(concept)).ToArray()),
        };

        if (!string.Equals(request.CurrencyCode, MonedaCatalog.Mxn, StringComparison.OrdinalIgnoreCase))
        {
            root["TipoCambio"] = FormatRate(request.ExchangeRate);
        }

        var taxGroups = concepts
            .Where(concept => concept.Concept.TaxRate > 0m)
            .GroupBy(concept => concept.Concept.TaxRate)
            .OrderBy(group => group.Key)
            .Select(group => new ComputedTaxGroup(
                group.Key,
                group.Sum(concept => concept.Amount),
                group.Sum(concept => concept.Tax)))
            .ToList();

        if (taxGroups.Count > 0)
        {
            var transfers = new JsonArray();
            foreach (var group in taxGroups)
            {
                transfers.Add(new JsonObject
                {
                    ["Base"] = FormatAmount(group.Base),
                    ["Impuesto"] = "002",
                    ["TipoFactor"] = "Tasa",
                    ["TasaOCuota"] = FormatRate(group.Rate),
                    ["Importe"] = FormatAmount(group.Tax),
                });
            }

            root["Impuestos"] = new JsonObject
            {
                ["TotalImpuestosTrasladados"] = FormatAmount(taxes),
                ["Traslados"] = transfers,
            };
        }

        return root.ToJsonString();
    }

    private static JsonObject ToConceptNode(ComputedConcept concept)
    {
        var item = concept.Concept;
        var node = new JsonObject
        {
            ["ClaveProdServ"] = item.ProductSatKey,
            ["Cantidad"] = FormatQuantity(item.Quantity),
            ["ClaveUnidad"] = item.UnitKey,
            ["Descripcion"] = item.Description,
            ["ValorUnitario"] = FormatAmount(item.UnitValue),
            ["Importe"] = FormatAmount(concept.Amount),
            ["ObjetoImp"] = item.TaxRate > 0m ? "02" : "01",
        };
        if (!string.IsNullOrWhiteSpace(item.Unit))
        {
            node["Unidad"] = item.Unit;
        }

        if (item.TaxRate > 0m)
        {
            node["Impuestos"] = new JsonObject
            {
                ["Traslados"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["Base"] = FormatAmount(concept.Amount),
                        ["Impuesto"] = "002",
                        ["TipoFactor"] = "Tasa",
                        ["TasaOCuota"] = FormatRate(item.TaxRate),
                        ["Importe"] = FormatAmount(concept.Tax),
                    },
                },
            };
        }

        return node;
    }

    /// <summary>
    /// Solicitud del Complemento de pago: mismo endpoint y mismo formulario que la Factura,
    /// con CFDI tipo P, moneda XXX, totales en cero, concepto genérico explícito y Pagos20.
    /// </summary>
    private string BuildPaymentJson(PaymentStampRequest request)
    {
        var documents = request.Documents.Select(document =>
        {
            var tax = Money.Round(document.TaxBase * document.TaxRate);
            return new ComputedPaymentDocument(document, tax);
        }).ToList();

        var taxGroups = documents
            .Where(document => document.Document.TaxRate > 0m)
            .GroupBy(document => document.Document.TaxRate)
            .OrderBy(group => group.Key)
            .Select(group => new ComputedPaymentTaxGroup(
                group.Key,
                group.Sum(document => document.Document.TaxBase),
                group.Sum(document => document.Tax)))
            .ToList();

        var totals = new JsonObject();
        foreach (var group in taxGroups)
        {
            var suffix = RateSuffix(group.Rate);
            totals[$"TotalTrasladosBaseIVA{suffix}"] = FormatAmount(group.Base);
            totals[$"TotalTrasladosImpuestoIVA{suffix}"] = FormatAmount(group.Tax);
        }

        totals["MontoTotalPagos"] = FormatAmount(request.Total);

        var related = new JsonArray();
        foreach (var document in documents)
        {
            var item = document.Document;
            var node = new JsonObject
            {
                ["IdDocumento"] = item.InvoiceUuid,
                ["Serie"] = item.InvoiceSeries,
                ["Folio"] = item.InvoiceFolio,
                ["MonedaDR"] = item.CurrencyCode,
                ["EquivalenciaDR"] = "1",
                ["NumParcialidad"] = item.Partiality.ToString(CultureInfo.InvariantCulture),
                ["ImpSaldoAnt"] = FormatAmount(item.PreviousBalance),
                ["ImpPagado"] = FormatAmount(item.PaidAmount),
                ["ImpSaldoInsoluto"] = FormatAmount(item.RemainingBalance),
                ["ObjetoImpDR"] = string.IsNullOrWhiteSpace(item.TaxObjectCode)
                    ? (item.TaxRate > 0m ? "02" : "01")
                    : item.TaxObjectCode,
            };
            if (item.TaxRate > 0m)
            {
                node["ImpuestosDR"] = new JsonObject
                {
                    ["TrasladosDR"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["BaseDR"] = FormatAmount(item.TaxBase),
                            ["ImpuestoDR"] = "002",
                            ["TipoFactorDR"] = "Tasa",
                            ["TasaOCuotaDR"] = FormatRate(item.TaxRate),
                            ["ImporteDR"] = FormatAmount(document.Tax),
                        },
                    },
                };
            }

            related.Add(node);
        }

        var payment = new JsonObject
        {
            ["FechaPago"] = request.PaymentDate.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            ["FormaDePagoP"] = request.FormaPago,
            ["MonedaP"] = request.CurrencyCode,
            ["TipoCambioP"] = "1",
            ["Monto"] = FormatAmount(request.Total),
            ["DoctoRelacionado"] = related,
        };
        if (!string.IsNullOrWhiteSpace(request.OperationNumber))
        {
            payment["NumOperacion"] = request.OperationNumber;
        }

        if (taxGroups.Count > 0)
        {
            var transfers = new JsonArray();
            foreach (var group in taxGroups)
            {
                transfers.Add(new JsonObject
                {
                    ["BaseP"] = FormatAmount(group.Base),
                    ["ImpuestoP"] = "002",
                    ["TipoFactorP"] = "Tasa",
                    ["TasaOCuotaP"] = FormatRate(group.Rate),
                    ["ImporteP"] = FormatAmount(group.Tax),
                });
            }

            payment["ImpuestosP"] = new JsonObject { ["TrasladosP"] = transfers };
        }

        return new JsonObject
        {
            ["Version"] = "4.0",
            ["Serie"] = request.EmisorSerie,
            ["Folio"] = string.IsNullOrWhiteSpace(request.Folio) ? "AUTO" : request.Folio,
            ["Fecha"] = request.IssuedAt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            ["TipoDeComprobante"] = "P",
            ["Exportacion"] = "01",
            ["LugarExpedicion"] = request.EmisorExpeditionPostalCode,
            ["SubTotal"] = "0",
            ["Moneda"] = "XXX",
            ["Total"] = "0",
            ["Emisor"] = new JsonObject
            {
                ["RegimenFiscal"] = request.EmisorRegimenFiscal,
            },
            ["Receptor"] = new JsonObject
            {
                ["Rfc"] = request.ReceptorRfc,
                ["Nombre"] = request.ReceptorLegalName,
                ["DomicilioFiscalReceptor"] = request.ReceptorPostalCode,
                ["RegimenFiscalReceptor"] = request.ReceptorRegimenFiscal,
                ["UsoCFDI"] = "CP01",
            },
            ["Conceptos"] = new JsonArray
            {
                new JsonObject
                {
                    ["ClaveProdServ"] = "84111506",
                    ["Cantidad"] = "1",
                    ["ClaveUnidad"] = "ACT",
                    ["Descripcion"] = "Pago",
                    ["ValorUnitario"] = "0",
                    ["Importe"] = "0",
                    ["ObjetoImp"] = "01",
                },
            },
            ["Complemento"] = new JsonObject
            {
                ["Pagos20"] = new JsonObject
                {
                    ["Totales"] = totals,
                    ["Pago"] = new JsonArray { payment },
                },
            },
        }.ToJsonString();
    }

    private async Task<ProviderResponse> PostFormAsync(
        string path,
        string json,
        Dictionary<string, string>? headers,
        CancellationToken cancellationToken)
    {
        var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["json"] = json });
        return await SendAsync(HttpMethod.Post, path, headers, content, cancellationToken);
    }

    private async Task<ProviderResponse> SendAsync(
        HttpMethod method,
        string path,
        Dictionary<string, string>? headers,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        if (_http is null)
        {
            throw new InvalidOperationException(
                _options.ConfigurationError ?? "Factura Digital no está configurado.");
        }

        var url = path.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? path
            : $"{_options.ApiUrl!.TrimEnd('/')}/{path.TrimStart('/')}";
        using var request = new HttpRequestMessage(method, url) { Content = content };
        if (headers is not null)
        {
            foreach (var (name, value) in headers)
            {
                request.Headers.TryAddWithoutValidation(name, value);
            }
        }

        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        JsonElement root = default;
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                root = document.RootElement.Clone();
            }
            catch (JsonException)
            {
                // Una respuesta que no es JSON se interpreta por su estado HTTP.
            }
        }

        return new ProviderResponse(response.StatusCode, root);
    }

    private async Task<Result<IReadOnlyList<FoundDocument>>> ListDocumentsAsync(
        string documentType,
        StampLookupCriteria criteria,
        CancellationToken cancellationToken)
    {
        var filters = BaseFilters(
            documentType,
            criteria.EmisorRfc,
            criteria.ReceptorRfc,
            criteria.From,
            criteria.To,
            criteria.Series,
            criteria.Folio);
        if (!string.IsNullOrWhiteSpace(criteria.Uuid))
        {
            filters["uuid"] = criteria.Uuid;
        }

        var response = await SendAsync(
            HttpMethod.Get,
            "invoice/listwithfilters",
            headers: new() { ["Filters"] = filters.ToJsonString(), ["Documentorigin"] = "issued" },
            content: null,
            cancellationToken);
        if (!response.IsSuccessCode)
        {
            return Result<IReadOnlyList<FoundDocument>>.Failure(
                [new("Timbrado", DescribeFailure(
                    response,
                    "No se pudo buscar la factura en el Proveedor de timbrado."))]);
        }

        return Result<IReadOnlyList<FoundDocument>>.Success(ReadDocuments(response.Root));
    }

    private static JsonObject BaseFilters(
        string documentType,
        string emisorRfc,
        string receptorRfc,
        DateTime from,
        DateTime to,
        string? series,
        string? folio)
    {
        var filters = new JsonObject
        {
            ["emisor_rfc"] = emisorRfc,
            ["receptor_rfc"] = receptorRfc,
            ["tipodecomprobante"] = documentType,
            ["fecha >="] = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["fecha <="] = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };
        if (!string.IsNullOrWhiteSpace(series))
        {
            filters["serie"] = series;
        }

        if (!string.IsNullOrWhiteSpace(folio))
        {
            filters["folio"] = folio;
        }

        return filters;
    }

    private static IReadOnlyList<FoundDocument> ReadDocuments(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("documents", out var documents) ||
            documents.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<FoundDocument>();
        foreach (var item in documents.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var uuid = GetString(item, "uuid");
            var folio = GetString(item, "folio");
            if (string.IsNullOrWhiteSpace(uuid) || string.IsNullOrWhiteSpace(folio))
            {
                continue;
            }

            result.Add(new FoundDocument(
                uuid.Trim(),
                folio.Trim(),
                GetString(item, "serie")?.Trim() ?? string.Empty,
                GetString(item, "tipodecomprobante")?.Trim() ?? string.Empty,
                GetString(item, "emisor_rfc")?.Trim() ?? string.Empty,
                GetString(item, "receptor_rfc")?.Trim() ?? string.Empty,
                ParseDecimal(GetString(item, "monto_total"))));
        }

        return result;
    }

    private static bool MatchesInvoice(FoundDocument document, StampLookupCriteria criteria)
    {
        if (!string.IsNullOrWhiteSpace(document.DocumentType) &&
            !string.Equals(document.DocumentType, "I", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if ((!string.IsNullOrWhiteSpace(document.EmisorRfc) &&
             !string.Equals(document.EmisorRfc, criteria.EmisorRfc, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(document.ReceptorRfc) &&
             !string.Equals(document.ReceptorRfc, criteria.ReceptorRfc, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (document.Total is decimal total && Math.Abs(total - criteria.Total) >= 0.01m)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(criteria.Series) &&
            !string.Equals(document.Series, criteria.Series, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(criteria.Folio) &&
            !string.Equals(document.Folio, criteria.Folio, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(criteria.Uuid) &&
            !string.Equals(document.Uuid, criteria.Uuid, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static bool MatchesPaymentDocument(FoundDocument document, PaymentLookupCriteria criteria)
    {
        if (!string.IsNullOrWhiteSpace(document.DocumentType) &&
            !string.Equals(document.DocumentType, "P", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if ((!string.IsNullOrWhiteSpace(document.EmisorRfc) &&
             !string.Equals(document.EmisorRfc, criteria.EmisorRfc, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(document.ReceptorRfc) &&
             !string.Equals(document.ReceptorRfc, criteria.ReceptorRfc, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(criteria.Series) &&
            !string.Equals(document.Series, criteria.Series, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(criteria.Folio) &&
            !string.Equals(document.Folio, criteria.Folio, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private async Task<StampFile?> TryDownloadPdfAsync(
        string? pdfUrl,
        string uuid,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pdfUrl) || _http is null)
        {
            return null;
        }

        try
        {
            var url = pdfUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? pdfUrl
                : $"{_options.ApiUrl!.TrimEnd('/')}/{pdfUrl.TrimStart('/')}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return content.Length == 0
                ? null
                : new StampFile(content, $"{uuid}.pdf", "application/pdf");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // El timbrado ya tuvo éxito: si el PDF no se puede descargar, se conserva al menos el XML.
            return null;
        }
    }

    private static StampFile? DecodeXml(JsonElement cfdi, string uuid)
    {
        var base64 = cfdi.ValueKind == JsonValueKind.Object
            ? GetString(cfdi, "XmlBase64") ?? GetString(cfdi, "xmlBase64")
            : null;
        if (string.IsNullOrWhiteSpace(base64))
        {
            return null;
        }

        try
        {
            var content = Convert.FromBase64String(base64);
            return content.Length == 0
                ? null
                : new StampFile(content, $"{uuid}.xml", "application/xml");
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string DescribeRejection(ProviderResponse response, string documentNoun)
    {
        var message = response.Message ?? string.Empty;
        var detail = string.IsNullOrWhiteSpace(message) ? string.Empty : $" Detalle del proveedor: {message}";
        return response.Code switch
        {
            501 => "Factura Digital rechazó la API key o pertenece a otro ambiente. Revisa la configuración de esta máquina.",
            601 => "Factura Digital no tiene folios disponibles en la cuenta. Compra folios antes de reintentar.",
            602 => "Factura Digital no tiene un CSD activo en la cuenta. Carga el CSD en el panel antes de timbrar.",
            625 => "Factura Digital no encontró el UUID en la cuenta.",
            706 => "Factura Digital no pudo abrir la llave privada del CSD. Vuelve a cargar el CSD en el panel.",
            702 => "Factura Digital rechazó el CFDI porque no cumple el esquema del SAT." + detail,
            400 => $"Factura Digital rechazó el {documentNoun}." + detail,
            _ => $"Factura Digital rechazó el {documentNoun}." + detail,
        };
    }

    private static string DescribeFailure(ProviderResponse response, string fallback)
    {
        var message = response.Message;
        return response.Code switch
        {
            501 => "Factura Digital rechazó la API key o pertenece a otro ambiente. Revisa la configuración de esta máquina.",
            601 => "Factura Digital no tiene saldo o folios disponibles en la cuenta.",
            602 => "Factura Digital no tiene un CSD activo en la cuenta.",
            4290 => "Factura Digital detuvo la petición por uso justo; no se reintentó.",
            _ => string.IsNullOrWhiteSpace(message)
                ? fallback
                : $"{fallback} Detalle del proveedor: {message}",
        };
    }

    private static string CancellationDetail(ProviderResponse response)
    {
        var parts = new[]
        {
            response.String("msg_error_detailt"),
            response.String("msg_error"),
            response.Message,
        }.Where(part => !string.IsNullOrWhiteSpace(part)).Distinct().ToList();
        return string.Join(" ", parts);
    }

    private static bool IsTimbrePrevious(string? errorType, string message) =>
        string.Equals(errorType, "timbre_previo", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("timbre_previo", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("timbre previo", StringComparison.OrdinalIgnoreCase);

    private static string RateSuffix(decimal rate)
    {
        var percentage = rate * 100m;
        return percentage == decimal.Truncate(percentage)
            ? decimal.Truncate(percentage).ToString("0", CultureInfo.InvariantCulture)
            : percentage.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string FormatAmount(decimal value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string FormatQuantity(decimal value) =>
        value.ToString("0.######", CultureInfo.InvariantCulture);

    private static string FormatRate(decimal value) =>
        value.ToString("0.000000", CultureInfo.InvariantCulture);

    private static decimal? ParseDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;

    private static SatInvoiceStatus ToSatStatus(string? status)
    {
        var value = status?.Trim();
        if (string.Equals(value, "Vigente", StringComparison.OrdinalIgnoreCase))
        {
            return SatInvoiceStatus.Vigente;
        }

        if (string.Equals(value, "Cancelando", StringComparison.OrdinalIgnoreCase))
        {
            return SatInvoiceStatus.Cancelling;
        }

        if (string.Equals(value, "Cancelado", StringComparison.OrdinalIgnoreCase))
        {
            return SatInvoiceStatus.Cancelled;
        }

        if (string.Equals(value, "No Encontrado", StringComparison.OrdinalIgnoreCase))
        {
            return SatInvoiceStatus.NotFound;
        }

        return SatInvoiceStatus.Unknown;
    }

    private static SatCancellationStatus ToSatCancellationStatus(string? status)
    {
        var value = status?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return SatCancellationStatus.None;
        }

        if (value.Contains("rechazada", StringComparison.OrdinalIgnoreCase))
        {
            return SatCancellationStatus.Rejected;
        }

        if (value.Contains("vencido", StringComparison.OrdinalIgnoreCase))
        {
            return SatCancellationStatus.Expired;
        }

        if (value.Contains("proceso", StringComparison.OrdinalIgnoreCase))
        {
            return SatCancellationStatus.InProcess;
        }

        if (value.Contains("con aceptación", StringComparison.OrdinalIgnoreCase))
        {
            return SatCancellationStatus.CancelledWithAcceptance;
        }

        if (value.Contains("sin aceptación", StringComparison.OrdinalIgnoreCase))
        {
            return SatCancellationStatus.CancelledWithoutAcceptance;
        }

        return SatCancellationStatus.Unknown;
    }

    private static string? GetString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool IsTransportFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException or TimeoutException;

    private static Result Failure(string message) =>
        Result.Failure([new ValidationError("Correo", message)]);

    private static Result<T> Failure<T>(string message) =>
        Result<T>.Failure([new ValidationError("Timbrado", message)]);

    private sealed record ComputedConcept(StampRequestConcept Concept, decimal Amount, decimal Tax);

    private sealed record ComputedTaxGroup(decimal Rate, decimal Base, decimal Tax);

    private sealed record ComputedPaymentDocument(PaymentStampRequestDocument Document, decimal Tax);

    private sealed record ComputedPaymentTaxGroup(decimal Rate, decimal Base, decimal Tax);

    private sealed record FoundDocument(
        string Uuid,
        string Folio,
        string Series,
        string DocumentType,
        string EmisorRfc,
        string ReceptorRfc,
        decimal? Total);

    private sealed record ProviderResponse(HttpStatusCode HttpStatus, JsonElement Root)
    {
        public int? Code
        {
            get
            {
                if (Root.ValueKind != JsonValueKind.Object ||
                    !Root.TryGetProperty("code", out var code))
                {
                    return null;
                }

                if (code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var number))
                {
                    return number;
                }

                return code.ValueKind == JsonValueKind.String &&
                       int.TryParse(code.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : null;
            }
        }

        public string? Message => GetString(Root, "message");

        public string? String(string property) => GetString(Root, property);

        public bool IsSuccessCode =>
            Code is null or 200 &&
            (int)HttpStatus is >= 200 and < 300;

        public bool TryObject(string property, out JsonElement value)
        {
            if (Root.ValueKind == JsonValueKind.Object &&
                Root.TryGetProperty(property, out value) &&
                value.ValueKind == JsonValueKind.Object)
            {
                return true;
            }

            value = default;
            return false;
        }
    }
}
