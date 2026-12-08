using Facturas.Domain.Clientes;
using Facturas.Domain.Configuracion;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;
using Facturas.Domain.Timbrado;
using Facturas.Web.Data;
using Facturas.Web.Facturacion;
using Facturas.Web.Hosting;
using Facturas.Web.Timbrado;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// La aplicación escucha solo en la interfaz local: nunca queda expuesta a la red.
var applicationUrl = FacturasHosting.ResolveUrl(builder.Configuration);
builder.WebHost.UseUrls(applicationUrl);

// Servicios de la aplicación.
builder.Services.AddControllersWithViews(options =>
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

// La base vive en una ruta conocida (%LOCALAPPDATA%\Facturas\facturas.db) salvo que
// la configuración de la máquina indique otra cadena de conexión.
var configuredConnectionString = builder.Configuration.GetConnectionString("Facturas");
var connectionString = string.IsNullOrWhiteSpace(configuredConnectionString)
    ? FacturasStorage.EnsureDatabaseLocation(builder.Configuration)
    : configuredConnectionString;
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

// El acceso directo del escritorio pasa --abrir-navegador: cuando el servidor ya
// está escuchando se abre la dirección local para que nadie tenga que teclearla.
var openBrowser = BrowserLauncher.IsRequested(args);
if (openBrowser)
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        try
        {
            BrowserLauncher.Open(applicationUrl);
        }
        catch (Exception)
        {
            // Abrir el navegador es una comodidad; si falla, la aplicación sigue en la dirección local.
        }
    });
}

try
{
    app.Run();
}
catch (IOException) when (openBrowser && FacturasHosting.IsListening(applicationUrl))
{
    // Ya hay una instancia de Facturas escuchando: el segundo doble clic solo abre el navegador.
    BrowserLauncher.Open(applicationUrl);
}

public partial class Program;
