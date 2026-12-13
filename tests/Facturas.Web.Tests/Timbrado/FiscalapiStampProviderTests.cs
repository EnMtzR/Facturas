using System.Text;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;
using Facturas.Web.Timbrado;
using Fiscalapi.Common;
using Fiscalapi.Models;

namespace Facturas.Web.Tests.Timbrado;

public class FiscalapiStampProviderTests
{
    [Fact]
    public async Task Stamp_sends_the_issuer_by_reference_and_the_rest_by_values()
    {
        var client = new FakeInvoiceClient
        {
            CreateResponse = StampedResponse("UUID-1", "F-000123", "invoice-1"),
        };
        var provider = Provider(client);

        await provider.StampAsync(Request(), Key());

        var invoice = client.CreatedInvoice!;
        Assert.Equal("issuer-person-1", invoice.Issuer!.Id);
        Assert.Null(invoice.Issuer.TaxCredentials);
        Assert.Equal("F", invoice.Series);
        Assert.Equal("64000", invoice.ExpeditionZipCode);
        Assert.Equal("MXN", invoice.CurrencyCode);
        Assert.Equal("01", invoice.PaymentFormCode);
        Assert.Equal("PUE", invoice.PaymentMethodCode);
        Assert.Equal("I", invoice.TypeCode);

        Assert.Equal("XAXX010101000", invoice.Recipient!.Tin);
        Assert.Equal("Comercializadora del Valle, S.A. de C.V.", invoice.Recipient.LegalName);
        Assert.Equal("64000", invoice.Recipient.ZipCode);
        Assert.Equal("601", invoice.Recipient.TaxRegimeCode);
        Assert.Equal("G03", invoice.Recipient.CfdiUseCode);

        var item = Assert.Single(invoice.Items!);
        Assert.Equal("01010101", item.ItemCode);
        Assert.Equal("H87", item.UnitOfMeasurementCode);
        Assert.Equal("Martillo", item.Description);
        Assert.Equal(2m, item.Quantity);
        Assert.Equal(100m, item.UnitPrice);
        Assert.Equal("02", item.TaxObjectCode);

        var tax = Assert.Single(item.ItemTaxes!);
        Assert.Equal("002", tax.TaxCode);
        Assert.Equal("Tasa", tax.TaxTypeCode);
        Assert.Equal(0.16m, tax.TaxRate);
        Assert.Equal("T", tax.TaxFlagCode);
    }

    [Fact]
    public async Task Stamp_sends_the_five_fiscal_values_from_the_request()
    {
        var client = new FakeInvoiceClient
        {
            CreateResponse = StampedResponse("UUID-1", "F-000123", "invoice-1"),
        };
        var provider = Provider(client);
        var request = Request() with
        {
            PaymentFormCode = "99",
            PaymentMethodCode = "PPD",
            UsoCfdi = "I08",
            CurrencyCode = "USD",
            ExchangeRate = 17.5m,
        };

        await provider.StampAsync(request, Key());

        var invoice = client.CreatedInvoice!;
        Assert.Equal("99", invoice.PaymentFormCode);
        Assert.Equal("PPD", invoice.PaymentMethodCode);
        Assert.Equal("USD", invoice.CurrencyCode);
        Assert.Equal(17.5m, invoice.ExchangeRate);
        Assert.Equal("I08", invoice.Recipient!.CfdiUseCode);
        Assert.Equal("01", invoice.ExportCode);
    }

