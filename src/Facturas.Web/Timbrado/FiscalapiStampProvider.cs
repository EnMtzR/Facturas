using Facturas.Domain;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;
using Fiscalapi.Common;
using Fiscalapi.Models;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Adaptador real del Proveedor de timbrado sobre el SDK oficial de Fiscalapi.
/// Vive fuera del dominio: la aplicación solo conoce <see cref="IStampProvider"/>.
/// </summary>
public sealed class FiscalapiStampProvider : IStampProvider
{
    private readonly FiscalapiOptions _options;
    private readonly IFiscalapiInvoiceClient? _invoices;

    public FiscalapiStampProvider(FiscalapiOptions options)
        : this(options, options.IsConfigured ? SdkFiscalapiInvoiceClient.Create(options) : null)
    {
    }

    public FiscalapiStampProvider(FiscalapiOptions options, IFiscalapiInvoiceClient? invoices)
    {
        _options = options;
        _invoices = invoices;
    }

    public string CurrentProviderName => StampProviderNames.Fiscalapi;

    /// <summary>
    /// Fiscalapi puede enviar correo y consultar estado; el consumidor debe leer estas banderas
    /// en vez de asumirlas. Tiene llave de idempotencia, así que el reintento automático es seguro.
    /// </summary>
    public StampProviderCapabilities Capabilities =>
        new(CanSendEmail: true, CanQueryStatus: true, SupportsIdempotentRetry: true);

