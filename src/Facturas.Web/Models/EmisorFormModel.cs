using System.ComponentModel.DataAnnotations;
using Facturas.Domain.Emisores;

namespace Facturas.Web.Models;

public sealed class EmisorFormModel
{
    [Display(Name = "RFC")]
    public string Rfc { get; set; } = string.Empty;

    [Display(Name = "Razón social")]
    public string RazonSocial { get; set; } = string.Empty;

    [Display(Name = "Régimen fiscal")]
    public string RegimenFiscal { get; set; } = string.Empty;

    [Display(Name = "Código postal de expedición")]
    public string CodigoPostalExpedicion { get; set; } = string.Empty;

    [Display(Name = "Serie")]
    public string Serie { get; set; } = string.Empty;

    public static EmisorFormModel From(Emisor emisor) => new()
    {
        Rfc = emisor.Rfc,
        RazonSocial = emisor.RazonSocial,
        RegimenFiscal = emisor.RegimenFiscal,
        CodigoPostalExpedicion = emisor.CodigoPostalExpedicion,
        Serie = emisor.Serie,
    };

    public EmisorData ToData() => new(
        Rfc,
        RazonSocial,
        RegimenFiscal,
        CodigoPostalExpedicion,
        Serie);
}
