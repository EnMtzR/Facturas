using System.ComponentModel.DataAnnotations;
using Facturas.Domain.Configuracion;

namespace Facturas.Web.Models;

public sealed class FactorFormModel
{
    [Display(Name = "Factor")]
    public decimal? Value { get; set; }

    public static FactorFormModel From(Factor? factor) => new() { Value = factor?.Value };
}
