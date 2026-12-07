using System.Diagnostics;
using Facturas.Domain.Emisores;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Facturas.Web.Controllers;

public class HomeController(IEmisorRepository repository) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var emisor = await repository.GetAsync(cancellationToken);
        return View(new HomeViewModel { Emisor = emisor });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
