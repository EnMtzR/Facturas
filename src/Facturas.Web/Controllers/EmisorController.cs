using Facturas.Domain;
using Facturas.Domain.Emisores;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Facturas.Web.Controllers;

public class EmisorController(IEmisorRepository repository) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var emisor = await repository.GetAsync(cancellationToken);
        var model = emisor is null ? new EmisorFormModel() : EmisorFormModel.From(emisor);
        PrepareRegimenesFiscales(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(EmisorFormModel model, CancellationToken cancellationToken)
    {
        var emisor = await repository.GetAsync(cancellationToken);
        IReadOnlyList<ValidationError> errors;

        if (emisor is null)
        {
            var result = Emisor.Create(model.ToData());
            if (!result.IsSuccess)
            {
                AddErrors(result.Errors);
                PrepareRegimenesFiscales(model);
                return View(model);
            }

            emisor = result.Value!;
        }
        else
        {
            errors = emisor.Update(model.ToData());
            if (errors.Count > 0)
            {
                AddErrors(errors);
                PrepareRegimenesFiscales(model);
                return View(model);
            }
        }

        await repository.SaveAsync(emisor, cancellationToken);
        TempData["Success"] = "Los datos del Emisor se guardaron.";
        return RedirectToAction(nameof(Index));
    }

    private void AddErrors(IReadOnlyList<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            ModelState.AddModelError(error.Field, error.Message);
        }
    }

    private void PrepareRegimenesFiscales(EmisorFormModel model)
    {
        ViewData["RegimenesFiscales"] = new SelectList(
            RegimenFiscalCatalog.All.Select(r => new { r.Codigo, Texto = $"{r.Codigo} — {r.Descripcion}" }),
            "Codigo",
            "Texto",
            model.RegimenFiscal);
    }
}
