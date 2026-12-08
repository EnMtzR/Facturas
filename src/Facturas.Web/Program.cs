using Facturas.Domain.Clientes;
using Facturas.Domain.Configuracion;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;
using Facturas.Domain.Timbrado;
using Facturas.Web.Data;
using Facturas.Web.Facturacion;
using Facturas.Web.Timbrado;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Servicios de la aplicación.
builder.Services.AddControllersWithViews(options =>
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

var connectionString = builder.Configuration.GetConnectionString("Facturas")
    ?? $"Data Source={Path.Combine(builder.Environment.ContentRootPath, "facturas.db")}";
builder.Services.AddDbContext<FacturasDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<IEmisorRepository, EfEmisorRepository>();
builder.Services.AddScoped<IFactorRepository, EfFactorRepository>();
builder.Services.AddScoped<IClienteRepository, EfClienteRepository>();
builder.Services.AddScoped<IProductoRepository, EfProductoRepository>();
builder.Services.AddScoped<IDraftInvoiceRepository, EfDraftInvoiceRepository>();
builder.Services.AddScoped<IStampAttemptRepository, EfStampAttemptRepository>();
builder.Services.AddScoped<IIssuedInvoiceRepository, EfIssuedInvoiceRepository>();
builder.Services.AddScoped<InvoiceStamper>();
builder.Services.AddScoped<InvoiceEmailSender>();
builder.Services.AddScoped<CfdiImportService>();

// El Proveedor de timbrado se elige en configuración. El simulado es un doble explícito para
// pruebas y humo sin red; el valor por omisión es el adaptador real de Fiscalapi.
var fiscalapiOptions = builder.Configuration
    .GetSection(FiscalapiOptions.SectionName)
    .Get<FiscalapiOptions>() ?? new FiscalapiOptions();
builder.Services.AddSingleton(fiscalapiOptions);

var stampProvider = builder.Configuration[StampProviderNames.ConfigurationKey] ?? StampProviderNames.Fiscalapi;
if (string.Equals(stampProvider, StampProviderNames.Simulated, StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<IStampProvider, SimulatedStampProvider>();
}
else
{
    builder.Services.AddSingleton<IStampProvider>(services =>
        new FiscalapiStampProvider(services.GetRequiredService<FiscalapiOptions>()));
}

var app = builder.Build();

// La base se crea y migra sola en el primer arranque.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<FacturasDbContext>().Database.Migrate();
}

// Tubería de peticiones HTTP.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();

public partial class Program;
