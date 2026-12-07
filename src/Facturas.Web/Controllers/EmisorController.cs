using Facturas.Domain;
using Facturas.Domain.Emisores;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Facturas.Web.Controllers;

public class EmisorController(IEmisorRepository emisorRepository) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var emisor = await emisorRepository.GetAsync(cancellationToken);
        var model = emisor is null ? new EmisorFormModel() : EmisorFormModel.From(emisor);
        PrepareRegimenFiscalOptions(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(EmisorFormModel model, CancellationToken cancellationToken)
    {
        var emisor = await emisorRepository.GetAsync(cancellationToken);
        IReadOnlyList<ValidationError> errors;

        if (emisor is null)
        {
            var result = Emisor.Create(model.ToData());
            emisor = result.Value;
            errors = result.Errors;
        }
        else
        {
            errors = emisor.Update(model.ToData());
        }

        if (errors.Count > 0)
        {
            foreach (var error in errors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }

            PrepareRegimenFiscalOptions(model);
            return View(model);
        }

        await emisorRepository.SaveAsync(emisor!, cancellationToken);
        TempData["Success"] = "Los datos del Emisor se guardaron.";
        return RedirectToAction(nameof(Index));
    }

    private void PrepareRegimenFiscalOptions(EmisorFormModel model)
    {
        ViewData["RegimenFiscalOptions"] = new SelectList(
            RegimenFiscalCatalog.All.Select(r => new { r.Code, Text = $"{r.Code} — {r.Description}" }),
            "Code",
            "Text",
            model.RegimenFiscal);
    }
}
