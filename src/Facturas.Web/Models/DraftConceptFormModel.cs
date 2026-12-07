using System.ComponentModel.DataAnnotations;
using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

public sealed class DraftConceptFormModel
{
    [Display(Name = "Clave de producto SAT")]
    public string ProductSatKey { get; set; } = "01010101";

    [Display(Name = "Clave de unidad")]
    public string UnitKey { get; set; } = "H87";

    [Display(Name = "Descripción")]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Cantidad")]
    public decimal Quantity { get; set; } = 1m;

    [Display(Name = "Valor unitario")]
    public decimal UnitValue { get; set; }

    public DraftConceptData ToData() => new(ProductSatKey, UnitKey, Description, Quantity, UnitValue);
}
