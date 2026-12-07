using System.ComponentModel.DataAnnotations;

namespace Facturas.Web.Models;

public sealed class DraftConceptFormModel
{
    [Display(Name = "Producto")]
    public int ProductoId { get; set; }

    [Display(Name = "Cantidad")]
    public decimal Quantity { get; set; } = 1m;

    [Display(Name = "Valor unitario")]
    public decimal UnitValue { get; set; }
}
