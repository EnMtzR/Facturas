using Facturas.Domain;
using Facturas.Domain.Productos;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Facturas.Web.Controllers;

public class ProductosController(IProductoRepository productoRepository) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var productos = await productoRepository.ListAsync(cancellationToken: cancellationToken);
        return View(productos);
    }

    /// <summary>
    /// Vista de lista negra: solo los Productos que no se facturan.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Blacklist(CancellationToken cancellationToken)
    {
        var productos = await productoRepository.ListAsync(
            isBlacklisted: true,
            cancellationToken: cancellationToken);
        return View(productos);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetBlacklist(
        int id,
        bool? isBlacklisted,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (isBlacklisted is null)
        {
            return BadRequest();
        }

        var producto = await productoRepository.GetAsync(id, cancellationToken);
        if (producto is null)
        {
            return NotFound();
        }

        if (isBlacklisted.Value)
        {
            producto.AddToBlacklist();
        }
        else
        {
            producto.RemoveFromBlacklist();
        }

        await productoRepository.SaveAsync(producto, cancellationToken);

        TempData["Success"] = isBlacklisted.Value
            ? "El Producto se marcó en lista negra."
            : "El Producto se quitó de la lista negra.";

        if (Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl!);
        }

        return RedirectToAction(nameof(Index));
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

        if (!await TrySaveAsync(producto, cancellationToken))
        {
            return View(model);
        }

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

        ViewData["IsBlacklisted"] = producto.IsBlacklisted;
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

        ViewData["IsBlacklisted"] = producto.IsBlacklisted;
        var duplicate = await productoRepository.GetBySkuAsync(model.Sku, cancellationToken);
        if (duplicate is not null && duplicate.Id != id)
        {
            ModelState.AddModelError(nameof(ProductoFormModel.Sku), DuplicateMessage(duplicate.Sku));
            return View(model);
        }

        var errors = producto.Update(model.ToData());
        if (errors.Count > 0)
        {
            AddErrors(errors);
            return View(model);
        }

        if (!await TrySaveAsync(producto, cancellationToken))
        {
            return View(model);
        }

        TempData["Success"] = "Los datos del Producto se actualizaron.";
        return RedirectToAction(nameof(Index));
    }

    private static string DuplicateMessage(string sku) =>
        $"Ya existe un Producto con el SKU {sku}.";

    /// <summary>
    /// Guarda el producto. Si otra petición ganó la carrera por el mismo SKU, el índice único
    /// rechaza la escritura y aquí se traduce al mismo mensaje del alta duplicada.
    /// </summary>
    private async Task<bool> TrySaveAsync(Producto producto, CancellationToken cancellationToken)
    {
        try
        {
            await productoRepository.SaveAsync(producto, cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            if (await productoRepository.GetBySkuAsync(producto.Sku, cancellationToken) is null)
            {
                throw;
            }

            ModelState.AddModelError(nameof(ProductoFormModel.Sku), DuplicateMessage(producto.Sku));
            return false;
        }
    }

    private void AddErrors(IReadOnlyList<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            ModelState.AddModelError(error.Field, error.Message);
        }
    }
}
