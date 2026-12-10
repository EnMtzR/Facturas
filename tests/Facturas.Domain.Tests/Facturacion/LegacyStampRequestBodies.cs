namespace Facturas.Domain.Tests.Facturacion;

/// <summary>
/// Cuerpo de un Intento de timbrado persistido antes de que el Borrador modelara sus datos
/// fiscales. Solo trae el uso de CFDI con la propiedad vieja <c>usoCfdi</c>.
/// </summary>
internal static class LegacyStampRequestBodies
{
    public const string WithoutFiscalData = """
        {
          "emisorRfc": "ABC120101AB1",
          "emisorLegalName": "Distribuidora del Norte, S.A. de C.V.",
          "emisorRegimenFiscal": "601",
          "emisorExpeditionPostalCode": "64000",
          "emisorSerie": "F",
          "receptorRfc": "XAXX010101000",
          "receptorLegalName": "Comercializadora del Valle, S.A. de C.V.",
          "receptorPostalCode": "64000",
          "receptorRegimenFiscal": "601",
          "usoCfdi": "G03",
          "subtotal": 100,
          "taxes": 16,
          "total": 116,
          "concepts": [
            { "productSatKey": "01010101", "unitKey": "H87", "description": "Martillo", "quantity": 1, "unitValue": 100, "taxRate": 0.16, "unit": "Pieza" }
          ],
          "issuedAt": "2026-12-07T12:00:00"
        }
        """;
}
