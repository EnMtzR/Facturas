using Facturas.Domain;
using Facturas.Domain.Configuracion;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Facturas.Web.Controllers;

/// <summary>
/// Configuración global de la aplicación. Hoy contiene el valor único del Factor.
/// </summary>
public class ConfiguracionController(IFactorRepository factorRepository) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var factor = await factorRepository.GetAsync(cancellationToken) ?? Factor.Default();
        return View(FactorFormModel.From(factor));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(FactorFormModel model, CancellationToken cancellationToken)
    {
        if (model.Value is not decimal value)
        {
            ModelState.AddModelError(nameof(model.Value), "El Factor es obligatorio.");
            return View(model);
        }

        var factor = await factorRepository.GetAsync(cancellationToken);
        IReadOnlyList<ValidationError> errors;

        if (factor is null)
        {
            var created = Factor.Create(value);
            factor = created.Value;
            errors = created.Errors;
        }
        else
        {
            errors = factor.Update(value);
        }

        if (errors.Count > 0)
        {
            foreach (var error in errors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }

            return View(model);
        }

        await factorRepository.SaveAsync(factor!, cancellationToken);
        TempData["Success"] = "El valor del Factor se guardó y aplicará a los borradores nuevos.";
        return RedirectToAction(nameof(Index));
    }
}
