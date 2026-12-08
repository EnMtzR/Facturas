using Facturas.Domain;
using Facturas.Domain.Facturacion;

namespace Facturas.Domain.Tests.Facturacion;

public class CfdiParserTests
{
    [Fact]
    public void Parsing_the_sample_with_13_concepts_returns_every_concept()
    {
        var result = ParseSample("FACT-LM-109359.xml");

        Assert.True(result.IsSuccess);
        var concepts = result.Value!.Concepts;
        Assert.Equal(13, concepts.Count);

        var first = concepts[0];
        Assert.Equal("01509", first.Sku);
        Assert.Equal("30181804", first.ProductSatKey);
        Assert.Equal("H87", first.UnitKey);
        Assert.Equal("MEZCLADORA SVX FREGADERO PALANCA C/FLEX NEGRA 82014N", first.Description);
        Assert.Equal("Pieza", first.Unit);
        Assert.Equal(3m, first.Quantity);
        Assert.Equal(145.61m, first.UnitValue);
        Assert.Equal(0.16m, first.TaxRate);

        Assert.Equal("01626", concepts[^1].Sku);
    }

    [Fact]
    public void Parsing_the_sample_with_12_concepts_copies_quantities_and_unit_values()
    {
        var result = ParseSample("71C06749-3946-5FE4-8073-B97DA674B65E.xml");

        Assert.True(result.IsSuccess);
        var concepts = result.Value!.Concepts;
        Assert.Equal(12, concepts.Count);

        var antenna = concepts[0];
        Assert.Equal("ANT2", antenna.Sku);
        Assert.Equal("43221703", antenna.ProductSatKey);
        Assert.Equal("Antena Para Tv DE PVC Modelo T 3 mts", antenna.Description);
        Assert.Equal(6m, antenna.Quantity);
        Assert.Equal(23.706897m, antenna.UnitValue);
        Assert.Equal(0.16m, antenna.TaxRate);

        var shipping = concepts.Single(concept => concept.Sku == "ENVIOXX");
        Assert.Equal("SX", shipping.UnitKey);
        Assert.Equal("Envio zona extendida", shipping.Description);
        Assert.Equal(2m, shipping.Quantity);
        Assert.Equal(301.724138m, shipping.UnitValue);
    }

    [Fact]
    public void Parse_reads_the_timbre_uuid_of_the_source_cfdi()
    {
        var result = ParseSample("FACT-LM-109359.xml");

        Assert.True(result.IsSuccess);
        Assert.Equal("X0000X-3B99-4CA8-99B2-BXX00X036EC", result.Value!.Uuid);
    }

    [Fact]
    public void Parse_leaves_the_uuid_empty_when_the_source_cfdi_has_no_timbre()
    {
        var result = ParseXml(Cfdi(Concept));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value!.Uuid);
    }

    private static Result<SourceCfdi> ParseSample(string name)
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "samples", name));
        return CfdiParser.Parse(stream);
    }

    [Fact]
    public void Parse_rejects_a_file_that_is_not_xml()
    {
        var result = ParseXml("esto no es un xml");

        Assert.False(result.IsSuccess);
        Assert.Contains("El archivo no es un XML válido.", result.Errors.Select(error => error.Message));
    }

    [Fact]
    public void Parse_rejects_a_cfdi_that_is_not_version_4()
    {
        var result = ParseXml(Cfdi(Concept, version: "3.3"));

        Assert.False(result.IsSuccess);
        Assert.Contains("El archivo no es un CFDI 4.0: la versión es 3.3.", result.Errors.Select(error => error.Message));
    }

    [Fact]
    public void Parse_rejects_a_cfdi_3_3_that_declares_its_own_namespace()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/3" Version="3.3" TipoDeComprobante="I">
              <cfdi:Conceptos />
            </cfdi:Comprobante>
            """;

        var result = ParseXml(xml);

        Assert.False(result.IsSuccess);
        Assert.Contains("El archivo no es un CFDI 4.0: la versión es 3.3.", result.Errors.Select(error => error.Message));
    }

    [Fact]
    public void Parse_rejects_a_cfdi_that_is_not_income()
    {
        var result = ParseXml(Cfdi(Concept, tipo: "E"));

        Assert.False(result.IsSuccess);
        Assert.Contains("El archivo no es un CFDI de ingreso (TipoDeComprobante I).", result.Errors.Select(error => error.Message));
    }

    [Fact]
    public void Parse_rejects_a_cfdi_without_conceptos()
    {
        var result = ParseXml(Cfdi(string.Empty));

        Assert.False(result.IsSuccess);
        Assert.Contains("El CFDI no tiene Conceptos.", result.Errors.Select(error => error.Message));
    }

    [Fact]
    public void Parse_rejects_a_concept_missing_required_data()
    {
        const string concept = """
            <cfdi:Concepto ClaveProdServ="43221703" Cantidad="1" Unidad="Pieza"
                Descripcion="Antena" ValorUnitario="10" />
            """;

        var result = ParseXml(Cfdi(concept));

        Assert.False(result.IsSuccess);
        Assert.Contains("Concepto 1: falta la clave de unidad.", result.Errors.Select(error => error.Message));
    }

    [Fact]
    public void Parse_uses_the_fallback_key_when_no_identificacion_is_missing()
    {
        const string concept = """
            <cfdi:Concepto ClaveProdServ="43221703" Cantidad="1" ClaveUnidad="H87"
                Unidad="Pieza" Descripcion="  Antena   para TV " ValorUnitario="10" />
            """;

        var result = ParseXml(Cfdi(concept));

        Assert.True(result.IsSuccess);
        var parsedConcept = Assert.Single(result.Value!.Concepts);
        Assert.Equal("43221703 H87 ANTENA PARA TV", parsedConcept.Sku);
        Assert.Equal("Antena   para TV", parsedConcept.Description);
    }

    [Fact]
    public void Parse_reads_a_tax_rate_different_from_16_percent()
    {
        const string concept = """
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena" ValorUnitario="100">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.080000" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            """;

        var result = ParseXml(Cfdi(concept));

        Assert.True(result.IsSuccess);
        Assert.Equal(0.08m, Assert.Single(result.Value!.Concepts).TaxRate);
    }

    [Fact]
    public void Parse_rejects_an_exempt_concept_with_a_clear_message()
    {
        const string concept = """
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena" ValorUnitario="100">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Exento" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            """;

        var result = ParseXml(Cfdi(concept));

        Assert.False(result.IsSuccess);
        Assert.Contains("Concepto 1: el IVA exento no está soportado.", result.Errors.Select(error => error.Message));
    }

    private static Result<SourceCfdi> ParseXml(string xml)
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        return CfdiParser.Parse(stream);
    }

    private static string Cfdi(string conceptos, string version = "4.0", string tipo = "I") => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" Version="{version}" TipoDeComprobante="{tipo}">
          <cfdi:Conceptos>{conceptos}</cfdi:Conceptos>
        </cfdi:Comprobante>
        """;

    private const string Concept = """
        <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
            ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena" ValorUnitario="10" />
        """;
}
