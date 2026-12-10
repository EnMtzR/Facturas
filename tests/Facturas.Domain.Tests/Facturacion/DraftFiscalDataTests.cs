using System.Text.Json;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Tests.Facturacion;

public class DraftFiscalDataTests
{
    private static readonly DateTime CreatedAt = new(2026, 12, 10, 10, 0, 0);

    [Fact]
    public void A_new_draft_starts_with_the_default_fiscal_data()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        Assert.Equal("01", draft.FormaPago);
        Assert.Equal("PUE", draft.MetodoPago);
        Assert.Null(draft.UsoCfdi);
        Assert.Equal("MXN", draft.Moneda);
        Assert.Equal(1m, draft.TipoCambio);
    }

    [Fact]
    public void Assigning_a_client_seeds_only_the_uso_de_cfdi_and_keeps_the_operation_data()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetMetodoPago("PPD");
        draft.SetMoneda("USD");
        draft.SetTipoCambio(17.5m);

        var assigned = draft.SetCliente(7, "G03");

        Assert.True(assigned);
        Assert.Equal(7, draft.ClienteId);
        Assert.Equal("G03", draft.UsoCfdi);
        Assert.Equal("99", draft.FormaPago);
        Assert.Equal("PPD", draft.MetodoPago);
        Assert.Equal("USD", draft.Moneda);
        Assert.Equal(17.5m, draft.TipoCambio);
    }

    [Fact]
    public void Changing_the_client_seeds_the_uso_de_cfdi_again()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G03");
        draft.SetUsoCfdi("I08");

        draft.SetCliente(9, "D01");

        Assert.Equal("D01", draft.UsoCfdi);
    }

    [Fact]
    public void Seeding_the_uso_de_cfdi_never_overwrites_a_value_the_draft_already_has()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G03");
        draft.SetUsoCfdi("I08");

        var seeded = draft.SeedUsoCfdi("D01");

        Assert.False(seeded);
        Assert.Equal("I08", draft.UsoCfdi);
    }

    [Fact]
    public void Seeding_the_uso_de_cfdi_fills_a_draft_that_was_persisted_without_one()
    {
        var draft = DraftInvoice.Restore(
            1,
            clienteId: 7,
            CreatedAt,
            DraftOrigin.Manual,
            factorValue: null,
            isFactorApplied: false,
            isStampUncertain: false,
            concepts: []);

        var seeded = draft.SeedUsoCfdi("G03");

        Assert.True(seeded);
        Assert.Equal("G03", draft.UsoCfdi);
    }

    [Fact]
    public void Choosing_ppd_forces_the_payment_form_to_por_definir_and_going_back_to_pue_restores_efectivo()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetFormaPago("03");

        Assert.True(draft.SetMetodoPago("PPD").IsSuccess);
        Assert.Equal("99", draft.FormaPago);

        Assert.True(draft.SetMetodoPago("PUE").IsSuccess);
        Assert.Equal("01", draft.FormaPago);
    }

    [Fact]
    public void Ppd_does_not_accept_a_payment_form_other_than_por_definir()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetMetodoPago("PPD");

        var result = draft.SetFormaPago("03");

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(DraftInvoice.FormaPago), error.Field);
        Assert.Contains("99", error.Message);
        Assert.Equal("99", draft.FormaPago);
    }

    [Theory]
    [InlineData("PUE")]
    [InlineData("PPD")]
    [InlineData("01")]
    [InlineData("02")]
    [InlineData("03")]
    [InlineData("04")]
    [InlineData("05")]
    [InlineData("06")]
    [InlineData("08")]
    [InlineData("28")]
    [InlineData("29")]
    [InlineData("99")]
    [InlineData("MXN")]
    [InlineData("USD")]
    [InlineData("EUR")]
    public void The_new_catalogs_contain_their_documented_codes(string code)
    {
        Assert.True(
            MetodoPagoCatalog.Codes.Contains(code) ||
            FormaPagoCatalog.Codes.Contains(code) ||
            MonedaCatalog.Codes.Contains(code));
    }

    [Fact]
    public void Forma_pago_has_the_ten_documented_keys()
    {
        Assert.Equal(10, FormaPagoCatalog.All.Count);
        Assert.Equal("Por definir", FormaPagoCatalog.Describe("99").Split(" — ")[1]);
    }

    [Fact]
    public void The_catalogs_reject_an_unknown_code()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        Assert.Contains(nameof(DraftInvoice.FormaPago), draft.SetFormaPago("99X").Errors.Select(e => e.Field));
        Assert.Contains(nameof(DraftInvoice.MetodoPago), draft.SetMetodoPago("XYZ").Errors.Select(e => e.Field));
        Assert.Contains(nameof(DraftInvoice.Moneda), draft.SetMoneda("GBP").Errors.Select(e => e.Field));
        Assert.Contains(nameof(DraftInvoice.UsoCfdi), draft.SetUsoCfdi("ZZZ").Errors.Select(e => e.Field));
    }

    [Fact]
    public void A_currency_other_than_mxn_requires_a_positive_exchange_rate()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetMoneda("USD");

        Assert.Equal("USD", draft.Moneda);

        var zero = draft.SetTipoCambio(0m);
        var negative = draft.SetTipoCambio(-1m);

        Assert.False(zero.IsSuccess);
        Assert.False(negative.IsSuccess);
        Assert.Contains("mayor que cero", zero.Errors.Single().Message);

        Assert.True(draft.SetTipoCambio(17.456789m).IsSuccess);
        Assert.Equal(17.456789m, draft.TipoCambio);
    }

    [Fact]
    public void The_exchange_rate_accepts_at_most_six_decimals()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetMoneda("EUR");

        var result = draft.SetTipoCambio(17.1234567m);

        Assert.False(result.IsSuccess);
        Assert.Contains("6 decimales", result.Errors.Single().Message);
    }

    [Fact]
    public void Returning_to_mxn_sets_the_exchange_rate_to_one()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetMoneda("USD");
        draft.SetTipoCambio(17.5m);

        Assert.True(draft.SetMoneda("MXN").IsSuccess);

        Assert.Equal(1m, draft.TipoCambio);
    }

    [Fact]
    public void With_mxn_a_different_exchange_rate_is_rejected()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var result = draft.SetTipoCambio(17.5m);

        Assert.False(result.IsSuccess);
        Assert.Equal(nameof(DraftInvoice.TipoCambio), result.Errors.Single().Field);
        Assert.Equal(1m, draft.TipoCambio);
    }

    [Fact]
    public void A_draft_without_uso_de_cfdi_cannot_be_stamped()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G03");
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        var restored = DraftInvoice.Restore(
            draft.Id,
            clienteId: 7,
            CreatedAt,
            DraftOrigin.Manual,
            factorValue: null,
            isFactorApplied: false,
            isStampUncertain: false,
            concepts: []);
        restored.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        var blocker = Assert.Single(restored.GetStampBlockers());
        Assert.Equal(nameof(DraftInvoice.UsoCfdi), blocker.Field);
        Assert.Contains("Uso de CFDI", blocker.Message);
    }

    [Fact]
    public void A_draft_with_a_foreign_currency_needs_a_valid_exchange_rate_to_be_stamped()
    {
        var draft = DraftInvoice.Restore(
            1,
            clienteId: 7,
            CreatedAt,
            DraftOrigin.Manual,
            factorValue: null,
            isFactorApplied: false,
            isStampUncertain: false,
            concepts: [],
            usoCfdi: "G03",
            formaPago: "01",
            metodoPago: "PUE",
            moneda: "USD",
            tipoCambio: 0m);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        var blocker = Assert.Single(draft.GetStampBlockers());
        Assert.Equal(nameof(DraftInvoice.TipoCambio), blocker.Field);
        Assert.Contains("tipo de cambio", blocker.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Restoring_persisted_fiscal_data_keeps_it()
    {
        var draft = DraftInvoice.Restore(
            1,
            clienteId: 7,
            CreatedAt,
            DraftOrigin.Manual,
            factorValue: null,
            isFactorApplied: false,
            isStampUncertain: false,
            concepts: [],
            usoCfdi: "I08",
            formaPago: "99",
            metodoPago: "PPD",
            moneda: "EUR",
            tipoCambio: 19.5m);

        Assert.Equal("I08", draft.UsoCfdi);
        Assert.Equal("99", draft.FormaPago);
        Assert.Equal("PPD", draft.MetodoPago);
        Assert.Equal("EUR", draft.Moneda);
        Assert.Equal(19.5m, draft.TipoCambio);
    }

    [Fact]
    public void An_uncertain_draft_cannot_change_its_fiscal_data()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G03");
        draft.MarkStampUncertain();

        Assert.False(draft.SetMetodoPago("PPD").IsSuccess);
        Assert.False(draft.SetFormaPago("02").IsSuccess);
        Assert.False(draft.SetUsoCfdi("I08").IsSuccess);
        Assert.False(draft.SetMoneda("USD").IsSuccess);
        Assert.False(draft.SetTipoCambio(17.5m).IsSuccess);
    }

    public static TheoryData<string> OldStampRequestBody => new()
    {
        """
        {
          "emisorRfc": "ABC120101AB1",
          "emisorLegalName": "Distribuidora del Norte, S.A. de C.V.",
          "emisorRegimenFiscal": "601",
          "emisorExpeditionPostalCode": "64000",
          "emisorSerie": "F",
          "receptorRfc": "XAXX010101000",
          "receptorLegalName": "Comercializadora del Valle, S.A. de C.V.",
          "receptorPostalCode": "64000",
          "receptorRegimenFiscal": "601",
          "usoCfdi": "G03",
          "subtotal": 100,
          "taxes": 16,
          "total": 116,
          "concepts": [
            { "productSatKey": "01010101", "unitKey": "H87", "description": "Martillo", "quantity": 1, "unitValue": 100, "taxRate": 0.16, "unit": "Pieza" }
          ],
          "issuedAt": "2026-12-07T12:00:00"
        }
        """,
    };

    [Theory]
    [MemberData(nameof(OldStampRequestBody))]
    public void An_old_stamp_request_body_deserializes_with_the_default_fiscal_values(string body)
    {
        var request = JsonSerializer.Deserialize<StampRequest>(
            body,
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        Assert.Equal("01", request.PaymentFormCode);
        Assert.Equal("PUE", request.PaymentMethodCode);
        Assert.Equal("MXN", request.CurrencyCode);
        Assert.Equal(1m, request.ExchangeRate);
        Assert.Equal("G03", request.CfdiUseCode);
    }

    [Theory]
    [MemberData(nameof(OldStampRequestBody))]
    public void A_request_serialized_again_uses_the_new_field_names(string body)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var request = JsonSerializer.Deserialize<StampRequest>(body, options)!;

        var json = JsonSerializer.Serialize(request, options);

        Assert.Contains("\"cfdiUseCode\":\"G03\"", json);
        Assert.DoesNotContain("\"usoCfdi\"", json);
        Assert.Contains("\"paymentFormCode\":\"01\"", json);
        Assert.Contains("\"paymentMethodCode\":\"PUE\"", json);
        Assert.Contains("\"currencyCode\":\"MXN\"", json);
        Assert.Contains("\"exchangeRate\":1", json);
    }
}
