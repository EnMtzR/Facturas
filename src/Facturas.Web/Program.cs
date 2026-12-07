using Facturas.Domain.Emisores;
using Facturas.Web.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// La validación vive en el dominio: no generamos reglas implícitas en inglés desde MVC.
builder.Services.AddControllersWithViews(options =>
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

var connectionString = builder.Configuration.GetConnectionString("Facturas")
    ?? $"Data Source={Path.Combine(builder.Environment.ContentRootPath, "facturas.db")}";
builder.Services.AddDbContext<FacturasDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<IEmisorRepository, EfEmisorRepository>();

var app = builder.Build();

// La base se crea y migra sola en el primer arranque.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<FacturasDbContext>().Database.Migrate();
}

// Configure the HTTP request pipeline.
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
