using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Facturas.Domain.Configuracion;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Facturas;

public class FactorWebTests
{
    [Fact]
    public async Task Configuration_page_shows_the_factor_and_saves_a_new_value()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var page = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Configuracion"));
        Assert.Contains("Factor", page);
        Assert.Contains("name=\"Value\"", page);
        Assert.Contains("Todavía no hay Factor configurado.", page);

        var response = await PostFormAsync(client, "/Configuracion", "/Configuracion", new()
        {
            ["Value"] = "1.4",
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var redirected = await HtmlTest.ReadHtmlAsync(await client.GetAsync(response.Headers.Location));
        Assert.Contains("El valor del Factor se guardó", redirected);

        using var scope = factory.Services.CreateScope();
        var factor = await scope.ServiceProvider.GetRequiredService<IFactorRepository>().GetAsync();
        Assert.NotNull(factor);
        Assert.Equal(1.4m, factor.Value);
    }

    [Fact]
    public async Task The_editor_shows_the_factor_checkbox_only_for_drafts_that_came_from_xml()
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
        var xmlDraftId = DraftIdFrom(upload);

        var xmlEditor = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{xmlDraftId}"));
        Assert.Contains("Aplicar el <strong>Factor 1.35</strong> al valor unitario de todos los Conceptos.", xmlEditor);
        Assert.Contains("name=\"applyFactor\"", xmlEditor);
        Assert.Contains("Recargar XML y descartar borrador", xmlEditor);

        var manualDraftId = await CreateDraftAsync(client);
        var manualEditor = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{manualDraftId}"));
        Assert.DoesNotContain("Aplicar el Factor", manualEditor);
        Assert.DoesNotContain("name=\"applyFactor\"", manualEditor);
        Assert.DoesNotContain("Recargar CFDI de origen", manualEditor);
    }

    [Fact]
    public async Task An_xml_draft_without_a_configured_factor_has_no_checkbox_and_points_to_configuration()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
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

        var draftId = DraftIdFrom(await UploadAsync(client, xml));
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

        Assert.Contains("Falta configurar el <strong>Factor</strong>", html);
        Assert.Contains("/Configuracion", html);
        Assert.DoesNotContain("name=\"applyFactor\"", html);

