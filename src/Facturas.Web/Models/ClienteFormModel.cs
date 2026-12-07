using System.ComponentModel.DataAnnotations;
using Facturas.Domain.Clientes;

namespace Facturas.Web.Models;

public sealed class ClienteFormModel
{
    public int Id { get; set; }

    [Display(Name = "RFC")]
    public string Rfc { get; set; } = string.Empty;

    [Display(Name = "Razón social")]
    public string LegalName { get; set; } = string.Empty;

    [Display(Name = "Código postal")]
    public string PostalCode { get; set; } = string.Empty;

    [Display(Name = "Régimen fiscal")]
    public string RegimenFiscal { get; set; } = string.Empty;

    [Display(Name = "Uso de CFDI")]
    public string UsoCfdi { get; set; } = string.Empty;

    [Display(Name = "Correo")]
    public string Email { get; set; } = string.Empty;

    public static ClienteFormModel From(Cliente cliente) => new()
    {
        Id = cliente.Id,
        Rfc = cliente.Rfc,
        LegalName = cliente.LegalName,
        PostalCode = cliente.PostalCode,
        RegimenFiscal = cliente.RegimenFiscal,
        UsoCfdi = cliente.UsoCfdi,
        Email = cliente.Email,
    };

    public ClienteData ToData() => new(
        Rfc,
        LegalName,
        PostalCode,
        RegimenFiscal,
        UsoCfdi,
        Email);
}
