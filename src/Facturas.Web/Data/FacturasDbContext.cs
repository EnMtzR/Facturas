using Facturas.Domain.Emisores;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Data;

public sealed class FacturasDbContext(DbContextOptions<FacturasDbContext> options) : DbContext(options)
{
    public DbSet<Emisor> Emisores => Set<Emisor>();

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
    }
}
