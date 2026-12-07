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
        emisor.Property(e => e.Rfc).HasMaxLength(13).IsRequired();
        emisor.Property(e => e.RazonSocial).HasMaxLength(254).IsRequired();
        emisor.Property(e => e.RegimenFiscal).HasMaxLength(3).IsRequired();
        emisor.Property(e => e.CodigoPostalExpedicion).HasMaxLength(5).IsRequired();
        emisor.Property(e => e.Serie).HasMaxLength(25).IsRequired();
    }
}
