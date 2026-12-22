using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Tests.Cobranza;

public class PaymentTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 10, 0, 0);

    [Fact]
    public void Create_rejects_the_por_definir_form_and_requires_the_operation_number()
    {
        var cliente = CreateCliente();

        var porDefinir = Payment.Create(
            cliente,
            Now,
            FormaPagoCatalog.PorDefinir,
            MonedaCatalog.Mxn,
            116m,
            "OP-1",
            Now);
        var sinOperacion = Payment.Create(
            cliente,
            Now,
            FormaPagoCatalog.Transferencia,
            MonedaCatalog.Mxn,
            116m,
            " ",
            Now);

        Assert.False(porDefinir.IsSuccess);
        Assert.Contains(porDefinir.Errors, error => error.Field == nameof(Payment.FormaPago));
        Assert.False(sinOperacion.IsSuccess);
        Assert.Contains(sinOperacion.Errors, error => error.Field == nameof(Payment.OperationNumber));
    }

    [Fact]
    public void A_document_requires_a_ppd_invoice_of_the_same_cliente_and_currency()
    {
        var cliente = CreateCliente();
        var pue = Invoice(cliente, ppd: false, folio: "F-PUE");
        var usd = Invoice(cliente, moneda: "USD", folio: "F-USD");
        var payment = PaymentTotal(cliente, 116m);

        var wrongMethod = payment.AddDocument(pue, "F", 1, 116m, 116m, 0m, 100m);
        var wrongCurrency = payment.AddDocument(usd, "F", 1, 116m, 116m, 0m, 100m);

        Assert.False(wrongMethod.IsSuccess);
        Assert.Contains("no es PPD", Assert.Single(wrongMethod.Errors).Message);
        Assert.False(wrongCurrency.IsSuccess);
        Assert.Contains("compartir la moneda", Assert.Single(wrongCurrency.Errors).Message);
    }

    [Fact]
    public void A_document_validates_partiality_saldos_and_decimal_places()
    {
        var cliente = CreateCliente();
        var invoice = Invoice(cliente);
        var payment = PaymentTotal(cliente, 116m);

        var badPartiality = payment.AddDocument(invoice, "F", 0, 116m, 116m, 0m, 100m);
        var paidOverBalance = payment.AddDocument(invoice, "F", 1, 100m, 116m, 0m, 100m);
        var wrongRemaining = payment.AddDocument(invoice, "F", 1, 116m, 50m, 10m, 43.103448m);
        var wrongTaxBase = payment.AddDocument(invoice, "F", 1, 116m, 116m, 0m, 50m);
        var tooManyDecimals = payment.AddDocument(invoice, "F", 1, 116m, 50.1234567m, 65.8765433m, 43.103448m);

        Assert.False(badPartiality.IsSuccess);
        Assert.False(paidOverBalance.IsSuccess);
        Assert.False(wrongRemaining.IsSuccess);
        Assert.False(wrongTaxBase.IsSuccess);
        Assert.False(tooManyDecimals.IsSuccess);
        Assert.Contains("parcialidad", Assert.Single(badPartiality.Errors).Message);
        Assert.Contains(
            paidOverBalance.Errors,
            error => error.Message.Contains("mayor que su saldo anterior"));
        Assert.Contains("saldo anterior menos", Assert.Single(wrongRemaining.Errors).Message);
        Assert.Contains(
            wrongTaxBase.Errors,
            error => error.Message.Contains("no corresponde al importe pagado"));
        Assert.Contains(
            tooManyDecimals.Errors,
            error => error.Message.Contains("6 decimales"));
    }

    [Fact]
    public void The_status_moves_from_without_complement_to_with_complement_and_back()
    {
        var cliente = CreateCliente();
        var invoice = Invoice(cliente);
        var payment = PaymentTotal(cliente, 116m);
        payment.AddDocument(invoice, "F", 1, 116m, 116m, 0m, 100m);

        Assert.Equal(PaymentStatus.WithoutComplement, payment.Status);
        Assert.True(payment.CanEdit);

        payment.MarkComplementStamped("UUID-1", "CP-1", "provider-1", Now);
        Assert.Equal(PaymentStatus.WithComplement, payment.Status);
        Assert.False(payment.CanEdit);

        payment.ApplyComplementStatus(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.Cancelled,
                SatCancellationStatus.CancelledWithAcceptance,
                "Cancelado con aceptación",
                "No cancelable"),
            Now);
        Assert.Equal(PaymentStatus.ComplementCancelled, payment.Status);
        Assert.True(payment.CanEdit);

        payment.MarkComplementStamped("UUID-2", "CP-2", "provider-2", Now);
        Assert.Equal(PaymentStatus.WithComplement, payment.Status);
        Assert.Equal(2, payment.Complements.Count);
    }

    [Fact]
    public void The_stamp_blockers_report_the_paid_sum_the_rfc_and_the_invoice_saldo()
    {
        var cliente = CreateCliente();
        var invoice = Invoice(cliente);
        var payment = PaymentTotal(cliente, 200m);
        payment.AddDocument(invoice, "F", 1, 116m, 116m, 0m, 100m);

        var sumBlockers = payment.GetStampBlockers(cliente, [invoice], new PaymentLedger([]));
        Assert.Contains(sumBlockers, blocker => blocker.Message.Contains("no coincide con el total"));

        var other = CreateCliente(rfc: "ABC120101AB1");
        var rfcBlockers = payment.GetStampBlockers(other, [invoice], new PaymentLedger([]));
        Assert.Contains(rfcBlockers, blocker => blocker.Message.Contains("Primero sustituye la Factura"));

        var fullPayment = PaymentTotal(cliente, 116m);
        fullPayment.AddDocument(invoice, "F", 1, 116m, 116m, 0m, 100m);
        fullPayment.MarkComplementStamped("UUID-OTRO", "CP-OTRO", "p", Now);
        var ledger = new PaymentLedger([fullPayment]);
        var saldoBlockers = payment.GetStampBlockers(cliente, [invoice], ledger);
        Assert.Contains(saldoBlockers, blocker => blocker.Message.Contains("ya no tiene saldo insoluto"));
    }

    [Fact]
    public void The_ledger_counts_only_complements_that_are_still_active()
    {
        var cliente = CreateCliente();
        var invoice = Invoice(cliente, folio: "F-1");

        var active = PaymentTotal(cliente, 116m);
        active.AddDocument(invoice, "F", 1, 232m, 116m, 116m, 100m);
        active.MarkComplementStamped("UUID-ACTIVE", "CP-1", "p", Now);

        var cancelled = PaymentTotal(cliente, 58m);
        cancelled.AddDocument(invoice, "F", 1, 116m, 58m, 58m, 50m);
        cancelled.MarkComplementStamped("UUID-CANCELLED", "CP-2", "p", Now);
        cancelled.ApplyComplementStatus(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.Cancelled,
                SatCancellationStatus.CancelledWithoutAcceptance,
                "Cancelado sin aceptación",
                "No cancelable"),
            Now);

        var ledger = new PaymentLedger([active, cancelled]);

        Assert.Equal(116m, ledger.PaidAmount(invoice.Id));
        Assert.Equal(2, ledger.NextPartiality(invoice.Id));
        Assert.Equal(0m, ledger.RemainingBalance(invoice));
    }

    [Fact]
    public void A_document_rejects_an_invoice_that_mixes_tax_rates()
    {
        var cliente = CreateCliente();
        var draft = DraftInvoice.Create(Now);
        draft.SetCliente(cliente.Id, cliente.UsoCfdi);
        draft.SetMetodoPago(MetodoPagoCatalog.Ppd);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
        draft.AddConcept(new DraftConceptData("01010102", "H87", "Clavo", 1m, 100m, 0m));
        var invoice = IssuedInvoice.Create(
            draft,
            cliente,
            StampResult.Stamped(Guid.NewGuid().ToString(), "F-MIXTA", "provider-mixta"),
            Now).Value!;
        var payment = PaymentTotal(cliente, 216m);

        var result = payment.AddDocument(invoice, "F", 1, 216m, 216m, 0m, 0m);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Message.Contains("mezcla tasas de IVA"));
    }

    private static Payment PaymentTotal(Cliente cliente, decimal total) =>
        Payment.Create(
            cliente,
            Now,
            FormaPagoCatalog.Transferencia,
            MonedaCatalog.Mxn,
            total,
            "OP-1",
            Now).Value!;

    private static Cliente CreateCliente(string rfc = "XAXX010101000") =>
        Cliente.Create(new ClienteData(
            Rfc: rfc,
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: "cliente@example.com")).Value!;

    private static IssuedInvoice Invoice(
        Cliente cliente,
        string moneda = "MXN",
        bool ppd = true,
        string folio = "F-1")
    {
        var draft = DraftInvoice.Create(Now);
        draft.SetCliente(cliente.Id, cliente.UsoCfdi);
        if (ppd)
        {
            draft.SetMetodoPago(MetodoPagoCatalog.Ppd);
        }

        draft.SetMoneda(moneda);
        if (moneda != MonedaCatalog.Mxn)
        {
            draft.SetTipoCambio(1m);
        }

        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
        return IssuedInvoice.Create(
            draft,
            cliente,
            StampResult.Stamped(Guid.NewGuid().ToString(), folio, $"provider-{folio}"),
            Now).Value!;
    }
}
