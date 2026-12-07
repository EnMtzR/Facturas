using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Facturas.Web.Data;

/// <summary>
/// Permite generar migraciones sin arrancar la aplicación.
/// </summary>
public sealed class FacturasDbContextFactory : IDesignTimeDbContextFactory<FacturasDbContext>
{
    public FacturasDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FacturasDbContext>()
            .UseSqlite("Data Source=facturas.db")
            .Options;
        return new FacturasDbContext(options);
    }
}
