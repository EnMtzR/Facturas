using System.ComponentModel.DataAnnotations;
using Facturas.Domain.Productos;

namespace Facturas.Web.Models;

public sealed class ProductoFormModel
{
    public int Id { get; set; }

    [Display(Name = "SKU")]
    public string Sku { get; set; } = string.Empty;

    [Display(Name = "Clave de producto SAT")]
    public string ProductSatKey { get; set; } = string.Empty;

    [Display(Name = "Clave de unidad")]
    public string UnitKey { get; set; } = "H87";

    [Display(Name = "Descripción")]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Unidad")]
    public string Unit { get; set; } = string.Empty;

    /// <summary>
    /// Solo se muestra en la pantalla del producto; no forma parte de los datos editables.
    /// </summary>
    public bool IsBlacklisted { get; set; }

    public static ProductoFormModel From(Producto producto) => new()
    {
        Id = producto.Id,
        Sku = producto.Sku,
        ProductSatKey = producto.ProductSatKey,
        UnitKey = producto.UnitKey,
        Description = producto.Description,
        Unit = producto.Unit,
        IsBlacklisted = producto.IsBlacklisted,
    };

    public ProductoData ToData() => new(
        Sku,
        ProductSatKey,
        UnitKey,
        Description,
        Unit);
}