    [Fact]
    public async Task Stamp_returns_uuid_folio_and_the_provider_invoice_id()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            CreateResponse = StampedResponse("UUID-1", "F-000123", "invoice-1"),
        });

        var result = await provider.StampAsync(Request(), Key());

        Assert.Equal(StampStatus.Stamped, result.Status);
        Assert.Equal("UUID-1", result.Uuid);
        Assert.Equal("F-000123", result.Folio);
        Assert.Equal("invoice-1", result.ProviderInvoiceId);
    }

    [Fact]
    public async Task Stamp_sends_the_idempotency_key_to_the_provider()
    {
        var client = new FakeInvoiceClient
        {
            CreateResponse = StampedResponse("UUID-1", "F-000123", "invoice-1"),
        };
        var provider = Provider(client);

        await provider.StampAsync(Request(), Key());

        Assert.Equal("11111111-2222-4333-8444-555555555555", client.CreatedIdempotencyKey);
    }

    [Fact]
    public async Task Stamp_uses_the_request_date_so_a_retry_sends_the_same_body()
    {
        var client = new FakeInvoiceClient
        {
            CreateResponse = StampedResponse("UUID-1", "F-000123", "invoice-1"),
        };
        var provider = Provider(client);

        await provider.StampAsync(Request(), Key());

        Assert.Equal(new DateTime(2026, 12, 7, 12, 0, 0), client.CreatedInvoice!.Date);
    }

    [Fact]
    public async Task FindStamped_returns_the_invoice_that_matches_recipient_total_and_dates()
    {
        var client = new FakeInvoiceClient
        {
            ListResponse = new ApiResponse<PagedList<Invoice>>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new PagedList<Invoice>
                {
                    Items =
                    [
                        new Invoice
                        {
                            Id = "invoice-1",
                            Uuid = "UUID-OTHER",
                            Number = "F-1",
                            Total = 99m,
                            Recipient = new InvoiceRecipient { Tin = "XAXX010101000" },
                        },
                        new Invoice
                        {
                            Id = "invoice-2",
                            Uuid = "UUID-MATCH",
                            Number = "F-2",
                            Total = 116m,
                            Issuer = new InvoiceIssuer { Tin = "ABC120101AB1" },
                            Recipient = new InvoiceRecipient { Tin = "XAXX010101000" },
                            Items =
                            [
                                new InvoiceItem
                                {
                                    ItemCode = "01010101",
                                    Quantity = 2m,
                                    UnitPrice = 100m,
                                    Description = "Martillo",
                                },
                            ],
                        },
                    ],
                },
            },
        };
        var provider = Provider(client);

        var result = await provider.FindStampedAsync(Lookup());

        Assert.True(result.IsSuccess);
        Assert.Equal("UUID-MATCH", result.Value!.Uuid);
        Assert.Equal("F-2", result.Value.Folio);
        Assert.Equal("invoice-2", result.Value.ProviderInvoiceId);
        Assert.Equal("ABC120101AB1", client.RequestedFilters!.IssuerTin);
        Assert.Equal("XAXX010101000", client.RequestedFilters.RecipientTin);
        Assert.Equal(new DateTime(2026, 12, 7, 10, 0, 0), client.RequestedFilters.From);
        Assert.Equal(new DateTime(2026, 12, 7, 12, 0, 0), client.RequestedFilters.To);
    }

    [Fact]
    public async Task FindStamped_returns_null_when_no_invoice_matches()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            ListResponse = new ApiResponse<PagedList<Invoice>>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new PagedList<Invoice> { Items = [] },
            },
        });

        var result = await provider.FindStampedAsync(Lookup());

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task FindStamped_does_not_match_an_invoice_with_different_concepts()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            ListResponse = new ApiResponse<PagedList<Invoice>>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new PagedList<Invoice>
                {
                    Items =
                    [
                        new Invoice
                        {
                            Id = "invoice-1",
                            Uuid = "UUID-WRONG",
                            Number = "F-1",
                            Total = 116m,
                            Issuer = new InvoiceIssuer { Tin = "ABC120101AB1" },
                            Recipient = new InvoiceRecipient { Tin = "XAXX010101000" },
                            Items =
                            [
                                new InvoiceItem
                                {
                                    ItemCode = "01010101",
                                    Quantity = 1m,
                                    UnitPrice = 100m,
                                },
                            ],
                        },
                    ],
                },
            },
        });

        var result = await provider.FindStampedAsync(Lookup());

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task FindStamped_refuses_to_choose_between_two_matching_invoices()
    {
        var invoice = new Invoice
        {
            Id = "invoice-1",
            Uuid = "UUID-1",
            Number = "F-1",
            Total = 116m,
            Issuer = new InvoiceIssuer { Tin = "ABC120101AB1" },
            Recipient = new InvoiceRecipient { Tin = "XAXX010101000" },
            Items = [new InvoiceItem { ItemCode = "01010101", Quantity = 2m, UnitPrice = 100m }],
        };
        var other = new Invoice
        {
            Id = "invoice-2",
            Uuid = "UUID-2",
            Number = "F-2",
            Total = 116m,
            Issuer = new InvoiceIssuer { Tin = "ABC120101AB1" },
            Recipient = new InvoiceRecipient { Tin = "XAXX010101000" },
            Items = [new InvoiceItem { ItemCode = "01010101", Quantity = 2m, UnitPrice = 100m }],
        };
        var provider = Provider(new FakeInvoiceClient
        {
            ListResponse = new ApiResponse<PagedList<Invoice>>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new PagedList<Invoice> { Items = [invoice, other] },
            },
        });

        var result = await provider.FindStampedAsync(Lookup());

        Assert.False(result.IsSuccess);
        Assert.Contains("varias facturas", Assert.Single(result.Errors).Message);
    }

    [Theory]
    [InlineData(409)]
    [InlineData(429)]
    public async Task Transient_client_errors_leave_the_result_uncertain(int statusCode)
    {
        var provider = Provider(new FakeInvoiceClient
        {
            CreateResponse = Failure<Invoice>(statusCode, "Transient error"),
        });

        var result = await provider.StampAsync(Request(), Key());

        Assert.Equal(StampStatus.Uncertain, result.Status);
        Assert.Contains("pudo haberse timbrado", result.Message);
    }

    [Fact]
    public async Task A_lookup_failure_is_explained_in_spanish()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            ListResponse = Failure<PagedList<Invoice>>(503, "Service Unavailable"),
        });

        var result = await provider.FindStampedAsync(Lookup());

        Assert.False(result.IsSuccess);
        Assert.Contains("No se pudo buscar la factura", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task A_rejection_from_the_provider_is_rejected_with_a_spanish_message()
    {
        const string message = "Receptor.TaxRegimeCode: El régimen fiscal no corresponde al RFC del receptor.";
        var provider = Provider(new FakeInvoiceClient
        {
            CreateResponse = Failure<Invoice>(400, message),
        });

        var result = await provider.StampAsync(Request(), Key());

        Assert.Equal(StampStatus.Rejected, result.Status);
        Assert.Contains("El Proveedor de timbrado rechazó la factura", result.Message);
        Assert.Contains(message, result.Message);
        Assert.Null(result.Uuid);
    }

    [Fact]
    public async Task A_generic_english_error_from_the_sdk_is_not_shown_to_the_user()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            CreateResponse = Failure<Invoice>(400, "Error processing server response"),
        });

        var result = await provider.StampAsync(Request(), Key());

        Assert.Equal(StampStatus.Rejected, result.Status);
        Assert.Contains("El Proveedor de timbrado rechazó la factura", result.Message);
        Assert.DoesNotContain("Error processing", result.Message);
    }

    [Fact]
    public async Task An_unauthorized_response_is_explained_in_spanish()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            CreateResponse = Failure<Invoice>(401, "Unauthorized"),
        });

        var result = await provider.StampAsync(Request(), Key());

        Assert.Equal(StampStatus.Rejected, result.Status);
        Assert.Contains("API key", result.Message);
    }

    [Fact]
    public async Task A_server_error_leaves_the_result_uncertain()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            CreateResponse = Failure<Invoice>(503, "Service Unavailable"),
        });

        var result = await provider.StampAsync(Request(), Key());

        Assert.Equal(StampStatus.Uncertain, result.Status);
        Assert.Contains("pudo haberse timbrado", result.Message);
    }

    [Fact]
    public async Task A_network_failure_leaves_the_result_uncertain()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            CreateException = new HttpRequestException("La conexión se cortó."),
        });

        var result = await provider.StampAsync(Request(), Key());

        Assert.Equal(StampStatus.Uncertain, result.Status);
        Assert.Contains("pudo haberse timbrado", result.Message);
    }

    [Fact]
    public async Task Missing_configuration_does_not_call_the_provider_and_explains_it_in_spanish()
    {
        var client = new FakeInvoiceClient();
        var provider = new FiscalapiStampProvider(
            new FiscalapiOptions { Environment = "Test", ApiKey = string.Empty },
            client);

        var result = await provider.StampAsync(Request(), Key());

        Assert.Equal(StampStatus.Rejected, result.Status);
        Assert.Contains("Falta configurar Fiscalapi", result.Message);
        Assert.Null(client.CreatedInvoice);
    }

    [Fact]
    public async Task A_concept_without_tax_is_sent_as_not_tax_object()
    {
        var client = new FakeInvoiceClient
        {
            CreateResponse = StampedResponse("UUID-1", "F-1", "invoice-1"),
        };
        var provider = Provider(client);

        await provider.StampAsync(Request(taxRate: 0m), Key());

        var item = Assert.Single(client.CreatedInvoice!.Items!);
        Assert.Equal("01", item.TaxObjectCode);
        Assert.Null(item.ItemTaxes);
    }

    [Fact]
    public async Task StampPayment_sends_a_type_P_invoice_with_XXX_CP01_and_the_paid_invoices()
    {
        var client = new FakeInvoiceClient
        {
            CreateResponse = StampedResponse("UUID-CP", "CP-1", "payment-1"),
        };
        var provider = Provider(client);

        var result = await provider.StampPaymentAsync(PaymentRequest(), Key());

        Assert.Equal(StampStatus.Stamped, result.Status);
        Assert.Equal("UUID-CP", result.Uuid);
        Assert.Equal("CP-1", result.Folio);
        Assert.Equal("payment-1", result.ProviderInvoiceId);

        var invoice = client.CreatedInvoice!;
        Assert.Equal("P", invoice.TypeCode);
        Assert.Equal("XXX", invoice.CurrencyCode);
        Assert.Equal(1m, invoice.ExchangeRate);
        Assert.Equal("issuer-person-1", invoice.Issuer!.Id);
        Assert.Equal("F", invoice.Series);
        Assert.Equal("64000", invoice.ExpeditionZipCode);
        Assert.Null(invoice.Items);
        Assert.Equal("CP01", invoice.Recipient!.CfdiUseCode);
        Assert.Equal(new DateTime(2026, 12, 7, 12, 0, 0), invoice.Date);

        var payment = invoice.Complement!.Payment!;
        Assert.Equal(new DateTime(2026, 12, 7, 11, 0, 0), payment.PaymentDate);
        Assert.Equal("03", payment.PaymentFormCode);
        Assert.Equal("MXN", payment.CurrencyCode);
        Assert.Equal(1m, payment.ExchangeRate);
        Assert.Equal(116m, payment.Amount);
        Assert.Equal("SPEI-123", payment.OperationNumber);

        var paid = Assert.Single(payment.PaidInvoices!);
        Assert.Equal("UUID-FACTURA", paid.Uuid);
        Assert.Equal("F", paid.Series);
        Assert.Equal("F-1", paid.Number);
        Assert.Equal("MXN", paid.CurrencyCode);
        Assert.Equal(1, paid.PartialityNumber);
        Assert.Equal(116m, paid.PreviousBalance);
        Assert.Equal(116m, paid.PaymentAmount);
        Assert.Equal(0m, paid.RemainingBalance);
        Assert.Equal("02", paid.TaxObjectCode);
        Assert.Equal(1m, paid.Equivalence);
        Assert.Equal(100m, paid.SubTotal);

        var tax = Assert.Single(paid.PaidInvoiceTaxes!);
        Assert.Equal(100m, tax.Base);
        Assert.Equal("002", tax.TaxCode);
        Assert.Equal("Tasa", tax.TaxTypeCode);
        Assert.Equal(0.16m, tax.TaxRate);
        Assert.Equal("T", tax.TaxFlagCode);
    }

    [Fact]
    public async Task FindStampedPayment_matches_the_amount_and_the_paid_invoice_uuids()
    {
        var client = new FakeInvoiceClient
        {
            ListResponse = new ApiResponse<PagedList<Invoice>>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new PagedList<Invoice>
                {
                    Items =
                    [
                        new Invoice
                        {
                            Id = "other",
                            Uuid = "UUID-OTHER",
                            Number = "CP-OTHER",
                            Total = 0m,
                            TypeCode = "P",
                            Recipient = new InvoiceRecipient { Tin = "XAXX010101000" },
                            Complement = new Complement
                            {
                                Payment = new InvoicePayment
                                {
                                    Amount = 58m,
                                    PaidInvoices = [new PaidInvoice { Uuid = "UUID-FACTURA" }],
                                },
                            },
                        },
                        new Invoice
                        {
                            Id = "payment-1",
                            Uuid = "UUID-CP",
                            Number = "CP-1",
                            Total = 0m,
                            TypeCode = "P",
                            Issuer = new InvoiceIssuer { Tin = "ABC120101AB1" },
                            Recipient = new InvoiceRecipient { Tin = "XAXX010101000" },
                            Complement = new Complement
                            {
                                Payment = new InvoicePayment
                                {
                                    Amount = 116m,
                                    PaidInvoices = [new PaidInvoice { Uuid = "UUID-FACTURA" }],
                                },
                            },
                        },
                    ],
                },
            },
        };
        var provider = Provider(client);

        var result = await provider.FindStampedPaymentAsync(new PaymentLookupCriteria(
            EmisorRfc: "ABC120101AB1",
            ReceptorRfc: "XAXX010101000",
            Total: 116m,
            PaidInvoiceUuids: ["UUID-FACTURA"],
            From: new DateTime(2026, 12, 7, 10, 0, 0),
            To: new DateTime(2026, 12, 7, 12, 0, 0)));

        Assert.True(result.IsSuccess);
        Assert.Equal("UUID-CP", result.Value!.Uuid);
        Assert.Equal("CP-1", result.Value.Folio);
        Assert.Equal("payment-1", result.Value.ProviderInvoiceId);
    }

    [Fact]
    public async Task FindStampedPayment_returns_null_when_only_other_payments_match_the_recipient()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            ListResponse = new ApiResponse<PagedList<Invoice>>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new PagedList<Invoice> { Items = [] },
            },
        });

        var result = await provider.FindStampedPaymentAsync(new PaymentLookupCriteria(
            EmisorRfc: "ABC120101AB1",
            ReceptorRfc: "XAXX010101000",
            Total: 116m,
            PaidInvoiceUuids: ["UUID-FACTURA"],
            From: new DateTime(2026, 12, 7, 10, 0, 0),
            To: new DateTime(2026, 12, 7, 12, 0, 0)));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task DownloadXml_returns_the_decoded_file()
    {
        var content = Encoding.UTF8.GetBytes("<cfdi:Comprobante />");
        var client = new FakeInvoiceClient
        {
            XmlResponse = SuccessfulFile(Convert.ToBase64String(content), "factura.xml"),
        };
        var provider = Provider(client);

        var result = await provider.DownloadXmlAsync("invoice-1");

        Assert.True(result.IsSuccess);
        Assert.Equal("invoice-1", client.RequestedXmlInvoiceId);
        Assert.Equal(content, result.Value!.Content);
        Assert.Equal("factura.xml", result.Value.FileName);
        Assert.Equal("application/xml", result.Value.ContentType);
    }

    [Fact]
    public async Task DownloadPdf_requests_the_pdf_of_the_stamped_invoice()
    {
        var content = Encoding.ASCII.GetBytes("%PDF-1.4");
        var client = new FakeInvoiceClient
        {
            PdfResponse = SuccessfulFile(Convert.ToBase64String(content), "factura.pdf"),
        };
        var provider = Provider(client);

        var result = await provider.DownloadPdfAsync("invoice-1");

        Assert.True(result.IsSuccess);
        Assert.Equal("invoice-1", client.RequestedPdf!.InvoiceId);
        Assert.Equal(content, result.Value!.Content);
        Assert.Equal("application/pdf", result.Value.ContentType);
    }

    [Fact]
    public async Task A_download_failure_is_explained_in_spanish()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            XmlResponse = Failure<FileResponse>(404, "Not Found"),
        });

        var result = await provider.DownloadXmlAsync("invoice-1");

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal("Timbrado", error.Field);
        Assert.Contains("Fiscalapi no encontró", error.Message);
    }

    [Fact]
    public async Task SendEmail_sends_the_invoice_id_and_the_client_email()
    {
        var client = new FakeInvoiceClient
        {
            SendResponse = new ApiResponse<bool> { Succeeded = true, HttpStatusCode = 200, Data = true },
        };
        var provider = Provider(client);

        var result = await provider.SendEmailAsync("invoice-1", "cliente@example.com");

        Assert.True(result.IsSuccess);
        Assert.Equal("invoice-1", client.SentRequest!.InvoiceId);
        Assert.Equal("cliente@example.com", client.SentRequest.ToEmail);
    }

    [Fact]
    public async Task A_failed_email_is_explained_in_spanish()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            SendResponse = Failure<bool>(400, "El correo no es válido."),
        });

        var result = await provider.SendEmailAsync("invoice-1", "cliente@example.com");

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Contains("El Proveedor de timbrado rechazó el envío del correo.", error.Message);
        Assert.Contains("El correo no es válido.", error.Message);
        Assert.DoesNotContain("No se pudo enviar la factura por correo", error.Message);
    }

    [Fact]
    public async Task A_402_while_sending_email_does_not_talk_about_stamps()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            SendResponse = Failure<bool>(402, "Payment Required"),
        });

        var result = await provider.SendEmailAsync("invoice-1", "cliente@example.com");

        Assert.False(result.IsSuccess);
        var message = Assert.Single(result.Errors).Message;
        Assert.Contains("Revisa el estado de la cuenta", message);
        Assert.DoesNotContain("timbres", message);
    }

    [Fact]
    public async Task Missing_configuration_does_not_send_email_and_explains_it_in_spanish()
    {
        var client = new FakeInvoiceClient();
        var provider = new FiscalapiStampProvider(
            new FiscalapiOptions { Environment = "Test", ApiKey = string.Empty },
            client);

        var result = await provider.SendEmailAsync("invoice-1", "cliente@example.com");

        Assert.False(result.IsSuccess);
        Assert.Contains("Falta configurar Fiscalapi", Assert.Single(result.Errors).Message);
        Assert.Null(client.SentRequest);
    }

    [Fact]
    public async Task A_network_failure_while_sending_email_is_explained_in_spanish()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            SendException = new HttpRequestException("La conexión se cortó."),
        });

        var result = await provider.SendEmailAsync("invoice-1", "cliente@example.com");

        Assert.False(result.IsSuccess);
        Assert.Contains(
            "No hubo respuesta del Proveedor de timbrado al enviar el correo.",
            Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Cancel_sends_the_provider_invoice_id_reason_and_replacement_without_credentials()
    {
        var client = new FakeInvoiceClient
        {
            CancelResponse = new ApiResponse<CancelInvoiceResponse>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new CancelInvoiceResponse { Base64CancellationAcknowledgement = "ACUSE" },
            },
        };
        var provider = Provider(client);

        await provider.CancelAsync("invoice-1", "01", "11111111-2222-4333-8444-555555555555");

        var request = client.CancelRequest!;
        Assert.Equal("invoice-1", request.Id);
        Assert.Null(request.InvoiceUuid);
        Assert.Null(request.Rfc);
        Assert.Equal("01", request.CancellationReasonCode);
        Assert.Equal("11111111-2222-4333-8444-555555555555", request.ReplacementUuid);
        Assert.Null(request.TaxCredentials);
    }

    [Fact]
    public async Task A_200_returns_the_acknowledgement_and_marks_the_request_as_received()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            CancelResponse = new ApiResponse<CancelInvoiceResponse>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new CancelInvoiceResponse { Base64CancellationAcknowledgement = "ACUSE-BASE64" },
            },
        });

        var result = await provider.CancelAsync("invoice-1", "02", null);

        Assert.Equal(CancellationProviderStatus.Requested, result.Status);
        Assert.Equal("ACUSE-BASE64", result.AcknowledgementBase64);
    }

    [Fact]
    public async Task A_422_is_a_rejection_with_the_sat_message_and_the_acknowledgement()
    {
        const string detail = "SAT 203: el folio fiscal no corresponde al emisor de la solicitud de cancelación.";
        var provider = Provider(new FakeInvoiceClient
        {
            CancelResponse = new ApiResponse<CancelInvoiceResponse>
            {
                Succeeded = false,
                HttpStatusCode = 422,
                Message = "Sorry, it's not me, it's you.",
                Details = detail,
                Data = new CancelInvoiceResponse { Base64CancellationAcknowledgement = "ACUSE-RECHAZO" },
            },
        });

        var result = await provider.CancelAsync("invoice-1", "02", null);

        Assert.Equal(CancellationProviderStatus.Rejected, result.Status);
        Assert.Contains(detail, result.Message);
        Assert.Equal("ACUSE-RECHAZO", result.AcknowledgementBase64);
    }

    [Fact]
    public async Task A_400_is_a_validation_failure_that_does_not_claim_a_rejection()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            CancelResponse = new ApiResponse<CancelInvoiceResponse>
            {
                Succeeded = false,
                HttpStatusCode = 400,
                Message = "ReplacementUuid: el UUID no existe.",
                Details = "ReplacementUuid: el UUID no existe.",
            },
        });

        var result = await provider.CancelAsync("invoice-1", "01", "UUID-X");

        Assert.Equal(CancellationProviderStatus.Failed, result.Status);
        Assert.Contains("No se pudo cancelar la factura.", result.Message);
        Assert.Contains("ReplacementUuid: el UUID no existe.", result.Message);
        Assert.DoesNotContain("rechazó", result.Message);
    }

    [Fact]
    public async Task A_cancellation_without_response_is_not_reported_as_requested()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            CancelException = new HttpRequestException("La conexión se cortó."),
        });

        var result = await provider.CancelAsync("invoice-1", "02", null);

        Assert.Equal(CancellationProviderStatus.Failed, result.Status);
        Assert.Contains("no hubo respuesta", result.Message);
    }

    [Fact]
    public async Task GetStatus_maps_a_cancelled_invoice_and_keeps_the_cancelable_status()
    {
        var client = new FakeInvoiceClient
        {
            StatusResponse = new ApiResponse<InvoiceStatusResponse>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new InvoiceStatusResponse
                {
                    StatusCode = "S - Comprobante obtenido satisfactoriamente.",
                    Status = "Cancelado",
                    CancellationStatus = "Cancelado con aceptación",
                    CancelableStatus = "No cancelable",
                },
            },
        };
        var provider = Provider(client);

        var result = await provider.GetStatusAsync("invoice-1");

        Assert.True(result.IsSuccess);
        Assert.Equal("invoice-1", client.StatusRequest!.Id);
        Assert.Equal(SatInvoiceStatus.Cancelled, result.Value!.Status);
        Assert.Equal(SatCancellationStatus.CancelledWithAcceptance, result.Value.CancellationState);
        Assert.Equal("Cancelado con aceptación", result.Value.CancellationStatusText);
        Assert.Equal("No cancelable", result.Value.CancelableStatus);
    }

    [Fact]
    public async Task GetStatus_maps_a_rejected_request_and_a_vigente_invoice()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            StatusResponse = new ApiResponse<InvoiceStatusResponse>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new InvoiceStatusResponse
                {
                    Status = "Vigente",
                    CancellationStatus = "Solicitud rechazada",
                    CancelableStatus = "Cancelable con aceptación",
                },
            },
        });

        var result = await provider.GetStatusAsync("invoice-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(SatInvoiceStatus.Vigente, result.Value!.Status);
        Assert.Equal(SatCancellationStatus.Rejected, result.Value.CancellationState);
        Assert.Equal("Solicitud rechazada", result.Value.CancellationStatusText);
    }

    [Fact]
    public async Task GetStatus_maps_a_not_found_invoice_and_explains_the_delay()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            StatusResponse = new ApiResponse<InvoiceStatusResponse>
            {
                Succeeded = true,
                HttpStatusCode = 200,
                Data = new InvoiceStatusResponse
                {
                    StatusCode = "N - 602: Comprobante no encontrado.",
                    Status = "No Encontrado",
                },
            },
        });

        var result = await provider.GetStatusAsync("invoice-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(SatInvoiceStatus.NotFound, result.Value!.Status);
        Assert.Contains("puede tardar en aparecer", result.Value.Message);
    }

    [Fact]
    public async Task A_status_query_failure_is_explained_in_spanish()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            StatusResponse = Failure<InvoiceStatusResponse>(503, "Service Unavailable"),
        });

        var result = await provider.GetStatusAsync("invoice-1");

        Assert.False(result.IsSuccess);
        Assert.Contains("No se pudo consultar el estado", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task A_status_query_without_response_is_explained_in_spanish()
    {
        var provider = Provider(new FakeInvoiceClient
        {
            StatusException = new HttpRequestException("La conexión se cortó."),
        });

        var result = await provider.GetStatusAsync("invoice-1");

        Assert.False(result.IsSuccess);
        Assert.Contains("no hubo respuesta", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Missing_configuration_does_not_call_the_status_endpoint()
    {
        var client = new FakeInvoiceClient();
        var provider = new FiscalapiStampProvider(
            new FiscalapiOptions { Environment = "Test", ApiKey = string.Empty },
            client);

        var result = await provider.GetStatusAsync("invoice-1");

        Assert.False(result.IsSuccess);
        Assert.Contains("Falta configurar Fiscalapi", Assert.Single(result.Errors).Message);
        Assert.Null(client.StatusRequest);
    }

    [Fact]
    public void The_adapter_declares_email_and_status_capabilities()
    {
        var provider = Provider(new FakeInvoiceClient());

        Assert.True(provider.Capabilities.CanSendEmail);
        Assert.True(provider.Capabilities.CanQueryStatus);
    }

    private static FiscalapiStampProvider Provider(FakeInvoiceClient client) =>
        new(
            new FiscalapiOptions
            {
                Environment = "Test",
                ApiKey = "test-key",
                Tenant = "test-tenant",
                IssuerPersonId = "issuer-person-1",
            },
            client);

    private static Guid Key() => Guid.Parse("11111111-2222-4333-8444-555555555555");

    private static StampLookupCriteria Lookup() => new(
        EmisorRfc: "ABC120101AB1",
        ReceptorRfc: "XAXX010101000",
        Total: 116m,
        Concepts: [new StampRequestConcept("01010101", "H87", "Martillo", 2m, 100m, 0.16m, "Pieza")],
        From: new DateTime(2026, 12, 7, 10, 0, 0),
        To: new DateTime(2026, 12, 7, 12, 0, 0));

    private static StampRequest Request(decimal taxRate = 0.16m) => new(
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
        Concepts:
        [
            new StampRequestConcept("01010101", "H87", "Martillo", 2m, 100m, taxRate, "Pieza"),
        ],
        IssuedAt: new DateTime(2026, 12, 7, 12, 0, 0));

    private static PaymentStampRequest PaymentRequest() => new(
        EmisorRfc: "ABC120101AB1",
        EmisorLegalName: "Distribuidora del Norte, S.A. de C.V.",
        EmisorRegimenFiscal: "601",
        EmisorExpeditionPostalCode: "64000",
        EmisorSerie: "F",
        ReceptorRfc: "XAXX010101000",
        ReceptorLegalName: "Comercializadora del Valle, S.A. de C.V.",
        ReceptorPostalCode: "64000",
        ReceptorRegimenFiscal: "601",
        CurrencyCode: "MXN",
        Total: 116m,
        PaymentDate: new DateTime(2026, 12, 7, 11, 0, 0),
        FormaPago: FormaPagoCatalog.Transferencia,
        OperationNumber: "SPEI-123",
        IssuedAt: new DateTime(2026, 12, 7, 12, 0, 0),
        Documents:
        [
            new PaymentStampRequestDocument(
                InvoiceUuid: "UUID-FACTURA",
                InvoiceSeries: "F",
                InvoiceFolio: "F-1",
                CurrencyCode: "MXN",
                Partiality: 1,
                PreviousBalance: 116m,
                PaidAmount: 116m,
                RemainingBalance: 0m,
                TaxObjectCode: "02",
                TaxBase: 100m,
                TaxRate: 0.16m),
        ]);

    private static ApiResponse<Invoice> StampedResponse(string uuid, string folio, string id) => new()
    {
        Succeeded = true,
        HttpStatusCode = 201,
        Data = new Invoice { Id = id, Uuid = uuid, Number = folio },
    };

    private static ApiResponse<T> Failure<T>(int statusCode, string message) => new()
    {
        Succeeded = false,
        HttpStatusCode = statusCode,
        Message = message,
        Details = message,
    };

    private static ApiResponse<FileResponse> SuccessfulFile(string base64, string fileName) => new()
    {
        Succeeded = true,
        HttpStatusCode = 200,
        Data = new FileResponse { Base64File = base64, FileName = fileName },
    };

    private sealed class FakeInvoiceClient : IFiscalapiInvoiceClient
    {
        public Invoice? CreatedInvoice { get; private set; }

        public string? CreatedIdempotencyKey { get; private set; }

        public ApiResponse<Invoice> CreateResponse { get; set; } = new() { Succeeded = false };

        public Exception? CreateException { get; set; }

        public InvoiceListFilters? RequestedFilters { get; private set; }

        public ApiResponse<PagedList<Invoice>> ListResponse { get; set; } = new() { Succeeded = false };

        public string? RequestedXmlInvoiceId { get; private set; }

        public CreatePdfRequest? RequestedPdf { get; private set; }

        public ApiResponse<FileResponse> XmlResponse { get; set; } = new() { Succeeded = false };

        public ApiResponse<FileResponse> PdfResponse { get; set; } = new() { Succeeded = false };

        public SendInvoiceRequest? SentRequest { get; private set; }

        public ApiResponse<bool> SendResponse { get; set; } = new() { Succeeded = false };

        public Exception? SendException { get; set; }

        public CancelInvoiceRequest? CancelRequest { get; private set; }

        public ApiResponse<CancelInvoiceResponse> CancelResponse { get; set; } = new() { Succeeded = false };

        public Exception? CancelException { get; set; }

        public InvoiceStatusRequest? StatusRequest { get; private set; }

        public ApiResponse<InvoiceStatusResponse> StatusResponse { get; set; } = new() { Succeeded = false };

        public Exception? StatusException { get; set; }

        public Task<ApiResponse<Invoice>> CreateAsync(Invoice invoice, string idempotencyKey)
        {
            if (CreateException is not null)
            {
                throw CreateException;
            }

            CreatedInvoice = invoice;
            CreatedIdempotencyKey = idempotencyKey;
            return Task.FromResult(CreateResponse);
        }

        public Task<ApiResponse<PagedList<Invoice>>> GetListAsync(InvoiceListFilters filters)
        {
            RequestedFilters = filters;
            return Task.FromResult(ListResponse);
        }

        public Task<ApiResponse<FileResponse>> GetXmlAsync(string invoiceId)
        {
            RequestedXmlInvoiceId = invoiceId;
            return Task.FromResult(XmlResponse);
        }

        public Task<ApiResponse<FileResponse>> GetPdfAsync(CreatePdfRequest request)
        {
            RequestedPdf = request;
            return Task.FromResult(PdfResponse);
        }

        public Task<ApiResponse<bool>> SendAsync(SendInvoiceRequest request)
        {
            if (SendException is not null)
            {
                throw SendException;
            }

            SentRequest = request;
            return Task.FromResult(SendResponse);
        }

        public Task<ApiResponse<CancelInvoiceResponse>> CancelAsync(CancelInvoiceRequest request)
        {
            if (CancelException is not null)
            {
                throw CancelException;
            }

            CancelRequest = request;
            return Task.FromResult(CancelResponse);
        }

        public Task<ApiResponse<InvoiceStatusResponse>> GetStatusAsync(InvoiceStatusRequest request)
        {
            if (StatusException is not null)
            {
                throw StatusException;
            }

            StatusRequest = request;
            return Task.FromResult(StatusResponse);
        }
    }
}
