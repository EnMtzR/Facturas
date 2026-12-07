using Facturas.Domain;
using Facturas.Domain.Productos;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Facturas.Web.Controllers;

public class ProductosController(IProductoRepository productoRepository) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var productos = await productoRepository.ListAsync(cancellationToken: cancellationToken);
        return View(productos);
    }

    [HttpGet]
    public IActionResult Create() => View(new ProductoFormModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductoFormModel model, CancellationToken cancellationToken)
    {
        var result = Producto.Create(model.ToData());
        if (!result.IsSuccess)
        {
            AddErrors(result.Errors);
            return View(model);
        }

        var producto = result.Value!;
        if (await productoRepository.GetBySkuAsync(producto.Sku, cancellationToken) is not null)
        {
            ModelState.AddModelError(nameof(ProductoFormModel.Sku), DuplicateMessage(producto.Sku));
            return View(model);
        }

        await productoRepository.SaveAsync(producto, cancellationToken);
        TempData["Success"] = "El Producto se guardó.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var producto = await productoRepository.GetAsync(id, cancellationToken);
        if (producto is null)
        {
            return NotFound();
        }

        return View(ProductoFormModel.From(producto));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProductoFormModel model, CancellationToken cancellationToken)
    {
        var producto = await productoRepository.GetAsync(id, cancellationToken);
        if (producto is null)
        {
            return NotFound();
        }

        var errors = producto.Update(model.ToData());
        if (errors.Count > 0)
        {
            AddErrors(errors);
            return View(model);
        }

        var duplicate = await productoRepository.GetBySkuAsync(producto.Sku, cancellationToken);
        if (duplicate is not null && duplicate.Id != id)
        {
            ModelState.AddModelError(nameof(ProductoFormModel.Sku), DuplicateMessage(producto.Sku));
            return View(model);
        }

        await productoRepository.SaveAsync(producto, cancellationToken);
        TempData["Success"] = "Los datos del Producto se actualizaron.";
        return RedirectToAction(nameof(Index));
    }

    private static string DuplicateMessage(string sku) =>
        $"Ya existe un Producto con el SKU {sku}.";

    private void AddErrors(IReadOnlyList<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            ModelState.AddModelError(error.Field, error.Message);
        }
    }
}