    public async Task<StampResult> StampAsync(
        StampRequest request,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return StampResult.Rejected(configurationError);
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var response = await _invoices!.CreateAsync(ToInvoice(request), idempotencyKey.ToString());
            cancellationToken.ThrowIfCancellationRequested();

            if (response.Succeeded)
            {
                var invoice = response.Data;
                if (invoice is not null &&
                    !string.IsNullOrWhiteSpace(invoice.Uuid) &&
                    !string.IsNullOrWhiteSpace(invoice.Number))
                {
                    return StampResult.Stamped(
                        invoice.Uuid,
                        invoice.Number,
                        string.IsNullOrWhiteSpace(invoice.Id) ? null : invoice.Id);
                }

                return StampResult.Uncertain(
                    "Fiscalapi respondió que la factura se timbró, pero no devolvió UUID y folio. " +
                    "No vuelvas a timbrar hasta verificar el resultado con el Proveedor de timbrado.");
            }

            return IsUncertain(response.HttpStatusCode)
                ? StampResult.Uncertain(UncertainMessage)
                : StampResult.Rejected(DescribeFailure(response, StampFallbackMessage, StampNotFoundMessage));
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

    /// <summary>
    /// Busca la Factura timbrada por Emisor, Receptor, total y Conceptos dentro del rango de
    /// fechas. Solo resuelve cuando hay exactamente una coincidencia: si hay varias, no adivina.
    /// </summary>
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
            var response = await _invoices!.GetListAsync(new InvoiceListFilters
            {
                IssuerTin = criteria.EmisorRfc,
                RecipientTin = criteria.ReceptorRfc,
                From = criteria.From,
                To = criteria.To,
                PageNumber = 1,
                PageSize = 50,
            });
            cancellationToken.ThrowIfCancellationRequested();

            if (!response.Succeeded)
            {
                return Failure<StampResult?>(DescribeFailure(
                    response,
                    "No se pudo buscar la factura en el Proveedor de timbrado.",
                    "Fiscalapi no encontró facturas con esos datos."));
            }

            var candidates = (response.Data?.Items ?? [])
                .Where(invoice => Matches(invoice, criteria))
                .ToList();

            if (candidates.Count > 1)
            {
                return Failure<StampResult?>(
                    "Se encontraron varias facturas con los mismos datos y no se puede saber cuál corresponde. " +
                    "No emitas otra factura: contacta a soporte de tu Proveedor de timbrado.");
            }

            var match = candidates.SingleOrDefault();
            return Result<StampResult?>.Success(match is null
                ? null
                : StampResult.Stamped(
                    match.Uuid!,
                    match.Number!,
                    string.IsNullOrWhiteSpace(match.Id) ? null : match.Id));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return Failure<StampResult?>("No se pudo buscar la factura: no hubo respuesta del Proveedor de timbrado.");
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

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var response = await _invoices!.CreateAsync(ToPaymentInvoice(request), idempotencyKey.ToString());
            cancellationToken.ThrowIfCancellationRequested();

            if (response.Succeeded)
            {
                var invoice = response.Data;
                if (invoice is not null &&
                    !string.IsNullOrWhiteSpace(invoice.Uuid) &&
                    !string.IsNullOrWhiteSpace(invoice.Number))
                {
                    return StampResult.Stamped(
                        invoice.Uuid,
                        invoice.Number,
                        string.IsNullOrWhiteSpace(invoice.Id) ? null : invoice.Id);
                }

                return StampResult.Uncertain(
                    "Fiscalapi respondió que el complemento de pago se timbró, pero no devolvió UUID y folio. " +
                    "No vuelvas a timbrar hasta verificar el resultado con el Proveedor de timbrado.");
            }

            return IsUncertain(response.HttpStatusCode)
                ? StampResult.Uncertain(PaymentUncertainMessage)
                : StampResult.Rejected(DescribeFailure(
                    response,
                    PaymentFallbackMessage,
                    StampNotFoundMessage));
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

    /// <summary>
    /// Busca el Complemento de pago ya timbrado. Si la lista no trae el detalle del complemento,
    /// solo resuelve cuando hay un único CFDI tipo P del Receptor en el rango de fechas.
    /// </summary>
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
            var response = await _invoices!.GetListAsync(new InvoiceListFilters
            {
                IssuerTin = criteria.EmisorRfc,
                RecipientTin = criteria.ReceptorRfc,
                From = criteria.From,
                To = criteria.To,
                PageNumber = 1,
                PageSize = 50,
            });
            cancellationToken.ThrowIfCancellationRequested();

            if (!response.Succeeded)
            {
                return Failure<StampResult?>(DescribeFailure(
                    response,
                    "No se pudo buscar el complemento de pago en el Proveedor de timbrado.",
                    "Fiscalapi no encontró complementos de pago con esos datos."));
            }

            var candidates = (response.Data?.Items ?? [])
                .Where(invoice => MatchesPayment(invoice, criteria))
                .ToList();

            if (candidates.Count > 1)
            {
                return Failure<StampResult?>(
                    "Se encontraron varios complementos de pago con los mismos datos y no se puede saber cuál corresponde. " +
                    "No emitas otro complemento: contacta a soporte de tu Proveedor de timbrado.");
            }

            var match = candidates.SingleOrDefault();
            return Result<StampResult?>.Success(match is null
                ? null
                : StampResult.Stamped(
                    match.Uuid!,
                    match.Number!,
                    string.IsNullOrWhiteSpace(match.Id) ? null : match.Id));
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
        DownloadAsync(
            providerInvoiceId,
            id => _invoices!.GetXmlAsync(id),
            XmlFile,
            cancellationToken);

    public Task<Result<StampFile>> DownloadPdfAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default) =>
        DownloadAsync(
            providerInvoiceId,
            id => _invoices!.GetPdfAsync(new CreatePdfRequest { InvoiceId = id }),
            PdfFile,
            cancellationToken);

    public async Task<Result> SendEmailAsync(
        string providerInvoiceId,
        string email,
        CancellationToken cancellationToken = default)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return Failure(configurationError);
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var response = await _invoices!.SendAsync(new SendInvoiceRequest
            {
                InvoiceId = providerInvoiceId,
                ToEmail = email,
            });
            cancellationToken.ThrowIfCancellationRequested();

