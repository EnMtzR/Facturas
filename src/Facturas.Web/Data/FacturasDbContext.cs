using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Configuracion;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;
using Facturas.Domain.Timbrado;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class FacturasDbContext(DbContextOptions<FacturasDbContext> options) : DbContext(options)
{
    public DbSet<Emisor> Emisores => Set<Emisor>();

    public DbSet<Factor> Factores => Set<Factor>();

    public DbSet<Cliente> Clientes => Set<Cliente>();

    public DbSet<Producto> Productos => Set<Producto>();

    public DbSet<DraftInvoiceRecord> DraftInvoices => Set<DraftInvoiceRecord>();

    public DbSet<DraftConceptRecord> DraftConcepts => Set<DraftConceptRecord>();

    public DbSet<StampAttemptRecord> StampAttempts => Set<StampAttemptRecord>();

    public DbSet<IssuedInvoice> IssuedInvoices => Set<IssuedInvoice>();

    public DbSet<PaymentRecord> Payments => Set<PaymentRecord>();

    public DbSet<PaymentDocumentRecord> PaymentDocuments => Set<PaymentDocumentRecord>();

    public DbSet<PaymentComplementRecord> PaymentComplements => Set<PaymentComplementRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var emisor = modelBuilder.Entity<Emisor>();
        emisor.ToTable("Emisores");
        emisor.HasKey(e => e.Id);
        emisor.Property(e => e.Rfc).HasMaxLength(Emisor.MaxRfcLength).IsRequired();
        emisor.Property(e => e.LegalName).HasMaxLength(Emisor.MaxLegalNameLength).IsRequired();
        emisor.Property(e => e.RegimenFiscal).HasMaxLength(3).IsRequired();
        emisor.Property(e => e.ExpeditionPostalCode).HasMaxLength(Emisor.PostalCodeLength).IsRequired();
        emisor.Property(e => e.Serie).HasMaxLength(Emisor.MaxSerieLength).IsRequired();

        var factor = modelBuilder.Entity<Factor>();
        factor.ToTable("Factores");
        factor.HasKey(f => f.Id);
        factor.Property(f => f.Value).HasPrecision(18, 6).IsRequired();

        var cliente = modelBuilder.Entity<Cliente>();
        cliente.ToTable("Clientes");
        cliente.HasKey(c => c.Id);
        cliente.Property(c => c.Rfc).HasMaxLength(Cliente.MaxRfcLength).IsRequired();
        cliente.Property(c => c.LegalName).HasMaxLength(Cliente.MaxLegalNameLength).IsRequired();
        cliente.Property(c => c.PostalCode).HasMaxLength(Cliente.PostalCodeLength).IsRequired();
        cliente.Property(c => c.RegimenFiscal).HasMaxLength(3).IsRequired();
        cliente.Property(c => c.UsoCfdi).HasMaxLength(4).IsRequired();
        cliente.Property(c => c.Email).HasMaxLength(Cliente.MaxEmailLength).IsRequired();

        var producto = modelBuilder.Entity<Producto>();
        producto.ToTable("Productos");
        producto.HasKey(p => p.Id);
        producto.HasIndex(p => p.Sku).IsUnique();
        producto.Property(p => p.Sku).HasMaxLength(Producto.MaxSkuLength).IsRequired();
        producto.Property(p => p.ProductSatKey).HasMaxLength(Producto.ProductSatKeyLength).IsRequired();
        producto.Property(p => p.UnitKey).HasMaxLength(Producto.MaxUnitKeyLength).IsRequired();
        producto.Property(p => p.Description).HasMaxLength(Producto.MaxDescriptionLength).IsRequired();
        producto.Property(p => p.Unit).HasMaxLength(Producto.MaxUnitLength).IsRequired();
        producto.Property(p => p.IsBlacklisted).IsRequired();

        var draft = modelBuilder.Entity<DraftInvoiceRecord>();
        draft.ToTable("BorradoresFactura");
        draft.HasKey(d => d.Id);
        draft.Property(d => d.CreatedAt).IsRequired();
        draft.Property(d => d.Origin).IsRequired();
        draft.Property(d => d.FactorValue).HasPrecision(18, 6);
        draft.Property(d => d.IsFactorApplied).IsRequired();
        draft.Property(d => d.IsStampUncertain).IsRequired();
        draft.Property(d => d.OriginCfdiUuid).HasMaxLength(36);
        draft.Property(d => d.UsoCfdi).HasMaxLength(4);
        draft.Property(d => d.FormaPago)
            .HasMaxLength(3)
            .IsRequired()
            .HasDefaultValue(FormaPagoCatalog.Efectivo);
        draft.Property(d => d.MetodoPago)
            .HasMaxLength(3)
            .IsRequired()
            .HasDefaultValue(MetodoPagoCatalog.Pue);
        draft.Property(d => d.Moneda)
            .HasMaxLength(3)
            .IsRequired()
            .HasDefaultValue(MonedaCatalog.Mxn);
        draft.Property(d => d.TipoCambio).HasPrecision(18, 6);
        draft.HasMany(d => d.Concepts)
            .WithOne()
            .HasForeignKey(concept => concept.DraftInvoiceRecordId)
            .OnDelete(DeleteBehavior.Cascade);

        var concept = modelBuilder.Entity<DraftConceptRecord>();
        concept.ToTable("ConceptosBorrador");
        concept.HasKey(c => c.Id);
        concept.Property(c => c.ProductSatKey).HasMaxLength(8).IsRequired();
        concept.Property(c => c.UnitKey).HasMaxLength(20).IsRequired();
        concept.Property(c => c.Description).HasMaxLength(DraftConcept.MaxDescriptionLength).IsRequired();
        concept.Property(c => c.Unit).HasMaxLength(DraftConcept.MaxUnitLength).IsRequired();
        concept.Property(c => c.Quantity).HasPrecision(18, 6);
        concept.Property(c => c.UnitValue).HasPrecision(18, 6);
        concept.Property(c => c.OriginalUnitValue).HasPrecision(18, 6);
        concept.Property(c => c.TaxRate).HasPrecision(5, 4);

        var attempt = modelBuilder.Entity<StampAttemptRecord>();
        attempt.ToTable("IntentosDeTimbrado");
        attempt.HasKey(a => a.Id);
        attempt.HasIndex(a => a.IdempotencyKey).IsUnique();
        // Solo puede haber un intento sin resolver por borrador: ni un doble clic ni una
        // carrera pueden abrir dos llaves para la misma factura.
        var unresolved = string.Join(
            ", ",
            StampAttempt.UnresolvedStatuses.Select(status => (int)status));
        attempt.HasIndex(a => a.DraftInvoiceRecordId)
            .IsUnique()
            .HasFilter($"\"Status\" IN ({unresolved})");
        // El mismo control para el Complemento de pago de un Pago.
        attempt.HasIndex(a => a.PaymentRecordId)
            .IsUnique()
            .HasFilter($"\"Status\" IN ({unresolved})");
        attempt.Property(a => a.ProviderName)
            .HasMaxLength(30)
            .IsRequired()
            .HasDefaultValue(StampProviderNames.Default);
        attempt.Property(a => a.CreatedAt).IsRequired();
        attempt.Property(a => a.RequestBody).IsRequired();
        attempt.Property(a => a.Status).IsRequired();
        attempt.Property(a => a.Uuid).HasMaxLength(36);
        attempt.Property(a => a.Series).HasMaxLength(Emisor.MaxSerieLength);
        attempt.Property(a => a.Folio).HasMaxLength(40);
        attempt.Property(a => a.ProviderInvoiceId).HasMaxLength(64);
        attempt.Property(a => a.Message).HasMaxLength(2000);
        attempt.HasOne<DraftInvoiceRecord>()
            .WithMany()
            .HasForeignKey(a => a.DraftInvoiceRecordId)
            .OnDelete(DeleteBehavior.SetNull);
        attempt.HasOne<PaymentRecord>()
            .WithMany()
            .HasForeignKey(a => a.PaymentRecordId)
            .OnDelete(DeleteBehavior.SetNull);

        var issued = modelBuilder.Entity<IssuedInvoice>();
        issued.ToTable("FacturasEmitidas");
        issued.HasKey(invoice => invoice.Id);
        issued.HasIndex(invoice => invoice.Uuid).IsUnique();
        issued.Property(invoice => invoice.Uuid).HasMaxLength(36).IsRequired();
        issued.Property(invoice => invoice.Folio).HasMaxLength(40).IsRequired();
        issued.Property(invoice => invoice.Series)
            .HasMaxLength(Emisor.MaxSerieLength)
            .IsRequired()
            .HasDefaultValue(string.Empty);
        issued.Property(invoice => invoice.ProviderInvoiceId).HasMaxLength(64).IsRequired();
        issued.Property(invoice => invoice.ProviderName)
            .HasMaxLength(30)
            .IsRequired()
            .HasDefaultValue(StampProviderNames.Default);
        issued.Property(invoice => invoice.EmisorRfc)
            .HasMaxLength(Emisor.MaxRfcLength)
            .IsRequired()
            .HasDefaultValue(string.Empty);
        issued.Property(invoice => invoice.XmlContent);
        issued.Property(invoice => invoice.PdfContent);
        issued.Property(invoice => invoice.IssuedAt).IsRequired();
        issued.Property(invoice => invoice.ClienteRfc).HasMaxLength(Cliente.MaxRfcLength).IsRequired();
        issued.Property(invoice => invoice.ClienteLegalName).HasMaxLength(Cliente.MaxLegalNameLength).IsRequired();
        issued.Property(invoice => invoice.UsoCfdi)
            .HasMaxLength(4)
            .IsRequired()
            .HasDefaultValue(string.Empty);
        issued.Property(invoice => invoice.FormaPago)
            .HasMaxLength(3)
            .IsRequired()
            .HasDefaultValue(FormaPagoCatalog.Efectivo);
        issued.Property(invoice => invoice.MetodoPago)
            .HasMaxLength(3)
            .IsRequired()
            .HasDefaultValue(MetodoPagoCatalog.Pue);
        issued.Property(invoice => invoice.Moneda)
            .HasMaxLength(3)
            .IsRequired()
            .HasDefaultValue(MonedaCatalog.Mxn);
        issued.Property(invoice => invoice.TipoCambio)
            .HasPrecision(18, 6)
            .IsRequired()
            .HasDefaultValue(1m);
        issued.Property(invoice => invoice.Subtotal).HasPrecision(18, 2);
        issued.Property(invoice => invoice.Taxes).HasPrecision(18, 2);
        issued.Property(invoice => invoice.Total).HasPrecision(18, 2);
        issued.Property(invoice => invoice.EmailStatus).IsRequired();
        issued.Property(invoice => invoice.EmailRecipient).HasMaxLength(Cliente.MaxEmailLength);
        issued.Property(invoice => invoice.EmailFailureReason).HasMaxLength(2000);
        issued.Property(invoice => invoice.OriginCfdiUuid).HasMaxLength(36);
        issued.Property(invoice => invoice.Status)
            .IsRequired()
            .HasDefaultValue(InvoiceStatus.Vigente);
        issued.Property(invoice => invoice.CancellationReason).HasMaxLength(2);
        issued.Property(invoice => invoice.ReplacementUuid).HasMaxLength(36);
        issued.Property(invoice => invoice.CancellationMessage).HasMaxLength(2000);
        issued.Property(invoice => invoice.CancelableStatus).HasMaxLength(40);
        issued.HasMany(invoice => invoice.Concepts)
            .WithOne()
            .HasForeignKey("IssuedInvoiceId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        issued.Navigation(invoice => invoice.Concepts)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        var issuedConcept = modelBuilder.Entity<IssuedConcept>();
        issuedConcept.ToTable("ConceptosFacturaEmitida");
        issuedConcept.HasKey(concept => concept.Id);
        issuedConcept.Ignore(concept => concept.Total);
        issuedConcept.Property(concept => concept.Position).IsRequired();
        issuedConcept.Property(concept => concept.ProductSatKey).HasMaxLength(8).IsRequired();
        issuedConcept.Property(concept => concept.UnitKey).HasMaxLength(20).IsRequired();
        issuedConcept.Property(concept => concept.Description).HasMaxLength(DraftConcept.MaxDescriptionLength).IsRequired();
        issuedConcept.Property(concept => concept.Unit).HasMaxLength(DraftConcept.MaxUnitLength).IsRequired();
        issuedConcept.Property(concept => concept.Quantity).HasPrecision(18, 6);
        issuedConcept.Property(concept => concept.UnitValue).HasPrecision(18, 6);
        issuedConcept.Property(concept => concept.TaxRate).HasPrecision(5, 4);
        issuedConcept.Property(concept => concept.Amount).HasPrecision(18, 2);
        issuedConcept.Property(concept => concept.Tax).HasPrecision(18, 2);

        var payment = modelBuilder.Entity<PaymentRecord>();
        payment.ToTable("Pagos");
        payment.HasKey(entity => entity.Id);
        payment.HasIndex(entity => entity.PaymentDate);
        payment.HasIndex(entity => entity.ClienteId);
        payment.Property(entity => entity.ClienteRfc).HasMaxLength(Cliente.MaxRfcLength).IsRequired();
        payment.Property(entity => entity.ClienteLegalName).HasMaxLength(Cliente.MaxLegalNameLength).IsRequired();
        payment.Property(entity => entity.PaymentDate).IsRequired();
        payment.Property(entity => entity.FormaPago).HasMaxLength(3).IsRequired();
        payment.Property(entity => entity.Moneda).HasMaxLength(3).IsRequired();
        payment.Property(entity => entity.Total).HasPrecision(18, 6);
        payment.Property(entity => entity.OperationNumber)
            .HasMaxLength(Payment.MaxOperationNumberLength)
            .IsRequired();
        payment.Property(entity => entity.IsStampUncertain).IsRequired();
        payment.Property(entity => entity.CreatedAt).IsRequired();
        payment.HasMany(entity => entity.Documents)
            .WithOne()
            .HasForeignKey(document => document.PaymentRecordId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        payment.HasMany(entity => entity.Complements)
            .WithOne()
            .HasForeignKey(complement => complement.PaymentRecordId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        var paymentDocument = modelBuilder.Entity<PaymentDocumentRecord>();
        paymentDocument.ToTable("DocumentosPago");
        paymentDocument.HasKey(document => document.Id);
        paymentDocument.HasIndex(document => document.IssuedInvoiceId);
        paymentDocument.Property(document => document.InvoiceUuid).HasMaxLength(36).IsRequired();
        paymentDocument.Property(document => document.InvoiceFolio).HasMaxLength(40).IsRequired();
        paymentDocument.Property(document => document.InvoiceSeries).HasMaxLength(Emisor.MaxSerieLength).IsRequired();
        paymentDocument.Property(document => document.InvoiceCurrency).HasMaxLength(3).IsRequired();
        paymentDocument.Property(document => document.Position).IsRequired();
        paymentDocument.Property(document => document.Partiality).IsRequired();
        paymentDocument.Property(document => document.PreviousBalance).HasPrecision(18, 6);
        paymentDocument.Property(document => document.PaidAmount).HasPrecision(18, 6);
        paymentDocument.Property(document => document.RemainingBalance).HasPrecision(18, 6);
        paymentDocument.Property(document => document.TaxBase).HasPrecision(18, 6);
        paymentDocument.Property(document => document.TaxRate).HasPrecision(18, 6);

        var complement = modelBuilder.Entity<PaymentComplementRecord>();
        complement.ToTable("ComplementosPago");
        complement.HasKey(entity => entity.Id);
        complement.HasIndex(entity => entity.Uuid).IsUnique();
        complement.Property(entity => entity.Uuid).HasMaxLength(36).IsRequired();
        complement.Property(entity => entity.Folio).HasMaxLength(40).IsRequired();
        complement.Property(entity => entity.ProviderInvoiceId).HasMaxLength(64).IsRequired();
        complement.Property(entity => entity.ProviderName)
            .HasMaxLength(30)
            .IsRequired()
            .HasDefaultValue(StampProviderNames.Default);
        complement.Property(entity => entity.EmisorRfc)
            .HasMaxLength(Emisor.MaxRfcLength)
            .IsRequired()
            .HasDefaultValue(string.Empty);
        complement.Property(entity => entity.ReceptorRfc)
            .HasMaxLength(Cliente.MaxRfcLength)
            .IsRequired()
            .HasDefaultValue(string.Empty);
        complement.Property(entity => entity.Total)
            .HasPrecision(18, 2)
            .IsRequired()
            .HasDefaultValue(0m);
        complement.Property(entity => entity.XmlContent);
        complement.Property(entity => entity.PdfContent);
        complement.Property(entity => entity.StampedAt).IsRequired();
        complement.Property(entity => entity.Status).IsRequired();
        complement.Property(entity => entity.CancellationReason).HasMaxLength(2);
        complement.Property(entity => entity.ReplacementUuid).HasMaxLength(36);
        complement.Property(entity => entity.CancellationMessage).HasMaxLength(2000);
        complement.Property(entity => entity.CancelableStatus).HasMaxLength(40);
        complement.Property(entity => entity.EmailStatus).IsRequired();
        complement.Property(entity => entity.EmailRecipient).HasMaxLength(Cliente.MaxEmailLength);
        complement.Property(entity => entity.EmailFailureReason).HasMaxLength(2000);
    }
}
