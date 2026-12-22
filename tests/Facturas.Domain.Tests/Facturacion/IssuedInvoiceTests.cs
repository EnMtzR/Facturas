using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Tests.Facturacion;

public class IssuedInvoiceTests
{
    private static readonly DateTime CreatedAt = new(2026, 12, 6, 10, 0, 0);
    private static readonly DateTime IssuedAt = new(2026, 12, 6, 11, 0, 0);

    [Fact]
    public void Create_takes_uuid_folio_client_and_totals_from_the_stamped_draft()
    {
        var draft = StampableDraft();
        var cliente = ValidCliente();
        var stamp = StampResult.Stamped("9F1C1B2A-1111-4A4A-8B8B-1234567890AB", "F-000123", "invoice-1");

        var result = IssuedInvoice.Create(draft, cliente, stamp, IssuedAt);

        Assert.True(result.IsSuccess);
        var invoice = result.Value!;
        Assert.Equal("9F1C1B2A-1111-4A4A-8B8B-1234567890AB", invoice.Uuid);
        Assert.Equal("F-000123", invoice.Folio);
        Assert.Equal("invoice-1", invoice.ProviderInvoiceId);
        Assert.Equal(IssuedAt, invoice.IssuedAt);
        Assert.Equal("Comercializadora del Valle, S.A. de C.V.", invoice.ClienteLegalName);
        Assert.Equal("XAXX010101000", invoice.ClienteRfc);
        Assert.Equal(100m, invoice.Subtotal);
        Assert.Equal(16m, invoice.Taxes);
        Assert.Equal(116m, invoice.Total);
        Assert.Equal(InvoiceStatus.Vigente, invoice.Status);
        Assert.True(invoice.CanBeCancelled);
    }

    [Fact]
    public void Create_keeps_the_emitter_series_with_which_the_invoice_was_stamped()
    {
        var result = IssuedInvoice.Create(
            StampableDraft(),
            ValidCliente(),
            StampResult.Stamped("UUID-1", "F-1"),
            IssuedAt,
            series: "F");

        Assert.True(result.IsSuccess);
        Assert.Equal("F", result.Value!.Series);
    }

    [Fact]
    public void Create_leaves_the_provider_invoice_id_empty_when_the_provider_does_not_return_one()
    {
        var result = IssuedInvoice.Create(
            StampableDraft(),
            ValidCliente(),
            StampResult.Stamped("UUID-1", "F-1"),
            IssuedAt);

        Assert.True(result.IsSuccess);
        Assert.Equal(string.Empty, result.Value!.ProviderInvoiceId);
    }

    [Fact]
    public void Create_rejects_a_rejected_stamp()
    {
        var result = IssuedInvoice.Create(
            StampableDraft(),
            ValidCliente(),
            StampResult.Rejected("El RFC del receptor no es válido."),
            IssuedAt);

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal("Timbrado", error.Field);
        Assert.Equal("El timbrado no fue exitoso.", error.Message);
    }

    [Fact]
    public void Create_rejects_a_draft_without_client_even_if_the_stamp_succeeded()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        var result = IssuedInvoice.Create(
            draft,
            ValidCliente(),
            StampResult.Stamped("UUID-1", "F-1"),
            IssuedAt);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, e => e.Field == nameof(DraftInvoice.ClienteId));
    }

    [Fact]
    public void Create_copies_the_five_fiscal_data_values_from_the_draft()
    {
        var draft = StampableDraft();
        draft.SetMetodoPago("PPD");
        draft.SetMoneda("USD");
        draft.SetTipoCambio(17.5m);

        var result = IssuedInvoice.Create(
            draft,
            ValidCliente(),
            StampResult.Stamped("UUID-1", "F-1"),
            IssuedAt);

        Assert.True(result.IsSuccess);
        var invoice = result.Value!;
        Assert.Equal("99", invoice.FormaPago);
        Assert.Equal("PPD", invoice.MetodoPago);
        Assert.Equal("G03", invoice.UsoCfdi);
        Assert.Equal("USD", invoice.Moneda);
        Assert.Equal(17.5m, invoice.TipoCambio);
    }

    [Fact]
    public void Create_rejects_a_draft_without_concepts_even_if_the_stamp_succeeded()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G03");

        var result = IssuedInvoice.Create(
            draft,
            ValidCliente(),
            StampResult.Stamped("UUID-1", "F-1"),
            IssuedAt);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, e => e.Field == nameof(DraftInvoice.Concepts));
    }

    private static DraftInvoice StampableDraft()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G03");
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
        return draft;
    }

    private static Cliente ValidCliente() =>
        Cliente.Create(new ClienteData(
            Rfc: "XAXX010101000",
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: "cliente@example.com")).Value!;
}
