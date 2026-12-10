using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Facturas.Domain.Clientes;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Facturas;

public class InlineConceptEditingWebTests
{
    [Fact]
    public async Task The_concepts_table_renders_editable_fields_and_a_trash_icon_without_a_save_button()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var setup = await SeedDraftWithConceptAsync(factory, client, "2", "50");

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{setup.DraftId}"));

        Assert.Contains(">Cantidad</th>", html);
        Assert.Contains(">Valor</th>", html);
        Assert.DoesNotContain("Editar cantidad y valor", html);
        Assert.DoesNotContain("Guardar</button>", html);
        Assert.DoesNotContain("· cantidad", html);
        Assert.Contains("01010101 · H87 · Pieza", html);

        Assert.Contains("name=\"description\"", html);
        Assert.Contains("data-concept-field=\"description\"", html);
        Assert.Contains("name=\"quantity\"", html);
        Assert.Contains("data-concept-field=\"quantity\"", html);
        Assert.Contains("name=\"unitValue\"", html);
        Assert.Contains("data-concept-field=\"unitValue\"", html);
        Assert.Contains("aria-label=\"Eliminar concepto\"", html);
        Assert.Contains("title=\"Eliminar concepto\"", html);
        Assert.Contains("confirm('¿Eliminar este concepto?')", html);
    }

    [Fact]
    public async Task The_concepts_table_shows_quantity_with_two_decimals_and_unit_value_with_four()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var setup = await SeedDraftWithConceptAsync(factory, client, "2.5", "50.1234");

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{setup.DraftId}"));

        Assert.Matches("name=\"quantity\"[^>]*step=\"0\\.01\"", html);
        Assert.Matches("data-concept-field=\"quantity\"[^>]*value=\"2\\.50\"", html);
        Assert.Matches("name=\"unitValue\"[^>]*step=\"0\\.0001\"", html);
        Assert.Matches("data-concept-field=\"unitValue\"[^>]*value=\"50\\.1234\"", html);
    }

    [Fact]
    public async Task Editing_quantity_by_ajax_returns_normalized_totals_and_persists_without_reloading()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var setup = await SeedDraftWithConceptAsync(factory, client);

        var response = await UpdateConceptAjaxAsync(client, setup.DraftId, setup.ConceptId, "quantity", "3.000000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal("quantity", json.GetProperty("field").GetString());
        Assert.Equal("3.00", json.GetProperty("value").GetString());
        Assert.Equal("300.00", json.GetProperty("amount").GetString());
        Assert.Equal("48.00", json.GetProperty("tax").GetString());
        Assert.Equal("348.00", json.GetProperty("lineTotal").GetString());
        Assert.Equal("300.00", json.GetProperty("subtotal").GetString());
        Assert.Equal("48.00", json.GetProperty("taxes").GetString());
        Assert.Equal("348.00", json.GetProperty("total").GetString());
        Assert.Equal("MXN", json.GetProperty("moneda").GetString());

        var persisted = await GetDraftAsync(factory, setup.DraftId);
        var concept = Assert.Single(persisted.Concepts);
        Assert.Equal(3m, concept.Quantity);
        Assert.Equal(348m, persisted.Total);
    }

    [Fact]
    public async Task Editing_the_description_by_ajax_changes_the_concept_but_not_the_catalog_product()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var setup = await SeedDraftWithConceptAsync(factory, client);

        var response = await UpdateConceptAjaxAsync(client, setup.DraftId, setup.ConceptId, "description", "  Martillo corregido  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal("description", json.GetProperty("field").GetString());
        Assert.Equal("Martillo corregido", json.GetProperty("value").GetString());
        Assert.Equal("Martillo corregido", json.GetProperty("description").GetString());
        Assert.Equal("100.00", json.GetProperty("amount").GetString());

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{setup.DraftId}"));
        Assert.Contains("value=\"Martillo corregido\"", html);

        using var scope = factory.Services.CreateScope();
        var storedProducto = await scope.ServiceProvider.GetRequiredService<IProductoRepository>().GetAsync(setup.Producto.Id);
        Assert.Equal("Martillo de acero", storedProducto!.Description);

        var otherDraftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, otherDraftId, setup.Cliente.Id);
        await AddConceptAsync(client, otherDraftId, setup.Producto.Id, "1", "100");
        var otherHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{otherDraftId}"));
        Assert.Contains("value=\"Martillo de acero\"", otherHtml);
    }

    [Theory]
    [InlineData("quantity", "0", "quantity", "mayor que cero")]
    [InlineData("description", "   ", "description", "obligatoria")]
    [InlineData("unitValue", "-1", "unitValue", "negativo")]
    public async Task An_invalid_concept_value_is_rejected_and_does_not_change_the_draft(
        string field,
        string value,
        string expectedField,
        string expectedMessage)
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var setup = await SeedDraftWithConceptAsync(factory, client);

        var response = await UpdateConceptAjaxAsync(client, setup.DraftId, setup.ConceptId, field, value);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(expectedField, json.GetProperty("field").GetString());
        Assert.Contains(expectedMessage, json.GetProperty("message").GetString());
        Assert.False(json.TryGetProperty("success", out _));

        var persisted = await GetDraftAsync(factory, setup.DraftId);
        var concept = Assert.Single(persisted.Concepts);
        Assert.Equal("Martillo de acero", concept.Description);
        Assert.Equal(1m, concept.Quantity);
        Assert.Equal(100m, concept.UnitValue);
        Assert.Equal(116m, persisted.Total);
    }

    [Fact]
    public async Task The_classic_concept_post_still_redirects_and_updates_the_line()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var setup = await SeedDraftWithConceptAsync(factory, client);

        var response = await PostFormAsync(
            client,
            $"/Facturas/UpdateConcept/{setup.DraftId}",
            $"/Facturas/Edit/{setup.DraftId}",
            new()
            {
                ["conceptId"] = setup.ConceptId.ToString(),
                ["description"] = "Martillo clásico",
                ["quantity"] = "4",
                ["unitValue"] = "10.005",
            });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var persisted = await GetDraftAsync(factory, setup.DraftId);
        var concept = Assert.Single(persisted.Concepts);
        Assert.Equal("Martillo clásico", concept.Description);
        Assert.Equal(4m, concept.Quantity);
        Assert.Equal(10.005m, concept.UnitValue);
        Assert.Equal(46.42m, persisted.Total);
    }

    [Theory]
    [InlineData("quantity", "", "La cantidad debe ser un número mayor que cero.")]
    [InlineData("unitValue", "no-es-numero", "El valor unitario debe ser un número.")]
    public async Task The_classic_concept_post_rejects_a_malformed_number(
        string field,
        string value,
        string expectedMessage)
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var setup = await SeedDraftWithConceptAsync(factory, client);

        var response = await PostFormAsync(
            client,
            $"/Facturas/UpdateConcept/{setup.DraftId}",
            $"/Facturas/Edit/{setup.DraftId}",
            new()
            {
                ["conceptId"] = setup.ConceptId.ToString(),
                ["description"] = "Martillo de acero",
                ["quantity"] = field == "quantity" ? value : "1",
                ["unitValue"] = field == "unitValue" ? value : "100",
            });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{setup.DraftId}"));
        Assert.Contains(expectedMessage, html);

        var persisted = await GetDraftAsync(factory, setup.DraftId);
        var concept = Assert.Single(persisted.Concepts);
        Assert.Equal(1m, concept.Quantity);
        Assert.Equal(100m, concept.UnitValue);
    }

    [Fact]
    public async Task With_an_applied_factor_the_unit_value_can_still_be_edited_and_is_saved_as_typed()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.FactorAsync(factory, 1.35m);
        var xml = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena" ValorUnitario="10">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            """);
        var upload = await UploadAsync(client, xml);
        Assert.Equal(HttpStatusCode.Redirect, upload.StatusCode);
        var draftId = int.Parse(Regex.Match(upload.Headers.Location!.ToString(), @"/Facturas/Edit/(\d+)").Groups[1].Value);
        var apply = await PostFormAsync(client, $"/Facturas/ApplyFactor/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["applyFactor"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, apply.StatusCode);
        var conceptId = ConceptIdFrom(await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}")));

        var response = await UpdateConceptAjaxAsync(client, draftId, conceptId, "unitValue", "15.5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("15.5000", json.GetProperty("value").GetString());
        Assert.Equal("15.50", json.GetProperty("amount").GetString());

        var persisted = await GetDraftAsync(factory, draftId);
        var concept = Assert.Single(persisted.Concepts);
        Assert.Equal(15.5m, concept.UnitValue);
    }

    private sealed record DraftSetup(int DraftId, Guid ConceptId, Cliente Cliente, Producto Producto);

    private static async Task<DraftSetup> SeedDraftWithConceptAsync(
        WebApplicationFactory<Program> factory,
        HttpClient client,
        string quantity = "1",
        string unitValue = "100")
    {
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id, quantity, unitValue);
        var conceptId = ConceptIdFrom(await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}")));
        return new DraftSetup(draftId, conceptId, cliente, producto);
    }

    private static Guid ConceptIdFrom(string html)
    {
        var match = Regex.Match(html, "data-concept-id=\"([^\"]+)\"");
        Assert.True(match.Success, "El editor debe marcar cada fila de Concepto con su identificador.");
        return Guid.Parse(match.Groups[1].Value);
    }

    private static async Task<int> CreateDraftAsync(HttpClient client)
    {
        var post = await PostFormAsync(client, "/Facturas/Create", "/Facturas", []);
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var match = Regex.Match(post.Headers.Location!.ToString(), "/Facturas/Edit/(\\d+)");
        Assert.True(match.Success, "La creación del borrador debe redirigir al editor.");
        return int.Parse(match.Groups[1].Value);
    }

    private static async Task SetClienteAsync(HttpClient client, int draftId, int clienteId)
    {
        var response = await PostFormAsync(client, $"/Facturas/SetCliente/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["clienteId"] = clienteId.ToString(),
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task AddConceptAsync(HttpClient client, int draftId, int productoId, string quantity, string unitValue)
    {
        var response = await PostFormAsync(client, $"/Facturas/AddConcept/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["NewConcept.ProductoId"] = productoId.ToString(),
            ["NewConcept.Quantity"] = quantity,
            ["NewConcept.UnitValue"] = unitValue,
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> UpdateConceptAjaxAsync(
        HttpClient client,
        int draftId,
        Guid conceptId,
        string field,
        string value)
    {
        var token = await HtmlTest.TokenAsync(client, $"/Facturas/Edit/{draftId}");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/Facturas/UpdateConcept/{draftId}")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["conceptId"] = conceptId.ToString(),
                ["field"] = field,
                ["value"] = value,
                ["__RequestVerificationToken"] = token,
            }),
        };
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client,
        string path,
        string tokenPath,
        Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await HtmlTest.TokenAsync(client, tokenPath);
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string xml)
    {
        var token = await HtmlTest.TokenAsync(client, "/Facturas");
        using var content = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new ByteArrayContent(Encoding.UTF8.GetBytes(xml)), "file", "cfdi.xml" },
        };
        return await client.PostAsync("/Facturas/LoadCfdi", content);
    }

    private static string BuildCfdi(string concepts) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" Version="4.0" TipoDeComprobante="I">
          <cfdi:Conceptos>{concepts}</cfdi:Conceptos>
        </cfdi:Comprobante>
        """;

    private static async Task<Cliente> SeedEmisorAndClienteAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IEmisorRepository>().SaveAsync(Emisor.Create(new EmisorData(
            Rfc: "ABC120101AB1",
            LegalName: "Distribuidora del Norte, S.A. de C.V.",
            RegimenFiscal: "601",
            ExpeditionPostalCode: "64000",
            Serie: "F")).Value!);

        var cliente = Cliente.Create(new ClienteData(
            Rfc: "XAXX010101000",
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: "cliente@example.com")).Value!;
        await scope.ServiceProvider.GetRequiredService<IClienteRepository>().SaveAsync(cliente);
        return cliente;
    }

    private static async Task<DraftInvoice> GetDraftAsync(FacturasWebFactory factory, int draftId)
    {
        using var scope = factory.Services.CreateScope();
        var draft = await scope.ServiceProvider.GetRequiredService<IDraftInvoiceRepository>().GetAsync(draftId);
        Assert.NotNull(draft);
        return draft;
    }
}
