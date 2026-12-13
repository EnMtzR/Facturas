using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Tests.Facturacion;

public class InvoiceHistoryTests
{
    private static readonly DateTime IssuedAt = new(2026, 12, 6, 11, 0, 0);

    [Fact]
    public void Filter_by_date_range_includes_both_ends_and_excludes_everything_outside()
    {
        var entries = new[]
        {
            Entry(id: 1, date: new DateTime(2026, 11, 30, 18, 0, 0)),
            Entry(id: 2, date: new DateTime(2026, 12, 1, 8, 30, 0)),
            Entry(id: 3, date: new DateTime(2026, 12, 7, 23, 59, 0)),
            Entry(id: 4, date: new DateTime(2026, 12, 8, 0, 0, 0)),
        };

        var filtered = new InvoiceHistoryFilter(
                From: new DateTime(2026, 12, 1),
                To: new DateTime(2026, 12, 7),
                ClienteId: null)
            .Apply(entries);

        Assert.Equal([3, 2], filtered.Select(entry => entry.Id));
    }

    [Fact]
    public void Filter_by_cliente_keeps_only_that_cliente()
    {
        var entries = new[]
        {
            Entry(id: 1, clienteId: 7),
            Entry(id: 2, clienteId: 9),
            Entry(id: 3, clienteId: 7),
        };

        var filtered = new InvoiceHistoryFilter(From: null, To: null, ClienteId: 7).Apply(entries);

        Assert.Equal([3, 1], filtered.Select(entry => entry.Id));
    }

    [Fact]
    public void Filter_combines_the_date_range_and_the_cliente()
    {
        var entries = new[]
        {
            Entry(id: 1, date: new DateTime(2026, 12, 1), clienteId: 7),
            Entry(id: 2, date: new DateTime(2026, 12, 5), clienteId: 9),
            Entry(id: 3, date: new DateTime(2026, 12, 10), clienteId: 7),
        };

        var filtered = new InvoiceHistoryFilter(
                From: null,
                To: new DateTime(2026, 12, 5),
                ClienteId: 7)
            .Apply(entries);

        Assert.Equal([1], filtered.Select(entry => entry.Id));
    }

    [Fact]
    public void Without_filters_the_entries_are_listed_newest_first()
    {
        var entries = new[]
        {
            Entry(id: 1, date: new DateTime(2026, 12, 1)),
            Entry(id: 2, date: new DateTime(2026, 12, 7)),
            Entry(id: 3, date: new DateTime(2026, 12, 3)),
        };

        var filtered = InvoiceHistoryFilter.None.Apply(entries);

        Assert.Equal([2, 3, 1], filtered.Select(entry => entry.Id));
    }

    [Fact]
    public void An_uncertain_entry_uses_the_stamp_attempt_date_when_it_exists()
    {
        var draft = DraftInvoice.Create(new DateTime(2026, 12, 6, 9, 0, 0), DraftOrigin.Cfdi);
        var attemptDate = new DateTime(2026, 12, 4, 15, 30, 0);

        var entry = InvoiceHistoryEntry.FromUncertain(draft, ValidCliente(), attemptDate);

        Assert.Equal(attemptDate, entry.Date);
    }

    [Fact]
    public void An_uncertain_entry_has_no_folio_and_cannot_be_downloaded()
    {
        var draft = DraftInvoice.Create(new DateTime(2026, 12, 6, 9, 0, 0), DraftOrigin.Cfdi);
        draft.SetCliente(7, "G03");
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        var entry = InvoiceHistoryEntry.FromUncertain(draft, ValidCliente());

        Assert.Equal(InvoiceHistoryStatus.Uncertain, entry.Status);
        Assert.Equal("En duda", entry.StatusLabel);
        Assert.Equal(string.Empty, entry.Folio);
        Assert.Equal(116m, entry.Total);
        Assert.Equal("Comercializadora del Valle, S.A. de C.V.", entry.ClienteName);
        Assert.False(entry.CanDownload);
    }

    [Fact]
    public void An_issued_entry_exposes_its_folio_and_its_origin_cfdi_uuid()
    {
        var entry = InvoiceHistoryEntry.FromIssued(IssuedInvoiceWithOrigin());

        Assert.Equal(InvoiceHistoryStatus.Issued, entry.Status);
        Assert.Equal("Timbrada", entry.StatusLabel);
        Assert.Equal("F-000123", entry.Folio);
        Assert.True(entry.CanDownload);
        Assert.Equal("ORIGIN-UUID-1", entry.OriginCfdiUuid);
        Assert.Equal("MXN", entry.Moneda);
    }