            return response.Succeeded
                ? Result.Success()
                : Failure(DescribeFailure(
                    response,
                    "El Proveedor de timbrado rechazó el envío del correo.",
                    "Fiscalapi no encontró la factura en su cuenta; no se puede enviar el correo.",
                    "Fiscalapi rechazó el envío del correo. Revisa el estado de la cuenta."));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return Failure(
                "No hubo respuesta del Proveedor de timbrado al enviar el correo.");
        }
    }

    public async Task<CancellationProviderResult> CancelAsync(
        string providerInvoiceId,
        string reasonCode,
        string? replacementUuid,
        CancellationToken cancellationToken = default)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return CancellationProviderResult.Failed(configurationError);
        }

        if (string.IsNullOrWhiteSpace(providerInvoiceId))
        {
            return CancellationProviderResult.Failed(CancellationMessages.MissingProviderInvoiceId);
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var response = await _invoices!.CancelAsync(new CancelInvoiceRequest
            {
                Id = providerInvoiceId,
                CancellationReasonCode = reasonCode,
                ReplacementUuid = replacementUuid,
            });
            cancellationToken.ThrowIfCancellationRequested();

            var acknowledgement = response.Data?.Base64CancellationAcknowledgement;
            if (response.Succeeded)
            {
                return CancellationProviderResult.Requested(
                    acknowledgement,
                    "El SAT recibió la solicitud de cancelación.");
            }

            if (response.HttpStatusCode == 422)
            {
                return CancellationProviderResult.Rejected(
                    "El SAT rechazó la cancelación." +
                    (ProviderDetail(response) is string detail ? $" Detalle del SAT: {detail}" : string.Empty),
                    acknowledgement);
            }

            return CancellationProviderResult.Failed(DescribeFailure(
                response,
                "No se pudo cancelar la factura.",
                "Fiscalapi no encontró la factura en su cuenta; no se puede cancelar.",
                "Fiscalapi rechazó la cancelación. Revisa el estado de la cuenta."));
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

    public async Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return Failure<InvoiceStatusSnapshot>(configurationError);
        }

        if (string.IsNullOrWhiteSpace(providerInvoiceId))
        {
            return Failure<InvoiceStatusSnapshot>(CancellationMessages.MissingProviderInvoiceIdForStatus);
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var response = await _invoices!.GetStatusAsync(new InvoiceStatusRequest
            {
                Id = providerInvoiceId,
            });
            cancellationToken.ThrowIfCancellationRequested();

            if (!response.Succeeded)
            {
                return Failure<InvoiceStatusSnapshot>(DescribeFailure(
                    response,
                    "No se pudo consultar el estado de la factura.",
                    "Fiscalapi no encontró la factura en su cuenta; no se puede consultar su estado."));
            }

            var data = response.Data;
            if (data is null)
            {
                return Failure<InvoiceStatusSnapshot>(
                    "Fiscalapi no devolvió el estado de la factura.");
            }

            var status = ToSatStatus(data.Status, data.StatusCode);
            var message = status == SatInvoiceStatus.NotFound
                ? "El SAT no encontró la Factura con los datos de la consulta. " +
                  "Una Factura recién timbrada puede tardar en aparecer."
                : null;

            return Result<InvoiceStatusSnapshot>.Success(new InvoiceStatusSnapshot(
                status,
                ToSatCancellationStatus(data.CancellationStatus),
                data.CancellationStatus,
                data.CancelableStatus,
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

    private async Task<Result<StampFile>> DownloadAsync(
        string providerInvoiceId,
        Func<string, Task<ApiResponse<FileResponse>>> download,
        StampFileFormat format,
        CancellationToken cancellationToken)
    {
        if (_options.ConfigurationError is string configurationError)
        {
            return Failure<StampFile>(configurationError);
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var response = await download(providerInvoiceId);
            cancellationToken.ThrowIfCancellationRequested();
            return ToFile(response, providerInvoiceId, format);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsTransportFailure(exception))
        {
            return Failure<StampFile>($"No se pudo descargar {format.Description}: no hubo respuesta del Proveedor de timbrado.");
        }
    }

    private const string StampFallbackMessage =
        "El Proveedor de timbrado rechazó la factura. El borrador se conserva para corregirlo.";

    private const string StampNotFoundMessage =
        "Fiscalapi no encontró los datos configurados. Revisa el identificador del emisor y la API key.";

    private const string PaymentFallbackMessage =
        "El Proveedor de timbrado rechazó el complemento de pago. El Pago se conserva para corregirlo.";

    private const string PaymentUncertainMessage =
        "El Proveedor de timbrado no confirmó el resultado: el complemento de pago pudo haberse timbrado. " +
        "No vuelvas a timbrar hasta verificar el resultado.";

    private const string UncertainMessage =
        "El Proveedor de timbrado no confirmó el resultado: la factura pudo haberse timbrado. " +
        "No vuelvas a timbrar hasta verificar el resultado.";

    private static readonly StampFileFormat XmlFile = new("xml", "application/xml", "el XML timbrado");
    private static readonly StampFileFormat PdfFile = new("pdf", "application/pdf", "el PDF");

    private Invoice ToInvoice(StampRequest request) => new()
    {
        VersionCode = "4.0",
        Series = request.EmisorSerie,
        Date = request.IssuedAt,
        PaymentFormCode = request.PaymentFormCode,
        PaymentMethodCode = request.PaymentMethodCode,
        CurrencyCode = request.CurrencyCode,
        ExchangeRate = request.ExchangeRate,
        TypeCode = "I",
        ExportCode = "01",
        ExpeditionZipCode = request.EmisorExpeditionPostalCode,
        // El CSD vive en Fiscalapi: se referencia a la persona emisora, nunca se envían sellos.
        Issuer = new InvoiceIssuer { Id = _options.IssuerPersonId },
        Recipient = new InvoiceRecipient
        {
            Tin = request.ReceptorRfc,
            LegalName = request.ReceptorLegalName,
            ZipCode = request.ReceptorPostalCode,
            TaxRegimeCode = request.ReceptorRegimenFiscal,
            CfdiUseCode = request.CfdiUseCode,
        },
        Items = request.Concepts.Select(ToInvoiceItem).ToList(),
    };

    private static InvoiceItem ToInvoiceItem(StampRequestConcept concept)
    {
        var hasTax = concept.TaxRate > 0m;
        return new InvoiceItem
        {
            ItemCode = concept.ProductSatKey,
            Quantity = concept.Quantity,
            UnitOfMeasurementCode = concept.UnitKey,
            UnitOfMeasurement = concept.Unit,
            Description = concept.Description,
            UnitPrice = concept.UnitValue,
            TaxObjectCode = hasTax ? "02" : "01",
            ItemTaxes = hasTax
                ?
                [
                    new InvoiceItemTax
                    {
                        TaxCode = "002",
                        TaxTypeCode = "Tasa",
                        TaxRate = concept.TaxRate,
                        TaxFlagCode = "T",
                    },
                ]
                : null,
        };
    }

    /// <summary>
    /// El Complemento de pago se envía como CFDI tipo P: moneda XXX, tipo de cambio y
    /// equivalencia en 1, Receptor con CP01 y un documento relacionado por Factura. Fiscalapi
    /// genera el Concepto que exige el SAT.
    /// </summary>
    private Invoice ToPaymentInvoice(PaymentStampRequest request) => new()
    {
        VersionCode = "4.0",
        Series = request.EmisorSerie,
        Date = request.IssuedAt,
        CurrencyCode = "XXX",
        ExchangeRate = 1m,
        TypeCode = "P",
        PaymentFormCode = null!,
        PaymentMethodCode = null!,
        ExportCode = "01",
        ExpeditionZipCode = request.EmisorExpeditionPostalCode,
        Issuer = new InvoiceIssuer { Id = _options.IssuerPersonId },
        Recipient = new InvoiceRecipient
        {
            Tin = request.ReceptorRfc,
            LegalName = request.ReceptorLegalName,
            ZipCode = request.ReceptorPostalCode,
            TaxRegimeCode = request.ReceptorRegimenFiscal,
            CfdiUseCode = "CP01",
        },
        Complement = new Complement
        {
            Payment = new InvoicePayment
            {
                PaymentDate = request.PaymentDate,
                PaymentFormCode = request.FormaPago,
                CurrencyCode = request.CurrencyCode,
                ExchangeRate = 1m,
                Amount = request.Total,
                OperationNumber = request.OperationNumber,
                PaidInvoices = request.Documents.Select(ToPaidInvoice).ToList(),
            },
        },
    };

    private static PaidInvoice ToPaidInvoice(PaymentStampRequestDocument document) => new()
    {
        Uuid = document.InvoiceUuid,
        Series = document.InvoiceSeries,
        Number = document.InvoiceFolio,
        CurrencyCode = document.CurrencyCode,
        PartialityNumber = document.Partiality,
        SubTotal = document.TaxBase,
        PreviousBalance = document.PreviousBalance,
        PaymentAmount = document.PaidAmount,
        RemainingBalance = document.RemainingBalance,
        TaxObjectCode = document.TaxObjectCode,
        Equivalence = 1m,
        ExchangeRate = 1m,
        PaidInvoiceTaxes = document.TaxRate > 0m
            ?
            [
                new PaidInvoiceTax
                {
                    Base = document.TaxBase,
                    TaxCode = "002",
                    TaxTypeCode = "Tasa",
                    TaxRate = document.TaxRate,
                    TaxFlagCode = "T",
                },
            ]
            : [],
    };

    private static Result<StampFile> ToFile(
        ApiResponse<FileResponse> response,
        string providerInvoiceId,
        StampFileFormat format)
    {
        if (!response.Succeeded)
        {
            return Failure<StampFile>(DescribeFailure(
                response,
                $"No se pudo descargar {format.Description} de la factura.",
                "Fiscalapi no encontró la factura en su cuenta; no se puede descargar el archivo."));
        }

        var file = response.Data;
        if (file is null || string.IsNullOrWhiteSpace(file.Base64File))
        {
            return Failure<StampFile>($"Fiscalapi no devolvió {format.Description} de la factura.");
        }

        byte[] content;
        try
        {
            content = Convert.FromBase64String(file.Base64File);
        }
        catch (FormatException)
        {
            return Failure<StampFile>($"Fiscalapi devolvió {format.Description} en un formato que no se pudo leer.");
        }

        var fileName = string.IsNullOrWhiteSpace(file.FileName)
            ? $"{providerInvoiceId}.{format.Extension}"
            : file.FileName;
        if (!Path.HasExtension(fileName))
        {
            fileName = $"{fileName}.{format.Extension}";
        }

        return Result<StampFile>.Success(new StampFile(content, fileName, format.ContentType));
    }

    private static Result Failure(string message) =>
        Result.Failure([new ValidationError("Timbrado", message)]);

    private static Result<T> Failure<T>(string message) =>
        Result<T>.Failure([new ValidationError("Timbrado", message)]);

    /// <summary>
    /// Una coincidencia válida exige Emisor, Receptor, total y, cuando la lista trae los
    /// Conceptos, la misma composición de partidas. Así no se confunde una factura recurrente
    /// del mismo Cliente con la que se está verificando.
    /// </summary>
    private static bool Matches(Invoice invoice, StampLookupCriteria criteria)
    {
        if (invoice.Recipient is null ||
            !string.Equals(invoice.Recipient.Tin, criteria.ReceptorRfc, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (invoice.Issuer is not null &&
            !string.Equals(invoice.Issuer.Tin, criteria.EmisorRfc, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (Math.Abs(invoice.Total - criteria.Total) >= 0.01m ||
            string.IsNullOrWhiteSpace(invoice.Uuid) ||
            string.IsNullOrWhiteSpace(invoice.Number))
        {
            return false;
        }

        return MatchesConcepts(invoice.Items, criteria.Concepts);
    }

    private static bool MatchesConcepts(
        IReadOnlyCollection<InvoiceItem>? items,
        IReadOnlyList<StampRequestConcept> concepts)
    {
        // La lista puede no traer las partidas; en ese caso basta la coincidencia única
        // por Emisor, Receptor, total y fechas.
        if (items is null || items.Count == 0)
        {
            return true;
        }

        if (items.Count != concepts.Count)
        {
            return false;
        }

        var remaining = items.ToList();
        foreach (var concept in concepts)
        {
            var index = remaining.FindIndex(item =>
                string.Equals(item.ItemCode, concept.ProductSatKey, StringComparison.Ordinal) &&
                item.Quantity == concept.Quantity &&
                Math.Abs(item.UnitPrice - concept.UnitValue) < 0.000001m);
            if (index < 0)
            {
                return false;
            }

            remaining.RemoveAt(index);
        }

        return true;
    }

    /// <summary>
    /// Un Complemento de pago válido exige Receptor, UUID, folio y, cuando la lista trae el
    /// detalle, el importe del Pago y las mismas Facturas relacionadas.
    /// </summary>
    private static bool MatchesPayment(Invoice invoice, PaymentLookupCriteria criteria)
    {
        if (invoice.Recipient is null ||
            !string.Equals(invoice.Recipient.Tin, criteria.ReceptorRfc, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (invoice.Issuer is not null &&
            !string.Equals(invoice.Issuer.Tin, criteria.EmisorRfc, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(invoice.Uuid) || string.IsNullOrWhiteSpace(invoice.Number))
        {
            return false;
        }

        var isPayment = string.Equals(invoice.TypeCode, "P", StringComparison.OrdinalIgnoreCase) ||
                        invoice.Complement?.Payment is not null;
        if (!isPayment)
        {
            return false;
        }

        var payment = invoice.Complement?.Payment;
        if (payment is null)
        {
            return true;
        }

        if (Math.Abs(payment.Amount - criteria.Total) >= 0.01m)
        {
            return false;
        }

        var paidUuids = (payment.PaidInvoices ?? [])
            .Select(paid => paid.Uuid)
            .Where(uuid => !string.IsNullOrWhiteSpace(uuid))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return paidUuids.Count == 0 ||
               criteria.PaidInvoiceUuids.All(uuid => paidUuids.Contains(uuid));
    }

    private static bool IsUncertain(int statusCode) =>
        statusCode == 0 || statusCode == 408 || statusCode == 409 || statusCode == 429 || statusCode >= 500;

    private static bool IsTransportFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException or TimeoutException;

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

    private static SatInvoiceStatus ToSatStatus(string? status, string? statusCode)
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

        if (string.Equals(value, "No Encontrado", StringComparison.OrdinalIgnoreCase) ||
            (string.IsNullOrWhiteSpace(value) && statusCode?.Contains("602", StringComparison.Ordinal) == true))
        {
            return SatInvoiceStatus.NotFound;
        }

        return SatInvoiceStatus.Unknown;
    }

    private static string? ProviderDetail<T>(ApiResponse<T> response)
    {
        var detail = string.IsNullOrWhiteSpace(response.Details)
            ? response.Message
            : response.Details;

        // El SDK usa este texto en inglés cuando no puede leer el cuerpo del error.
        if (string.Equals(detail, "Error processing server response", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(detail))
        {
            return null;
        }

        return detail;
    }

    private static string DescribeFailure<T>(
        ApiResponse<T> response,
        string fallback,
        string notFound,
        string? paymentRequired = null)
    {
        var detail = ProviderDetail(response);

        return response.HttpStatusCode switch
        {
            401 or 403 =>
                "Fiscalapi rechazó la API key o el tenant. Revisa la configuración de esta máquina.",
            402 =>
                paymentRequired
                ?? "Fiscalapi no tiene timbres disponibles. Revisa el saldo de la cuenta antes de reintentar.",
            404 => notFound,
            _ => string.IsNullOrWhiteSpace(detail)
                ? fallback
                : $"{fallback} Detalle del proveedor: {detail}",
        };
    }

    private sealed record StampFileFormat(string Extension, string ContentType, string Description);
}
