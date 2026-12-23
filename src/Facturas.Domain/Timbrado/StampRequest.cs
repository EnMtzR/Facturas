using System.Text.Json.Serialization;
using Facturas.Domain.Facturacion;

namespace Facturas.Domain.Timbrado;

/// <summary>
/// Datos que la aplicación entrega al Proveedor de timbrado para sellar una Factura.
/// </summary>
public sealed record StampRequest(
    string EmisorRfc,
    string EmisorLegalName,
    string EmisorRegimenFiscal,
    string EmisorExpeditionPostalCode,
    string EmisorSerie,
    string ReceptorRfc,
    string ReceptorLegalName,
    string ReceptorPostalCode,
    string ReceptorRegimenFiscal,
    string UsoCfdi,
    decimal Subtotal,
    decimal Taxes,
    decimal Total,
    IReadOnlyList<StampRequestConcept> Concepts,
    DateTime IssuedAt,
    string PaymentFormCode = FormaPagoCatalog.Efectivo,
    string PaymentMethodCode = MetodoPagoCatalog.Pue,
    string CurrencyCode = MonedaCatalog.Mxn,
    decimal ExchangeRate = 1m,
    string? Folio = null)
{
    /// <summary>
    /// Nombre con el que el Proveedor de timbrado recibe el uso de CFDI. Se mantiene fuera de
    /// la serialización para que el cuerpo persistido conserve el término del dominio.
    /// </summary>
    [JsonIgnore]
    public string CfdiUseCode => UsoCfdi;
}

public sealed record StampRequestConcept(
    string ProductSatKey,
    string UnitKey,
    string Description,
    decimal Quantity,
    decimal UnitValue,
    decimal TaxRate,
    string Unit = "");