    [Fact]
    public void An_uncertain_entry_exposes_the_currency_of_the_draft()
    {
        var draft = DraftInvoice.Create(new DateTime(2026, 12, 6, 9, 0, 0), DraftOrigin.Cfdi);
        draft.SetCliente(7, "G03");
        draft.SetMoneda("USD");
        draft.SetTipoCambio(17.5m);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        var entry = InvoiceHistoryEntry.FromUncertain(draft, ValidCliente());

        Assert.Equal("USD", entry.Moneda);
    }

    [Fact]
    public void An_issued_entry_copies_the_currency_of_the_invoice()
    {
        var invoice = IssuedInvoiceWithOrigin();
        var behavior = invoice;

        var entry = InvoiceHistoryEntry.FromIssued(behavior);

        Assert.Equal(behavior.Moneda, entry.Moneda);
    }

    [Fact]
    public void A_payment_complement_is_a_typed_entry_and_the_filter_separates_it_from_invoices()
    {
        var cliente = ValidCliente();
        var draft = DraftInvoice.Create(IssuedAt);
        draft.SetCliente(cliente.Id, cliente.UsoCfdi);
        draft.SetMetodoPago(MetodoPagoCatalog.Ppd);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
        var invoice = IssuedInvoice.Create(
            draft,
            cliente,
            StampResult.Stamped("UUID-FACTURA", "F-1", "provider-f1"),
            IssuedAt).Value!;

        var payment = Payment.Create(
            cliente,
            IssuedAt,
            FormaPagoCatalog.Transferencia,
            MonedaCatalog.Mxn,
            116m,
            "OP-1",
            IssuedAt).Value!;
        payment.AddDocument(invoice, "F", 1, 116m, 116m, 0m, 100m);
        payment.MarkComplementStamped("UUID-COMPLEMENTO", "CP-1", "provider-cp1", IssuedAt);

        var entries = InvoiceHistoryEntry.FromPayment(payment);

        var entry = Assert.Single(entries);
        Assert.Equal(InvoiceHistoryDocumentType.PaymentComplement, entry.DocumentType);
        Assert.Equal("Complemento de pago", entry.TypeLabel);
        Assert.Equal("Timbrada", entry.StatusLabel);
        Assert.Equal(116m, entry.Total);
        Assert.Equal("MXN", entry.Moneda);
        Assert.Equal(payment.Id, entry.PaymentId);
        Assert.True(entry.CanDownload);
        Assert.True(entry.CanCancel);

        Assert.DoesNotContain(
            new InvoiceHistoryFilter(null, null, null, InvoiceHistoryDocumentFilter.Invoices).Apply(entries),
            candidate => candidate.IsPaymentComplement);
        Assert.Single(
            new InvoiceHistoryFilter(null, null, null, InvoiceHistoryDocumentFilter.Complements).Apply(entries));
    }

    private static IssuedInvoice IssuedInvoiceWithOrigin()
    {
        var draft = DraftInvoice.Create(
            IssuedAt,
            DraftOrigin.Cfdi,
            factorValue: null,
            originCfdiUuid: "ORIGIN-UUID-1");
        draft.SetCliente(7, "G03");
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        return IssuedInvoice.Create(
            draft,
            ValidCliente(),
            StampResult.Stamped("UUID-1", "F-000123", "provider-1"),
            IssuedAt).Value!;
    }

    private static Cliente ValidCliente() =>
        Cliente.Create(new ClienteData(
            Rfc: "XAXX010101000",
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: "cliente@example.com")).Value!;

    private static InvoiceHistoryEntry Entry(int id, DateTime? date = null, int? clienteId = null) =>
        new(
            Id: id,
            Status: InvoiceHistoryStatus.Issued,
            Date: date ?? IssuedAt,
            Folio: $"F-{id}",
            ClienteId: clienteId,
            ClienteName: "Cliente",
            ClienteRfc: "XAXX010101000",
            Total: 100m,
            Moneda: "MXN",
            OriginCfdiUuid: null,
            CanDownload: true);
}
