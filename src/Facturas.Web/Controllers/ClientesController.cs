using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Emisores;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Facturas.Web.Controllers;

public class ClientesController(IClienteRepository clienteRepository) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var clientes = await clienteRepository.ListAsync(cancellationToken);
        return View(clientes);
    }

    [HttpGet]
    public IActionResult Create()
    {
        var model = new ClienteFormModel();
        PrepareCatalogs(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ClienteFormModel model, CancellationToken cancellationToken)
    {
        var result = Cliente.Create(model.ToData());
        if (!result.IsSuccess)
        {
            AddErrors(result.Errors);
            PrepareCatalogs(model);
            return View(model);
        }

        await clienteRepository.SaveAsync(result.Value!, cancellationToken);
        TempData["Success"] = "El Cliente se guardó.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var cliente = await clienteRepository.GetAsync(id, cancellationToken);
        if (cliente is null)
        {
            return NotFound();
        }

        var model = ClienteFormModel.From(cliente);
        PrepareCatalogs(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ClienteFormModel model, CancellationToken cancellationToken)
    {
        var cliente = await clienteRepository.GetAsync(id, cancellationToken);
        if (cliente is null)
        {
            return NotFound();
        }

        var errors = cliente.Update(model.ToData());
        if (errors.Count > 0)
        {
            AddErrors(errors);
            PrepareCatalogs(model);
            return View(model);
        }

        await clienteRepository.SaveAsync(cliente, cancellationToken);
        TempData["Success"] = "Los datos del Cliente se actualizaron.";
        return RedirectToAction(nameof(Index));
    }

    private void PrepareCatalogs(ClienteFormModel model)
    {
        ViewData["RegimenFiscalOptions"] = new SelectList(
            RegimenFiscalCatalog.All.Select(r => new { r.Code, Text = $"{r.Code} — {r.Description}" }),
            "Code",
            "Text",
            model.RegimenFiscal);

        ViewData["UsoCfdiOptions"] = new SelectList(
            UsoCfdiCatalog.All.Select(u => new { u.Code, Text = $"{u.Code} — {u.Description}" }),
            "Code",
            "Text",
            model.UsoCfdi);
    }

    private void AddErrors(IReadOnlyList<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            ModelState.AddModelError(error.Field, error.Message);
        }
    }
}
