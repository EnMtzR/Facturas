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
    string CfdiUseCode,
    decimal Subtotal,
    decimal Taxes,
    decimal Total,
    IReadOnlyList<StampRequestConcept> Concepts,
    DateTime IssuedAt,
    string PaymentFormCode = FormaPagoCatalog.Efectivo,
    string PaymentMethodCode = MetodoPagoCatalog.Pue,
    string CurrencyCode = MonedaCatalog.Mxn,
    decimal ExchangeRate = 1m)
{
    /// <summary>
    /// Los Intentos de timbrado persistidos antes de que el Borrador modelara estos datos
    /// guardaron el Uso de CFDI con la propiedad <c>usoCfdi</c>. Se acepta para que la
    /// Verificación de un resultado incierto anterior siga enviando los mismos datos.
    /// </summary>
    [JsonPropertyName("usoCfdi")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyUsoCfdi
    {
        init
        {
            if (!string.IsNullOrWhiteSpace(value) && string.IsNullOrWhiteSpace(CfdiUseCode))
            {
                CfdiUseCode = value;
            }
        }
    }
}

public sealed record StampRequestConcept(
    string ProductSatKey,
    string UnitKey,
    string Description,
    decimal Quantity,
    decimal UnitValue,
    decimal TaxRate,
    string Unit = "");
