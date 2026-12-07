using Facturas.Domain.Clientes;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class FacturasDbContext(DbContextOptions<FacturasDbContext> options) : DbContext(options)
{
    public DbSet<Emisor> Emisores => Set<Emisor>();

    public DbSet<Cliente> Clientes => Set<Cliente>();

    public DbSet<DraftInvoiceRecord> DraftInvoices => Set<DraftInvoiceRecord>();

    public DbSet<DraftLineRecord> DraftLines => Set<DraftLineRecord>();

    public DbSet<IssuedInvoice> IssuedInvoices => Set<IssuedInvoice>();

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

        var cliente = modelBuilder.Entity<Cliente>();
        cliente.ToTable("Clientes");
        cliente.HasKey(c => c.Id);
        cliente.Property(c => c.Rfc).HasMaxLength(Cliente.MaxRfcLength).IsRequired();
        cliente.Property(c => c.LegalName).HasMaxLength(Cliente.MaxLegalNameLength).IsRequired();
        cliente.Property(c => c.PostalCode).HasMaxLength(Cliente.PostalCodeLength).IsRequired();
        cliente.Property(c => c.RegimenFiscal).HasMaxLength(3).IsRequired();
        cliente.Property(c => c.UsoCfdi).HasMaxLength(4).IsRequired();
        cliente.Property(c => c.Email).HasMaxLength(Cliente.MaxEmailLength).IsRequired();

        var draft = modelBuilder.Entity<DraftInvoiceRecord>();
        draft.ToTable("BorradoresFactura");
        draft.HasKey(d => d.Id);
        draft.Property(d => d.CreatedAt).IsRequired();
        draft.HasMany(d => d.Lines)
            .WithOne()
            .HasForeignKey(line => line.DraftInvoiceRecordId)
            .OnDelete(DeleteBehavior.Cascade);

        var draftLine = modelBuilder.Entity<DraftLineRecord>();
        draftLine.ToTable("ConceptosBorrador");
        draftLine.HasKey(line => line.Id);
        draftLine.Property(line => line.ProductSatKey).HasMaxLength(8).IsRequired();
        draftLine.Property(line => line.UnitKey).HasMaxLength(20).IsRequired();
        draftLine.Property(line => line.Description).HasMaxLength(DraftLine.MaxDescriptionLength).IsRequired();
        draftLine.Property(line => line.Quantity).HasPrecision(18, 6);
        draftLine.Property(line => line.UnitValue).HasPrecision(18, 6);
        draftLine.Property(line => line.TaxRate).HasPrecision(5, 4);

        var issued = modelBuilder.Entity<IssuedInvoice>();
        issued.ToTable("FacturasEmitidas");
        issued.HasKey(invoice => invoice.Id);
        issued.HasIndex(invoice => invoice.Uuid).IsUnique();
        issued.Property(invoice => invoice.Uuid).HasMaxLength(36).IsRequired();
        issued.Property(invoice => invoice.Folio).HasMaxLength(40).IsRequired();
        issued.Property(invoice => invoice.IssuedAt).IsRequired();
        issued.Property(invoice => invoice.ClienteRfc).HasMaxLength(Cliente.MaxRfcLength).IsRequired();
        issued.Property(invoice => invoice.ClienteLegalName).HasMaxLength(Cliente.MaxLegalNameLength).IsRequired();
        issued.Property(invoice => invoice.Subtotal).HasPrecision(18, 2);
        issued.Property(invoice => invoice.Taxes).HasPrecision(18, 2);
        issued.Property(invoice => invoice.Total).HasPrecision(18, 2);
    }
}