        var draft = await GetDraftAsync(factory, draftId);
        Assert.True(draft.IsFromCfdi);
        Assert.Null(draft.FactorValue);
    }

    [Fact]
    public async Task Applying_the_factor_multiplies_every_line_and_the_checkbox_cannot_be_undone()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.FactorAsync(factory, 1.35m);
        var manualProduct = await TestSeed.ProductoAsync(
            factory,
            sku: "MANUAL",
            description: "Producto agregado a mano",
            productSatKey: "01010101",
            unitKey: "H87");

        var xml = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="6"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena Para Tv DE PVC Modelo T 3 mts" ValorUnitario="23.706897">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            <cfdi:Concepto ClaveProdServ="40101815" NoIdentificacion="C1000" Cantidad="180"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Calentador para agua de acero inox. 35 lts ASGA" ValorUnitario="23.793103">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            """);
        var draftId = DraftIdFrom(await UploadAsync(client, xml));
        await AddConceptAsync(client, draftId, manualProduct.Id, quantity: "2", unitValue: "10");

        var apply = await PostFormAsync(client, $"/Facturas/ApplyFactor/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["applyFactor"] = "true",
        });

        Assert.Equal(HttpStatusCode.Redirect, apply.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("Se aplicó el Factor 1.35 a todos los Conceptos del borrador.", html);
        Assert.Contains("Factor <strong>1.35</strong> aplicado a todos los Conceptos.", html);
        Assert.Contains("32.1", html);
        Assert.Contains("192.60", html);
        // 192.60 × 0.16 = 30.816; el ticket #8 anota 30.74, que no corresponde a la fórmula.
        Assert.Contains("30.82", html);
        Assert.Contains("32.2", html);
        Assert.Contains("5796.00", html);
        Assert.Contains("927.36", html);
        Assert.Contains("13.5", html);
        Assert.Contains("27.00", html);
        Assert.DoesNotContain("name=\"applyFactor\"", html);

        var draft = await GetDraftAsync(factory, draftId);
        Assert.True(draft.IsFactorApplied);
        Assert.Collection(
            draft.Concepts,
            antenna => Assert.Equal((32.1m, 192.60m, 30.82m), (antenna.UnitValue, antenna.Amount, antenna.Tax)),
            heater => Assert.Equal((32.2m, 5796.00m, 927.36m), (heater.UnitValue, heater.Amount, heater.Tax)),
            manual => Assert.Equal((13.5m, 27.00m, 4.32m), (manual.UnitValue, manual.Amount, manual.Tax)));

        var again = await PostFormAsync(client, $"/Facturas/ApplyFactor/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["applyFactor"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        var againHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("El Factor ya se aplicó a este borrador y no se puede deshacer.", againHtml);
    }

    [Fact]
    public async Task A_new_factor_applies_only_to_new_drafts()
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

        var firstDraftId = DraftIdFrom(await UploadAsync(client, xml));
        await TestSeed.FactorAsync(factory, 1.4m);
        var secondDraftId = DraftIdFrom(await UploadAsync(client, xml));

        var firstEditor = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{firstDraftId}"));
        var secondEditor = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{secondDraftId}"));
        Assert.Contains("Aplicar el <strong>Factor 1.35</strong>", firstEditor);
        Assert.Contains("Aplicar el <strong>Factor 1.4</strong>", secondEditor);

        var firstDraft = await GetDraftAsync(factory, firstDraftId);
        var secondDraft = await GetDraftAsync(factory, secondDraftId);
        Assert.Equal(1.35m, firstDraft.FactorValue);
        Assert.Equal(1.4m, secondDraft.FactorValue);
    }

    [Fact]
    public async Task An_applied_factor_survives_a_full_application_restart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"facturas-factor-{Guid.NewGuid():N}.db");
        int draftId;

        await using (var firstRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false))
        {
            using var client = firstRun.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            await TestSeed.FactorAsync(firstRun, 1.35m);
            var xml = BuildCfdi("""
                <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="6"
                    ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena" ValorUnitario="23.706897">
                  <cfdi:Impuestos>
                    <cfdi:Traslados>
                      <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" />
                    </cfdi:Traslados>
                  </cfdi:Impuestos>
                </cfdi:Concepto>
                """);
            draftId = DraftIdFrom(await UploadAsync(client, xml));
            var apply = await PostFormAsync(client, $"/Facturas/ApplyFactor/{draftId}", $"/Facturas/Edit/{draftId}", new()
            {
                ["applyFactor"] = "true",
            });
            Assert.Equal(HttpStatusCode.Redirect, apply.StatusCode);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        await using (var secondRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: true))
        {
            using var client = secondRun.CreateClient();
            var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

            Assert.Contains("Factor <strong>1.35</strong> aplicado a todos los Conceptos.", html);
            Assert.Contains("32.1", html);
            Assert.Contains("192.60", html);

            var draft = await GetDraftAsync(secondRun, draftId);
            Assert.True(draft.IsFactorApplied);
            Assert.Equal(1.35m, draft.FactorValue);
            Assert.Equal(32.1m, Assert.Single(draft.Concepts).UnitValue);
        }
    }

    [Fact]
    public async Task Reloading_the_xml_discards_the_draft_and_starts_over()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.FactorAsync(factory, 1.35m);
        var original = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena vieja" ValorUnitario="10">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            """);
        var replacement = BuildCfdi("""
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="2"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena nueva" ValorUnitario="20">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            <cfdi:Concepto ClaveProdServ="40101815" NoIdentificacion="C1000" Cantidad="3"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Calentador" ValorUnitario="30">
              <cfdi:Impuestos>
                <cfdi:Traslados>
                  <cfdi:Traslado Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" />
                </cfdi:Traslados>
              </cfdi:Impuestos>
            </cfdi:Concepto>
            """);

        var oldDraftId = DraftIdFrom(await UploadAsync(client, original));
        var apply = await PostFormAsync(client, $"/Facturas/ApplyFactor/{oldDraftId}", $"/Facturas/Edit/{oldDraftId}", new()
        {
            ["applyFactor"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, apply.StatusCode);

        var token = await HtmlTest.TokenAsync(client, $"/Facturas/Edit/{oldDraftId}");
        using var content = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new ByteArrayContent(Encoding.UTF8.GetBytes(replacement)), "file", "replacement.xml" },
        };
        var reload = await client.PostAsync($"/Facturas/ReloadCfdi/{oldDraftId}", content);

        Assert.Equal(HttpStatusCode.Redirect, reload.StatusCode);
        var newDraftId = int.Parse(Regex.Match(reload.Headers.Location!.ToString(), @"/Facturas/Edit/(\d+)").Groups[1].Value);
        Assert.NotEqual(oldDraftId, newDraftId);

        var oldEditor = await client.GetAsync($"/Facturas/Edit/{oldDraftId}");
        Assert.Equal(HttpStatusCode.NotFound, oldEditor.StatusCode);

        var newDraft = await GetDraftAsync(factory, newDraftId);
        Assert.False(newDraft.IsFactorApplied);
        Assert.Equal(2, newDraft.Concepts.Count);
        Assert.Contains(newDraft.Concepts, concept => concept.Description == "Antena nueva");
        Assert.Contains(newDraft.Concepts, concept => concept.Description == "Calentador");

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{newDraftId}"));
        Assert.Contains("Se descartó el borrador anterior.", html);
        Assert.Contains("Aplicar el <strong>Factor 1.35</strong>", html);
    }

    private static string BuildCfdi(string concepts) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" Version="4.0" TipoDeComprobante="I">
          <cfdi:Conceptos>{concepts}</cfdi:Conceptos>
        </cfdi:Comprobante>
        """;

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

    private static int DraftIdFrom(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var match = Regex.Match(response.Headers.Location!.ToString(), @"/Facturas/Edit/(\d+)");
        Assert.True(match.Success, "La carga debe redirigir al editor del borrador.");
        return int.Parse(match.Groups[1].Value);
    }

    private static async Task<int> CreateDraftAsync(HttpClient client)
    {
        var response = await PostFormAsync(client, "/Facturas/Create", "/Facturas", []);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return int.Parse(Regex.Match(response.Headers.Location!.ToString(), @"/Facturas/Edit/(\d+)").Groups[1].Value);
    }

    private static async Task AddConceptAsync(
        HttpClient client,
        int draftId,
        int productoId,
        string quantity,
        string unitValue)
    {
        var response = await PostFormAsync(client, $"/Facturas/AddConcept/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["NewConcept.ProductoId"] = productoId.ToString(),
            ["NewConcept.Quantity"] = quantity,
            ["NewConcept.UnitValue"] = unitValue,
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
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

    private static async Task<DraftInvoice> GetDraftAsync(FacturasWebFactory factory, int draftId)
    {
        using var scope = factory.Services.CreateScope();
        var draft = await scope.ServiceProvider.GetRequiredService<IDraftInvoiceRepository>().GetAsync(draftId);
        Assert.NotNull(draft);
        return draft;
    }
}
