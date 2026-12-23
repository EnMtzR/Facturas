using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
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

// El acceso directo pasa --abrir-navegador. Si Facturas ya está corriendo, este
// segundo doble clic solo abre el navegador, antes de tocar la base de datos.
var openBrowser = BrowserLauncher.IsRequested(args);
SingleInstanceLock? singleInstance = null;
if (openBrowser)
{
    if (FacturasHosting.IsFacturasRunning(applicationUrl))
    {
        BrowserLauncher.Open(applicationUrl);
        return;
    }

    // Cerrojo contra dos dobles clics rápidos: solo la primera instancia migra y arranca.
    singleInstance = SingleInstanceLock.TryAcquire();
    if (singleInstance is null)
    {
        if (FacturasHosting.WaitUntilRunning(applicationUrl, TimeSpan.FromSeconds(15)))
        {
            BrowserLauncher.Open(applicationUrl);
        }
        else
        {
            BrowserLauncher.ShowStartupError(applicationUrl);
        }

        return;
    }
}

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
builder.Services.AddScoped<IPaymentRepository, EfPaymentRepository>();
builder.Services.AddScoped<InvoiceStamper>();
builder.Services.AddScoped<PaymentStamper>();
builder.Services.AddScoped<InvoiceEmailSender>();
builder.Services.AddScoped<InvoiceCanceller>();
builder.Services.AddScoped<CfdiImportService>();

// Los Proveedores de timbrado disponibles se registran todos; el enrutador decide cuál atiende
// los documentos nuevos (Timbrado:Provider) y cuál guardó cada documento para las operaciones
// posteriores. El simulado es un doble explícito para pruebas y humo sin red; el valor por
// omisión es Fiscalapi.
var fiscalapiOptions = builder.Configuration
    .GetSection(FiscalapiOptions.SectionName)
    .Get<FiscalapiOptions>() ?? new FiscalapiOptions();
builder.Services.AddSingleton(fiscalapiOptions);

var facturadigitalOptions = builder.Configuration
    .GetSection(FacturadigitalOptions.SectionName)
    .Get<FacturadigitalOptions>() ?? new FacturadigitalOptions();
builder.Services.AddSingleton(facturadigitalOptions);

builder.Services.AddSingleton<FiscalapiStampProvider>();
builder.Services.AddSingleton<FacturadigitalStampProvider>();
builder.Services.AddSingleton<SimulatedStampProvider>();

var configuredProvider = Facturas.Domain.Timbrado.StampProviderNames.Normalize(
    builder.Configuration[Facturas.Web.Timbrado.StampProviderNames.ConfigurationKey])
    ?? Facturas.Domain.Timbrado.StampProviderNames.Default;
builder.Services.AddSingleton<IStampProvider>(services => new StampProviderRouter(
    configuredProvider,
    (Facturas.Web.Timbrado.StampProviderNames.Fiscalapi, services.GetRequiredService<FiscalapiStampProvider>()),
    (Facturas.Web.Timbrado.StampProviderNames.Facturadigital, services.GetRequiredService<FacturadigitalStampProvider>()),
    (Facturas.Web.Timbrado.StampProviderNames.Simulated, services.GetRequiredService<SimulatedStampProvider>())));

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

// Marca que responde esta aplicación. Un segundo arranque la usa para distinguir
// "Facturas ya está corriendo" de "otro programa ocupó el puerto".
app.MapGet(FacturasHosting.HealthPath, (HttpContext context) =>
{
    context.Response.Headers[FacturasHosting.HealthHeader] = FacturasHosting.HealthValue;
    return Results.Text("ok");
});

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
catch (IOException) when (openBrowser)
{
    // El puerto lo tomó otro programa: avisa en vez de abrir una página ajena.
    BrowserLauncher.ShowStartupError(applicationUrl);
}
finally
{
    singleInstance?.Dispose();
}

public partial class Program;
