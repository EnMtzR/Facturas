using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;
using Facturas.Web.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Facturas;

public class CfdiLoadWebTests
{
    [Fact]
    public async Task Loading_a_sample_cfdi_creates_a_draft_with_every_concept_and_registers_products()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await UploadAsync(client, await SampleXmlAsync("FACT-LM-109359.xml"));

        var draftId = DraftIdFrom(response);
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("Se cargaron 13 Conceptos del CFDI de origen.", html);
        Assert.Contains("MEZCLADORA SVX FREGADERO PALANCA C/FLEX NEGRA 82014N", html);
        Assert.Contains("MEZCLADORA FONTHY MONOMANDO FREGADERO FLEX NEGRO 500626", html);

        var draft = await GetDraftAsync(factory, draftId);
        Assert.Equal(13, draft.Concepts.Count);
        var first = draft.Concepts[0];
        Assert.Equal("30181804", first.ProductSatKey);
        Assert.Equal("H87", first.UnitKey);
        Assert.Equal(3m, first.Quantity);
        Assert.Equal(145.61m, first.UnitValue);
        Assert.Equal(0.16m, first.TaxRate);

        var products = await ListProductsAsync(factory);
        Assert.Equal(13, products.Count);
        var product = products.Single(candidate => candidate.Sku == "01509");
        Assert.Equal("MEZCLADORA SVX FREGADERO PALANCA C/FLEX NEGRA 82014N", product.Description);
        Assert.Equal("30181804", product.ProductSatKey);
    }

    [Fact]
    public async Task Loading_a_cfdi_updates_an_existing_product_without_duplicating_or_unblacklisting_it()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.ProductoAsync(
            factory,
            sku: "ANT2",
            description: "Descripción vieja",
            productSatKey: "00000000",
            unitKey: "E48",
            blacklisted: true);

        var response = await UploadAsync(client, await SampleXmlAsync("71C06749-3946-5FE4-8073-B97DA674B65E.xml"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var products = await ListProductsAsync(factory);
        Assert.Equal(12, products.Count);

        using var scope = factory.Services.CreateScope();
        var product = await scope.ServiceProvider.GetRequiredService<IProductoRepository>().GetBySkuAsync("ant2");
        Assert.NotNull(product);
        Assert.Equal("Antena Para Tv DE PVC Modelo T 3 mts", product.Description);
        Assert.Equal("43221703", product.ProductSatKey);
        Assert.Equal("H87", product.UnitKey);
        Assert.True(product.IsBlacklisted);
    }

    [Fact]
    public async Task Loading_a_cfdi_retires_the_concepts_of_blacklisted_products_and_reports_them()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.ProductoAsync(
            factory,
            sku: "ANT2",
            description: "Antena",
            productSatKey: "43221703",
            unitKey: "H87",
            blacklisted: true);
        var xml = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena en lista negra" ValorUnitario="10" />
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="C1000" Cantidad="2"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Cable nuevo" ValorUnitario="20" />
            """);

        var response = await UploadAsync(client, xml);
        var draftId = DraftIdFrom(response);

        var draft = await GetDraftAsync(factory, draftId);
        var concept = Assert.Single(draft.Concepts);
        Assert.Equal("Cable nuevo", concept.Description);

        var products = await ListProductsAsync(factory);
        Assert.Contains(products, product => product.Sku == "C1000");

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("Se cargó 1 Concepto del CFDI de origen.", html);
        Assert.Contains("Se retiró 1 Concepto por estar en Lista negra", html);
        Assert.Contains("ANT2 — Antena en lista negra", html);
        Assert.DoesNotMatch("<button[^>]*disabled[^>]*>Timbrar factura</button>", html);
    }

    [Fact]
    public async Task Loading_a_cfdi_whose_concepts_are_all_blacklisted_creates_an_empty_draft_that_cannot_be_stamped()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.ProductoAsync(
            factory,
            sku: "ANT2",
            description: "Antena",
            productSatKey: "43221703",
            unitKey: "H87",
            blacklisted: true);
        await TestSeed.ProductoAsync(
            factory,
            sku: "C1000",
            description: "Cable",
            productSatKey: "43221703",
            unitKey: "H87",
            blacklisted: true);
        var xml = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena" ValorUnitario="10" />
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="C1000" Cantidad="2"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Cable" ValorUnitario="20" />
            """);

        var response = await UploadAsync(client, xml);
        var draftId = DraftIdFrom(response);

        var draft = await GetDraftAsync(factory, draftId);
        Assert.Empty(draft.Concepts);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("Se retiraron los 2 Conceptos del CFDI de origen por estar en Lista negra", html);
        Assert.Contains("ANT2 — Antena", html);
        Assert.Contains("C1000 — Cable", html);
        Assert.Contains("No queda nada que facturar en el borrador.", html);
        Assert.Matches("<button[^>]*disabled[^>]*>Timbrar factura</button>", html);

        var reloadedHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains(
            "El borrador no tiene Conceptos: no queda nada que facturar y no se puede timbrar.",
            reloadedHtml);
        Assert.Matches("<button[^>]*disabled[^>]*>Timbrar factura</button>", reloadedHtml);

        var token = await HtmlTest.TokenAsync(client, $"/Facturas/Edit/{draftId}");
        using var stampContent = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
        });
        var stamp = await client.PostAsync($"/Facturas/Stamp/{draftId}", stampContent);
        var stampHtml = await HtmlTest.ReadHtmlAsync(stamp);
        Assert.Contains("Agrega al menos un Concepto antes de timbrar.", stampHtml);

        using var scope = factory.Services.CreateScope();
        var issued = await scope.ServiceProvider.GetRequiredService<FacturasDbContext>().IssuedInvoices.CountAsync();
        Assert.Equal(0, issued);
    }

    [Fact]
    public async Task Loading_a_file_that_is_not_a_cfdi_shows_a_spanish_error_and_creates_no_draft()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await UploadAsync(client, "esto no es un xml");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));
        Assert.Contains("El archivo no es un XML válido.", html);

        using var scope = factory.Services.CreateScope();
        var drafts = await scope.ServiceProvider.GetRequiredService<FacturasDbContext>().DraftInvoices.CountAsync();
        Assert.Equal(0, drafts);
    }

    [Fact]
    public async Task Loading_a_cfdi_with_a_tax_rate_other_than_16_marks_the_concept_in_the_editor()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var xml = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena" ValorUnitario="100">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.080000" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            """);

        var response = await UploadAsync(client, xml);
        var draftId = DraftIdFrom(response);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("Tasa de IVA 8% distinta de 16%", html);
        Assert.Contains("Se timbrará con esta tasa del CFDI de origen.", html);
        Assert.Contains("Hay Conceptos con una tasa de IVA distinta de 16%.", html);
        var draft = await GetDraftAsync(factory, draftId);
        Assert.Equal(0.08m, Assert.Single(draft.Concepts).TaxRate);
    }

    [Fact]
    public async Task Loading_a_cfdi_without_no_identificacion_upserts_by_the_fallback_key()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var xml = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" Cantidad="1" ClaveUnidad="H87"
                Unidad="Pieza" Descripcion="Antena para TV" ValorUnitario="10" />
            """);

        await UploadAsync(client, xml);
        var second = await UploadAsync(client, xml);
        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);

        var products = await ListProductsAsync(factory);
        var product = Assert.Single(products);
        Assert.Equal("43221703 H87 ANTENA PARA TV", product.Sku);
    }

    [Fact]
    public async Task The_invoices_page_offers_a_file_input_to_load_the_source_cfdi()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));

        Assert.Contains("Cargar CFDI de origen", html);
        Assert.Contains("name=\"file\"", html);
        Assert.Contains("enctype=\"multipart/form-data\"", html);
    }

    [Fact]
    public async Task Loading_a_cfdi_with_a_repeated_sku_registers_one_product_and_keeps_every_concept()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var xml = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena chica" ValorUnitario="10" />
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="  ant2  " Cantidad="2"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena grande" ValorUnitario="20" />
            """);

        var response = await UploadAsync(client, xml);
        var draftId = DraftIdFrom(response);

        var products = await ListProductsAsync(factory);
        Assert.Single(products);
        var draft = await GetDraftAsync(factory, draftId);
        Assert.Equal(2, draft.Concepts.Count);
    }

    [Fact]
    public async Task Loading_a_cfdi_that_fails_concept_validation_does_not_update_products()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.ProductoAsync(
            factory,
            sku: "ANT2",
            description: "Original",
            productSatKey: "00000000",
            unitKey: "E48");
        var xml = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Nueva" ValorUnitario="100">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="1.500000" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            """);

        var response = await UploadAsync(client, xml);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));
        Assert.Contains("La tasa de impuesto debe estar entre 0 y 1.", html);

        using var scope = factory.Services.CreateScope();
        var product = await scope.ServiceProvider.GetRequiredService<IProductoRepository>().GetBySkuAsync("ANT2");
        Assert.NotNull(product);
        Assert.Equal("Original", product.Description);
        Assert.Equal("00000000", product.ProductSatKey);
        var drafts = await scope.ServiceProvider.GetRequiredService<FacturasDbContext>().DraftInvoices.CountAsync();
        Assert.Equal(0, drafts);
    }

    [Fact]
    public async Task Loading_a_cfdi_without_unidad_keeps_the_existing_product_unit()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.ProductoAsync(
            factory,
            sku: "ANT2",
            description: "Antena",
            productSatKey: "43221703",
            unitKey: "H87");
        var xml = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Descripcion="Antena" ValorUnitario="10" />
            """);

        await UploadAsync(client, xml);

        using var scope = factory.Services.CreateScope();
        var product = await scope.ServiceProvider.GetRequiredService<IProductoRepository>().GetBySkuAsync("ANT2");
        Assert.NotNull(product);
        Assert.Equal("Pieza", product.Unit);
    }

    private static string BuildCfdi(string concepts) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" Version="4.0" TipoDeComprobante="I">
          <cfdi:Conceptos>{concepts}</cfdi:Conceptos>
        </cfdi:Comprobante>
        """;

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string xml) =>
        await UploadAsync(client, Encoding.UTF8.GetBytes(xml));

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, byte[] bytes)
    {
        var token = await HtmlTest.TokenAsync(client, "/Facturas");
        using var content = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new ByteArrayContent(bytes), "file", "cfdi.xml" },
        };
        return await client.PostAsync("/Facturas/LoadCfdi", content);
    }

    private static async Task<string> SampleXmlAsync(string name) =>
        await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "samples", name));

    private static int DraftIdFrom(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var match = Regex.Match(response.Headers.Location!.ToString(), @"/Facturas/Edit/(\d+)");
        Assert.True(match.Success, "La carga debe redirigir al editor del borrador.");
        return int.Parse(match.Groups[1].Value);
    }

    private static async Task<DraftInvoice> GetDraftAsync(FacturasWebFactory factory, int draftId)
    {
        using var scope = factory.Services.CreateScope();
        var draft = await scope.ServiceProvider.GetRequiredService<IDraftInvoiceRepository>().GetAsync(draftId);
        Assert.NotNull(draft);
        return draft;
    }

    private static async Task<IReadOnlyList<Producto>> ListProductsAsync(FacturasWebFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IProductoRepository>().ListAsync();
    }
}
