using System.Diagnostics;
using Facturas.Domain.Emisores;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Facturas.Web.Controllers;

public class HomeController(IEmisorRepository repository, IHostApplicationLifetime lifetime) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var emisor = await repository.GetAsync(cancellationToken);
        return View(new HomeViewModel { Emisor = emisor });
    }

    /// <summary>
    /// Cierra la aplicación desde la página, sin ventana de consola ni administrador de tareas.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Cerrar()
    {
        // Primero sale la respuesta de confirmación; después se detiene el servidor.
        HttpContext.Response.OnCompleted(() =>
        {
            lifetime.StopApplication();
            return Task.CompletedTask;
        });

        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
