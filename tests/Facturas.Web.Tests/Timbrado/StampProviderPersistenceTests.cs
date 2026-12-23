using System.Text;
using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;
using Facturas.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Timbrado;

public class StampProviderPersistenceTests
{
    [Fact]
    public async Task Provider_rfc_and_xml_pdf_blobs_survive_in_sqlite_for_invoice_and_complement()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"facturas-proveedor-{Guid.NewGuid():N}.db");
        try
        {
            var issuedAt = new DateTime(2026, 12, 7, 12, 0, 0);
            Cliente cliente;
            int invoiceId;
            int paymentId;
            await using (var factory = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false))
            {
                cliente = Cliente.Create(new ClienteData(
                    Rfc: "XAXX010101000",
                    LegalName: "Comercializadora del Valle, S.A. de C.V.",
                    PostalCode: "64000",
                    RegimenFiscal: "601",
                    UsoCfdi: "G03",
                    Email: "cliente@example.com")).Value!;
                using var scope = factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<FacturasDbContext>();
                db.Clientes.Add(cliente);
                await db.SaveChangesAsync();

                var draft = DraftInvoice.Create(issuedAt);
                draft.SetCliente(cliente.Id, cliente.UsoCfdi);
                draft.SetMetodoPago(MetodoPagoCatalog.Ppd);
                draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
                var xml = Encoding.UTF8.GetBytes("<cfdi:Comprobante />");
                var pdf = Encoding.ASCII.GetBytes("%PDF-1.4");
                var invoice = IssuedInvoice.Create(
                    draft,
                    cliente,
                    StampResult.Stamped(
                        "UUID-FD",
                        "1001",
                        "UUID-FD",
                        "A",
                        new StampFile(xml, "UUID-FD.xml", "application/xml"),
                        new StampFile(pdf, "UUID-FD.pdf", "application/pdf")),
                    issuedAt,
                    series: "A",
                    providerName: "Facturadigital",
                    emisorRfc: "ABC120101AB1").Value!;
                db.IssuedInvoices.Add(invoice);
                await db.SaveChangesAsync();
                invoiceId = invoice.Id;

                var payment = Payment.Create(
                    cliente,
                    issuedAt,
                    FormaPagoCatalog.Transferencia,
                    MonedaCatalog.Mxn,
                    116m,
                    "SPEI-1",
                    issuedAt).Value!;
                payment.AddDocument(invoice, "A", 1, 116m, 116m, 0m, 100m);
                payment.MarkComplementStamped(
                    "UUID-CP",
                    "318",
                    "UUID-CP",
                    issuedAt,
                    "Facturadigital",
                    "ABC120101AB1",
                    cliente.Rfc,
                    xml,
                    pdf);
                paymentId = await scope.ServiceProvider.GetRequiredService<IPaymentRepository>().AddAsync(payment);
            }

            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

            await using (var factory = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false))
            {
                using var scope = factory.Services.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IIssuedInvoiceRepository>();
                var invoice = await repository.GetAsync(invoiceId);
                Assert.NotNull(invoice);
                Assert.Equal("Facturadigital", invoice!.ProviderName);
                Assert.Equal("ABC120101AB1", invoice.EmisorRfc);
                Assert.Equal(Encoding.UTF8.GetBytes("<cfdi:Comprobante />"), invoice.XmlContent);
                Assert.Equal(Encoding.ASCII.GetBytes("%PDF-1.4"), invoice.PdfContent);

                var payment = await scope.ServiceProvider.GetRequiredService<IPaymentRepository>().GetAsync(paymentId);
                var complement = payment!.ActiveComplement!;
                Assert.Equal("Facturadigital", complement.ProviderName);
                Assert.Equal("ABC120101AB1", complement.EmisorRfc);
                Assert.Equal("XAXX010101000", complement.ReceptorRfc);
                Assert.Equal(0m, complement.Total);
                Assert.Equal(Encoding.UTF8.GetBytes("<cfdi:Comprobante />"), complement.XmlContent);
                Assert.Equal(Encoding.ASCII.GetBytes("%PDF-1.4"), complement.PdfContent);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var path in new[] { databasePath, $"{databasePath}-shm", $"{databasePath}-wal" })
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }
    }
}
