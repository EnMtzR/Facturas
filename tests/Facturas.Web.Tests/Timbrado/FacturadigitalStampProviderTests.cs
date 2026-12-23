using System.Net;
using System.Text;
using System.Text.Json;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;
using Facturas.Web.Timbrado;

namespace Facturas.Web.Tests.Timbrado;

public class FacturadigitalStampProviderTests
{
    private static readonly DateTime IssuedAt = new(2026, 12, 7, 12, 0, 0);

    [Fact]
    public async Task Invoice_json_sends_folio_auto_fixed_date_and_no_issuer_rfc_or_name()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, SuccessBody("UUID-1", "A", "1001")));
        var provider = Provider(handler);

        await provider.StampAsync(Request(), Guid.NewGuid());

        var request = Assert.Single(handler.Requests, item => item.Method == HttpMethod.Post);
        Assert.EndsWith("/invoice/create", request.Uri.AbsolutePath);
        Assert.Equal("application/x-www-form-urlencoded", request.ContentType);
        Assert.True(request.Form.ContainsKey("json"));
        Assert.Equal("test-key", request.Headers["X-Api-Key"]);

        using var json = JsonDocument.Parse(request.Form["json"]);
        var root = json.RootElement;
        Assert.Equal("4.0", root.GetProperty("Version").GetString());
        Assert.Equal("F", root.GetProperty("Serie").GetString());
        Assert.Equal("AUTO", root.GetProperty("Folio").GetString());
        Assert.Equal("2026-12-07T12:00:00", root.GetProperty("Fecha").GetString());
        Assert.Equal("I", root.GetProperty("TipoDeComprobante").GetString());
        Assert.Equal("01", root.GetProperty("Exportacion").GetString());
        Assert.Equal("01", root.GetProperty("FormaPago").GetString());
        Assert.Equal("PUE", root.GetProperty("MetodoPago").GetString());
        Assert.Equal("MXN", root.GetProperty("Moneda").GetString());
        Assert.Equal("64000", root.GetProperty("LugarExpedicion").GetString());
        Assert.Equal("200.00", root.GetProperty("SubTotal").GetString());
        Assert.Equal("232.00", root.GetProperty("Total").GetString());

        var emisor = root.GetProperty("Emisor");
        Assert.Equal("601", emisor.GetProperty("RegimenFiscal").GetString());
        Assert.False(emisor.TryGetProperty("Rfc", out _));
        Assert.False(emisor.TryGetProperty("Nombre", out _));

        var receptor = root.GetProperty("Receptor");
        Assert.Equal("XAXX010101000", receptor.GetProperty("Rfc").GetString());
        Assert.Equal("Comercializadora del Valle, S.A. de C.V.", receptor.GetProperty("Nombre").GetString());
        Assert.Equal("64000", receptor.GetProperty("DomicilioFiscalReceptor").GetString());
        Assert.Equal("601", receptor.GetProperty("RegimenFiscalReceptor").GetString());
        Assert.Equal("G03", receptor.GetProperty("UsoCFDI").GetString());

        var concept = root.GetProperty("Conceptos")[0];
        Assert.Equal("01010101", concept.GetProperty("ClaveProdServ").GetString());
        Assert.Equal("H87", concept.GetProperty("ClaveUnidad").GetString());
        Assert.Equal("Martillo", concept.GetProperty("Descripcion").GetString());
        Assert.Equal("2", concept.GetProperty("Cantidad").GetString());
        Assert.Equal("100.00", concept.GetProperty("ValorUnitario").GetString());
        Assert.Equal("200.00", concept.GetProperty("Importe").GetString());
        Assert.Equal("02", concept.GetProperty("ObjetoImp").GetString());

        var conceptTax = concept.GetProperty("Impuestos").GetProperty("Traslados")[0];
        Assert.Equal("200.00", conceptTax.GetProperty("Base").GetString());
        Assert.Equal("0.160000", conceptTax.GetProperty("TasaOCuota").GetString());
        Assert.Equal("32.00", conceptTax.GetProperty("Importe").GetString());

        var taxes = root.GetProperty("Impuestos");
        Assert.Equal("32.00", taxes.GetProperty("TotalImpuestosTrasladados").GetString());
        var transfer = taxes.GetProperty("Traslados")[0];
        Assert.Equal("002", transfer.GetProperty("Impuesto").GetString());
        Assert.Equal("0.160000", transfer.GetProperty("TasaOCuota").GetString());
    }

    [Fact]
    public async Task Successful_stamp_returns_uuid_xml_and_downloads_the_pdf_link()
    {
        var xml = "<cfdi:Comprobante />";
        var handler = new FakeHandler(request =>
            request.RequestUri!.AbsolutePath.Contains("docs/pdf", StringComparison.Ordinal)
                ? Binary(HttpStatusCode.OK, Encoding.ASCII.GetBytes("%PDF-1.4"))
                : Json(HttpStatusCode.OK, SuccessBody(
                    "UUID-1",
                    "A",
                    "1001",
                    Convert.ToBase64String(Encoding.UTF8.GetBytes(xml)),
                    "https://sandbox-app.facturadigital.com.mx/docs/pdf/UUID-1")));
        var provider = Provider(handler);

        var result = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.Equal(StampStatus.Stamped, result.Status);
        Assert.Equal("UUID-1", result.Uuid);
        Assert.Equal("1001", result.Folio);
        Assert.Equal("A", result.Series);
        Assert.Equal("UUID-1", result.ProviderInvoiceId);
        Assert.Equal(xml, Encoding.UTF8.GetString(result.XmlFile!.Content));
        Assert.Equal("%PDF-1.4", Encoding.ASCII.GetString(result.PdfFile!.Content));
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task A_failed_pdf_download_still_stamps_and_keeps_the_xml()
    {
        var xml = "<cfdi:Comprobante />";
        var handler = new FakeHandler(request =>
            request.RequestUri!.AbsolutePath.Contains("docs/pdf", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : Json(HttpStatusCode.OK, SuccessBody(
                    "UUID-1",
                    "A",
                    "1001",
                    Convert.ToBase64String(Encoding.UTF8.GetBytes(xml)),
                    "https://sandbox-app.facturadigital.com.mx/docs/pdf/UUID-1")));
        var provider = Provider(handler);

        var result = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.Equal(StampStatus.Stamped, result.Status);
        Assert.NotNull(result.XmlFile);
        Assert.Null(result.PdfFile);
    }

    [Fact]
    public async Task Payment_json_builds_a_type_p_cfdi_with_pagos20()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, SuccessBody("UUID-P", "P", "318")));
        var provider = Provider(handler);

        await provider.StampPaymentAsync(PaymentRequest(), Guid.NewGuid());

        var request = Assert.Single(handler.Requests);
        using var json = JsonDocument.Parse(request.Form["json"]);
        var root = json.RootElement;
        Assert.Equal("P", root.GetProperty("TipoDeComprobante").GetString());
        Assert.Equal("XXX", root.GetProperty("Moneda").GetString());
        Assert.Equal("0", root.GetProperty("SubTotal").GetString());
        Assert.Equal("0", root.GetProperty("Total").GetString());
        Assert.Equal("AUTO", root.GetProperty("Folio").GetString());
        Assert.Equal("CP01", root.GetProperty("Receptor").GetProperty("UsoCFDI").GetString());
        Assert.False(root.GetProperty("Emisor").TryGetProperty("Rfc", out _));
        Assert.False(root.TryGetProperty("FormaPago", out _));
        Assert.False(root.TryGetProperty("MetodoPago", out _));

        var concept = root.GetProperty("Conceptos")[0];
        Assert.Equal("84111506", concept.GetProperty("ClaveProdServ").GetString());
        Assert.Equal("ACT", concept.GetProperty("ClaveUnidad").GetString());
        Assert.Equal("Pago", concept.GetProperty("Descripcion").GetString());
        Assert.Equal("01", concept.GetProperty("ObjetoImp").GetString());

        var pagos = root.GetProperty("Complemento").GetProperty("Pagos20");
        var totals = pagos.GetProperty("Totales");
        Assert.Equal("100.00", totals.GetProperty("TotalTrasladosBaseIVA16").GetString());
        Assert.Equal("16.00", totals.GetProperty("TotalTrasladosImpuestoIVA16").GetString());
        Assert.Equal("116.00", totals.GetProperty("MontoTotalPagos").GetString());

        var pago = pagos.GetProperty("Pago")[0];
        Assert.Equal("2026-12-12T10:30:00", pago.GetProperty("FechaPago").GetString());
        Assert.Equal("03", pago.GetProperty("FormaDePagoP").GetString());
        Assert.Equal("MXN", pago.GetProperty("MonedaP").GetString());
        Assert.Equal("1", pago.GetProperty("TipoCambioP").GetString());
        Assert.Equal("116.00", pago.GetProperty("Monto").GetString());
        Assert.Equal("SPEI-1", pago.GetProperty("NumOperacion").GetString());

        var related = pago.GetProperty("DoctoRelacionado")[0];
        Assert.Equal("UUID-FACTURA", related.GetProperty("IdDocumento").GetString());
        Assert.Equal("F", related.GetProperty("Serie").GetString());
        Assert.Equal("F-1", related.GetProperty("Folio").GetString());
        Assert.Equal("1", related.GetProperty("NumParcialidad").GetString());
        Assert.Equal("116.00", related.GetProperty("ImpSaldoAnt").GetString());
        Assert.Equal("116.00", related.GetProperty("ImpPagado").GetString());
        Assert.Equal("0.00", related.GetProperty("ImpSaldoInsoluto").GetString());
        Assert.Equal("02", related.GetProperty("ObjetoImpDR").GetString());

        var relatedTax = related.GetProperty("ImpuestosDR").GetProperty("TrasladosDR")[0];
        Assert.Equal("100.00", relatedTax.GetProperty("BaseDR").GetString());
        Assert.Equal("0.160000", relatedTax.GetProperty("TasaOCuotaDR").GetString());
        Assert.Equal("16.00", relatedTax.GetProperty("ImporteDR").GetString());

        var paidTax = pago.GetProperty("ImpuestosP").GetProperty("TrasladosP")[0];
        Assert.Equal("100.00", paidTax.GetProperty("BaseP").GetString());
        Assert.Equal("16.00", paidTax.GetProperty("ImporteP").GetString());
    }

    [Fact]
    public async Task A_5034_is_uncertain_and_preserves_series_folio_and_uuid()
    {
        var handler = new FakeHandler(_ => Json(
            HttpStatusCode.BadRequest,
            """{"code":5034,"message":"El PAC no respondió a tiempo.","Serie":"A","Folio":"1001","context":{"uuid":"UUID-9"}}"""));
        var provider = Provider(handler);

        var result = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.Equal(StampStatus.Uncertain, result.Status);
        Assert.Equal("A", result.Series);
        Assert.Equal("1001", result.Folio);
        Assert.Equal("UUID-9", result.Uuid);
    }

    [Fact]
    public async Task A_timbre_previo_is_a_successful_stamp_with_the_context_uuid()
    {
        var handler = new FakeHandler(_ => Json(
            HttpStatusCode.BadRequest,
            """{"code":400,"errorType":"timbre_previo","message":"307 - El comprobante contiene un timbre previo.","context":{"uuid":"UUID-PREVIO"}}"""));
        var provider = Provider(handler);

        var result = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.Equal(StampStatus.Stamped, result.Status);
        Assert.Equal("UUID-PREVIO", result.Uuid);
        Assert.Equal("UUID-PREVIO", result.ProviderInvoiceId);
    }

    [Fact]
    public async Task Codes_5037_and_5040_are_rejections_that_allow_a_deliberate_retry()
    {
        foreach (var code in new[] { 5037, 5040 })
        {
            var handler = new FakeHandler(_ => Json(
                HttpStatusCode.BadRequest,
                $$"""{"code":{{code}},"message":"No se pudo timbrar."}"""));
            var provider = Provider(handler);

            var result = await provider.StampAsync(Request(), Guid.NewGuid());

            Assert.Equal(StampStatus.Rejected, result.Status);
            Assert.Contains("no se envió nada", result.Message);
            Assert.False(string.IsNullOrWhiteSpace(result.Message));
        }
    }

    [Fact]
    public async Task Code_4290_is_a_rejection_and_is_not_retried()
    {
        var handler = new FakeHandler(_ => Json(
            HttpStatusCode.TooManyRequests,
            """{"code":4290,"message":"Esta petición idéntica ya fue rechazada."}"""));
        var provider = Provider(handler);

        var result = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.Equal(StampStatus.Rejected, result.Status);
        Assert.Contains("uso justo", result.Message);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(501, "API key")]
    [InlineData(601, "folios")]
    [InlineData(602, "CSD")]
    [InlineData(625, "UUID")]
    [InlineData(706, "CSD")]
    [InlineData(702, "esquema del SAT")]
    [InlineData(400, "rechazó")]
    public async Task Provider_errors_are_reported_in_spanish(int code, string expected)
    {
        var handler = new FakeHandler(_ => Json(
            HttpStatusCode.BadRequest,
            $$"""{"code":{{code}},"message":"CFDI40143 - El RFC no existe."}"""));
        var provider = Provider(handler);

        var result = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.Equal(StampStatus.Rejected, result.Status);
        Assert.Contains(expected, result.Message);
    }

    [Fact]
    public async Task A_transport_failure_is_uncertain()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("sin red"));
        var provider = Provider(handler);

        var result = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.Equal(StampStatus.Uncertain, result.Status);
        Assert.Contains("pudo haberse timbrado", result.Message);
    }

    [Fact]
    public async Task An_empty_serie_is_rejected_before_calling_the_api()
    {
        var handler = new FakeHandler(_ => throw new InvalidOperationException("No debió llamar a la API."));
        var provider = Provider(handler);

        var result = await provider.StampAsync(Request() with { EmisorSerie = "" }, Guid.NewGuid());

        Assert.Equal(StampStatus.Rejected, result.Status);
        Assert.Contains("Serie", result.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Cancel_sends_headers_and_reads_code_and_acuse()
    {
        var handler = new FakeHandler(_ => Json(
            HttpStatusCode.OK,
            """{"code":200,"message":"Solicitud de cancelación exitosa","acuse":"ACUSE-B64"}"""));
        var provider = Provider(handler);

        var result = await provider.CancelAsync(Reference(), "01", "11111111-2222-4333-8444-555555555555");

        Assert.Equal(CancellationProviderStatus.Requested, result.Status);
        Assert.Equal("ACUSE-B64", result.AcknowledgementBase64);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.EndsWith("/invoice/cancel", request.Uri.AbsolutePath);
        Assert.Equal("UUID-1", request.Headers["UUID"]);
        Assert.Equal("01", request.Headers["MOTIVO"]);
        Assert.Equal("11111111-2222-4333-8444-555555555555", request.Headers["FOLIOSUSTITUCION"]);
    }

    [Fact]
    public async Task Cancel_with_reason_02_does_not_send_substitution_header_and_202_is_already_cancelled()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, """{"code":202,"message":"Previamente cancelado"}"""));
        var provider = Provider(handler);

        var result = await provider.CancelAsync(Reference(), "02", null);

        Assert.Equal(CancellationProviderStatus.Requested, result.Status);
        Assert.Contains("ya estaba cancelado", result.Message);
        Assert.False(Assert.Single(handler.Requests).Headers.ContainsKey("FOLIOSUSTITUCION"));
    }

    [Fact]
    public async Task Cancel_rejection_and_provider_failures_have_clear_outcomes()
    {
        var rejected = Provider(new FakeHandler(_ => Json(
            HttpStatusCode.OK,
            """{"code":203,"message":"Folio Fiscal No Correspondiente al Emisor"}""")));
        var rejectedResult = await rejected.CancelAsync(Reference(), "02", null);
        Assert.Equal(CancellationProviderStatus.Rejected, rejectedResult.Status);
        Assert.Contains("SAT rechazó", rejectedResult.Message);

        foreach (var code in new[] { 501, 601, 625 })
        {
            var failed = Provider(new FakeHandler(_ => Json(
                HttpStatusCode.BadRequest,
                $$"""{"code":{{code}},"message":"Error del proveedor"}""")));
            var result = await failed.CancelAsync(Reference(), "02", null);
            Assert.Equal(CancellationProviderStatus.Failed, result.Status);
        }

        var transport = Provider(new FakeHandler(_ => throw new HttpRequestException("sin red")));
        Assert.Equal(
            CancellationProviderStatus.Failed,
            (await transport.CancelAsync(Reference(), "02", null)).Status);
    }

    [Fact]
    public async Task GetStatus_sends_uuid_rfcs_and_total_without_thousand_separator_and_maps_sat_response()
    {
        var handler = new FakeHandler(_ => Json(
            HttpStatusCode.OK,
            """{"code":"200","sat_response":{"estado":"Cancelado","estatuscancelacion":"Cancelado con aceptación","escancelable":"No cancelable"}}"""));
        var provider = Provider(handler);

        var result = await provider.GetStatusAsync(Reference(total: 2494.58m) with { Uuid = "UUID-1" });

        Assert.True(result.IsSuccess);
        Assert.Equal(SatInvoiceStatus.Cancelled, result.Value!.Status);
        Assert.Equal(SatCancellationStatus.CancelledWithAcceptance, result.Value.CancellationState);
        Assert.Equal("No cancelable", result.Value.CancelableStatus);
        var uri = Assert.Single(handler.Requests).Uri.ToString();
        Assert.Contains("uuid=UUID-1", uri);
        Assert.Contains("rfcemisor=ABC120101AB1", uri);
        Assert.Contains("rfcreceptor=XAXX010101000", uri);
        Assert.Contains("total=2494.58", uri);
        Assert.DoesNotContain(",", uri);
    }

    [Fact]
    public async Task GetStatus_maps_vigente_and_no_encontrado()
    {
        var vigente = Provider(new FakeHandler(_ => Json(
            HttpStatusCode.OK,
            """{"code":200,"sat_response":{"estado":"Vigente","estatuscancelacion":"En proceso","escancelable":"Cancelable con aceptación"}}""")));
        var vigenteResult = await vigente.GetStatusAsync(Reference());
        Assert.Equal(SatInvoiceStatus.Vigente, vigenteResult.Value!.Status);
        Assert.Equal(SatCancellationStatus.InProcess, vigenteResult.Value.CancellationState);

        var notFound = Provider(new FakeHandler(_ => Json(
            HttpStatusCode.OK,
            """{"code":200,"sat_response":{"estado":"No Encontrado","estatuscancelacion":"","escancelable":"No cancelable"}}""")));
        var notFoundResult = await notFound.GetStatusAsync(Reference());
        Assert.Equal(SatInvoiceStatus.NotFound, notFoundResult.Value!.Status);
        Assert.Equal(SatCancellationStatus.None, notFoundResult.Value.CancellationState);
        Assert.Contains("no encontró", notFoundResult.Value.Message);
    }

    [Fact]
    public async Task SendEmail_uses_uuid_and_recipient_headers_and_maps_errors()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, """{"code":200,"message":"Email queued"}"""));
        var provider = Provider(handler);

        var result = await provider.SendEmailAsync(Reference(), "cliente@example.com");

        Assert.True(result.IsSuccess);
        var request = Assert.Single(handler.Requests);
        Assert.EndsWith("/invoice/send", request.Uri.AbsolutePath);
        Assert.Equal("UUID-1", request.Headers["UUID"]);
        Assert.Equal("cliente@example.com", request.Headers["RECIPIENT"]);

        foreach (var (code, expected) in new[] { (625, "UUID"), (601, "saldo") })
        {
            var failing = Provider(new FakeHandler(_ => Json(
                HttpStatusCode.BadRequest,
                $$"""{"code":{{code}},"message":"Error"}""")));
            var failure = await failing.SendEmailAsync(Reference(), "cliente@example.com");
            Assert.False(failure.IsSuccess);
            Assert.Contains(expected, failure.Errors[0].Message);
        }
    }

    [Fact]
    public async Task FindStamped_uses_filters_with_rfc_dates_type_and_series_folio_and_resolves_only_one()
    {
        var handler = new FakeHandler(_ => Json(
            HttpStatusCode.OK,
            """
            {"code":200,"documents":[
              {"uuid":"UUID-1","folio":"1001","serie":"A","tipodecomprobante":"I","emisor_rfc":"ABC120101AB1","receptor_rfc":"XAXX010101000","monto_total":"116.000000"}
            ]}
            """));
        var provider = Provider(handler);

        var result = await provider.FindStampedAsync(new StampLookupCriteria(
            "ABC120101AB1",
            "XAXX010101000",
            116m,
            [new StampRequestConcept("01010101", "H87", "Martillo", 1m, 100m, 0.16m)],
            new DateTime(2026, 12, 7),
            new DateTime(2026, 12, 7),
            Series: "A",
            Folio: "1001"));

        Assert.True(result.IsSuccess);
        Assert.Equal("UUID-1", result.Value!.Uuid);
        Assert.Equal("1001", result.Value.Folio);
        var request = Assert.Single(handler.Requests);
        Assert.EndsWith("/invoice/listwithfilters", request.Uri.AbsolutePath);
        using var filters = JsonDocument.Parse(request.Headers["Filters"]);
        Assert.Equal("ABC120101AB1", filters.RootElement.GetProperty("emisor_rfc").GetString());
        Assert.Equal("XAXX010101000", filters.RootElement.GetProperty("receptor_rfc").GetString());
        Assert.Equal("I", filters.RootElement.GetProperty("tipodecomprobante").GetString());
        Assert.Equal("A", filters.RootElement.GetProperty("serie").GetString());
        Assert.Equal("1001", filters.RootElement.GetProperty("folio").GetString());
        Assert.Equal("2026-12-07", filters.RootElement.GetProperty("fecha >=").GetString());
        Assert.Equal("2026-12-07", filters.RootElement.GetProperty("fecha <=").GetString());
    }

    [Fact]
    public async Task FindStamped_refuses_to_choose_between_two_matches()
    {
        var handler = new FakeHandler(_ => Json(
            HttpStatusCode.OK,
            """
            {"code":200,"documents":[
              {"uuid":"UUID-1","folio":"1001","serie":"A","tipodecomprobante":"I","emisor_rfc":"ABC120101AB1","receptor_rfc":"XAXX010101000","monto_total":"116.000000"},
              {"uuid":"UUID-2","folio":"1002","serie":"A","tipodecomprobante":"I","emisor_rfc":"ABC120101AB1","receptor_rfc":"XAXX010101000","monto_total":"116.000000"}
            ]}
            """));
        var provider = Provider(handler);

        var result = await provider.FindStampedAsync(new StampLookupCriteria(
            "ABC120101AB1",
            "XAXX010101000",
            116m,
            [],
            new DateTime(2026, 12, 7),
            new DateTime(2026, 12, 7)));

        Assert.False(result.IsSuccess);
        Assert.Contains("varias", result.Errors[0].Message);
    }

    [Fact]
    public async Task FindStampedPayment_searches_type_p_and_resolves_one_match()
    {
        var handler = new FakeHandler(_ => Json(
            HttpStatusCode.OK,
            """
            {"code":200,"documents":[
              {"uuid":"UUID-P","folio":"318","serie":"P","tipodecomprobante":"P","emisor_rfc":"ABC120101AB1","receptor_rfc":"XAXX010101000","monto_total":"0.000000"}
            ]}
            """));
        var provider = Provider(handler);

        var result = await provider.FindStampedPaymentAsync(new PaymentLookupCriteria(
            "ABC120101AB1",
            "XAXX010101000",
            116m,
            ["UUID-FACTURA"],
            new DateTime(2026, 12, 12),
            new DateTime(2026, 12, 12),
            Series: "P",
            Folio: "318"));

        Assert.True(result.IsSuccess);
        Assert.Equal("UUID-P", result.Value!.Uuid);
        using var filters = JsonDocument.Parse(Assert.Single(handler.Requests).Headers["Filters"]);
        Assert.Equal("P", filters.RootElement.GetProperty("tipodecomprobante").GetString());
        Assert.Equal("P", filters.RootElement.GetProperty("serie").GetString());
        Assert.Equal("318", filters.RootElement.GetProperty("folio").GetString());
    }

    [Fact]
    public async Task Downloads_by_uuid_explain_that_the_file_was_not_stored()
    {
        var provider = Provider(new FakeHandler(_ => throw new InvalidOperationException("No debió llamar a la API.")));

        var xml = await provider.DownloadXmlAsync("UUID-1");
        var pdf = await provider.DownloadPdfAsync("UUID-1");

        Assert.False(xml.IsSuccess);
        Assert.Contains("no se guardó", xml.Errors[0].Message);
        Assert.False(pdf.IsSuccess);
        Assert.Contains("no se guardó", pdf.Errors[0].Message);
    }

    [Fact]
    public void Capabilities_do_not_claim_idempotent_retry_but_offer_email_and_status()
    {
        var provider = new FacturadigitalStampProvider(new FacturadigitalOptions { ApiKey = "x" });

        Assert.False(provider.Capabilities.SupportsIdempotentRetry);
        Assert.True(provider.Capabilities.CanSendEmail);
        Assert.True(provider.Capabilities.CanQueryStatus);
    }

    private static FacturadigitalStampProvider Provider(FakeHandler handler) =>
        new(new FacturadigitalOptions { ApiKey = "test-key", Environment = "Sandbox" }, handler);

    private static StampDocumentReference Reference(decimal total = 116m) =>
        new("Facturadigital", "UUID-1", "UUID-1", "ABC120101AB1", "XAXX010101000", total);

    private static StampRequest Request() => new(
        EmisorRfc: "ABC120101AB1",
        EmisorLegalName: "Distribuidora del Norte, S.A. de C.V.",
        EmisorRegimenFiscal: "601",
        EmisorExpeditionPostalCode: "64000",
        EmisorSerie: "F",
        ReceptorRfc: "XAXX010101000",
        ReceptorLegalName: "Comercializadora del Valle, S.A. de C.V.",
        ReceptorPostalCode: "64000",
        ReceptorRegimenFiscal: "601",
        UsoCfdi: "G03",
        Subtotal: 200m,
        Taxes: 32m,
        Total: 232m,
        Concepts: [new StampRequestConcept("01010101", "H87", "Martillo", 2m, 100m, 0.16m, "Pieza")],
        IssuedAt: IssuedAt);

    private static PaymentStampRequest PaymentRequest() => new(
        EmisorRfc: "ABC120101AB1",
        EmisorLegalName: "Distribuidora del Norte, S.A. de C.V.",
        EmisorRegimenFiscal: "601",
        EmisorExpeditionPostalCode: "64000",
        EmisorSerie: "P",
        ReceptorRfc: "XAXX010101000",
        ReceptorLegalName: "Comercializadora del Valle, S.A. de C.V.",
        ReceptorPostalCode: "64000",
        ReceptorRegimenFiscal: "601",
        CurrencyCode: "MXN",
        Total: 116m,
        PaymentDate: new DateTime(2026, 12, 12, 10, 30, 0),
        FormaPago: "03",
        OperationNumber: "SPEI-1",
        IssuedAt: new DateTime(2026, 12, 12, 11, 0, 0),
        Documents:
        [
            new PaymentStampRequestDocument(
                "UUID-FACTURA",
                "F",
                "F-1",
                "MXN",
                1,
                116m,
                116m,
                0m,
                "02",
                100m,
                0.16m),
        ]);

    private static string SuccessBody(
        string uuid,
        string serie,
        string folio,
        string? xmlBase64 = null,
        string? pdf = null) =>
        JsonSerializer.Serialize(new
        {
            code = 200,
            message = "The document was generated successfully",
            cfdi = new Dictionary<string, object?>
            {
                ["UUID"] = uuid,
                ["Serie"] = serie,
                ["Folio"] = folio,
                ["XmlBase64"] = xmlBase64 ?? Convert.ToBase64String(Encoding.UTF8.GetBytes("<cfdi />")),
                ["PDF"] = pdf,
            },
        });

    private static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json"),
    };

    private static HttpResponseMessage Binary(HttpStatusCode status, byte[] content) => new(status)
    {
        Content = new ByteArrayContent(content),
    };

    private sealed record CapturedRequest(
        HttpMethod Method,
        Uri Uri,
        string? ContentType,
        Dictionary<string, string> Headers,
        Dictionary<string, string> Form);

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<CapturedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var headers = request.Headers.ToDictionary(
                header => header.Key,
                header => string.Join(",", header.Value),
                StringComparer.OrdinalIgnoreCase);
            var form = new Dictionary<string, string>();
            string? contentType = null;
            if (request.Content is not null)
            {
                contentType = request.Content.Headers.ContentType?.ToString();
                var body = await request.Content.ReadAsStringAsync(cancellationToken);
                if (contentType?.Contains("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) == true)
                {
                    foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = pair.Split('=', 2);
                        form[Uri.UnescapeDataString(parts[0].Replace('+', ' '))] =
                            Uri.UnescapeDataString((parts.Length > 1 ? parts[1] : string.Empty).Replace('+', ' '));
                    }
                }
            }

            Requests.Add(new CapturedRequest(request.Method, request.RequestUri!, contentType, headers, form));
            return respond(request);
        }
    }
}
