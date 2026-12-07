using Facturas.Domain.Emisores;

namespace Facturas.Domain.Tests.Emisores;

public class EmisorTests
{
    private static EmisorData ValidData() => new(
        Rfc: "ABC120101AB1",
        LegalName: "Distribuidora del Norte, S.A. de C.V.",
        RegimenFiscal: "601",
        ExpeditionPostalCode: "64000",
        Serie: "F");

    [Fact]
    public void Create_with_valid_data_keeps_every_field()
    {
        var result = Emisor.Create(ValidData());

        Assert.True(result.IsSuccess);
        var emisor = result.Value!;
        Assert.Equal("ABC120101AB1", emisor.Rfc);
        Assert.Equal("Distribuidora del Norte, S.A. de C.V.", emisor.LegalName);
        Assert.Equal("601", emisor.RegimenFiscal);
        Assert.Equal("64000", emisor.ExpeditionPostalCode);
        Assert.Equal("F", emisor.Serie);
    }

    [Fact]
    public void Create_normalizes_rfc_and_trims_fields()
    {
        var result = Emisor.Create(ValidData() with
        {
            Rfc = "  abc120101ab1 ",
            LegalName = "  Distribuidora del Norte  ",
            RegimenFiscal = " 601 ",
            ExpeditionPostalCode = " 64000 ",
            Serie = " F ",
        });

        Assert.True(result.IsSuccess);
        var emisor = result.Value!;
        Assert.Equal("ABC120101AB1", emisor.Rfc);
        Assert.Equal("Distribuidora del Norte", emisor.LegalName);
        Assert.Equal("601", emisor.RegimenFiscal);
        Assert.Equal("64000", emisor.ExpeditionPostalCode);
        Assert.Equal("F", emisor.Serie);
    }

    [Theory]
    [InlineData("ABC12010AB1")]
    [InlineData("ABC120101AB12")]
    [InlineData("AB120101AB1")]
    [InlineData("ABC120101AB-")]
    [InlineData("ABC120101AB1X")]
    [InlineData("ABC991332AB1")]
    [InlineData("ABC120230AB1")]
    public void Create_rejects_an_rfc_with_invalid_format(string rfc)
    {
        var result = Emisor.Create(ValidData() with { Rfc = rfc });

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(Emisor.Rfc), error.Field);
        Assert.Equal("El RFC no tiene un formato válido.", error.Message);
    }

    [Fact]
    public void Create_accepts_february_29_in_the_rfc_date()
    {
        var result = Emisor.Create(ValidData() with { Rfc = "ABC000229AB1" });

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_reports_every_empty_required_field_by_name()
    {
        var result = Emisor.Create(new EmisorData("", " ", "", " ", ""));

        Assert.False(result.IsSuccess);
        Assert.Collection(
            result.Errors,
            e => Assert.Equal((nameof(Emisor.Rfc), "El RFC es obligatorio."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Emisor.LegalName), "La razón social es obligatoria."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Emisor.RegimenFiscal), "El régimen fiscal es obligatorio."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Emisor.ExpeditionPostalCode), "El código postal de expedición es obligatorio."), (e.Field, e.Message)));
    }

    [Fact]
    public void Create_allows_an_empty_serie()
    {
        var result = Emisor.Create(ValidData() with { Serie = "" });

        Assert.True(result.IsSuccess);
        Assert.Equal("", result.Value!.Serie);
    }

    [Theory]
    [InlineData("abc", "abc")]
    [InlineData("6400", "600")]
    [InlineData("640001", "999")]
    public void Create_rejects_invalid_postal_code_and_regimen(string expeditionPostalCode, string regimenFiscal)
    {
        var result = Emisor.Create(ValidData() with
        {
            ExpeditionPostalCode = expeditionPostalCode,
            RegimenFiscal = regimenFiscal,
        });

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, e =>
            e.Field == nameof(Emisor.ExpeditionPostalCode) &&
            e.Message == "El código postal de expedición debe tener 5 dígitos.");
        Assert.Contains(result.Errors, e =>
            e.Field == nameof(Emisor.RegimenFiscal) &&
            e.Message == "El régimen fiscal no es válido.");
    }

    [Theory]
    [InlineData("609")]
    [InlineData("628")]
    [InlineData("629")]
    [InlineData("630")]
    public void Create_accepts_every_regimen_in_the_sat_catalog(string regimenFiscal)
    {
        var result = Emisor.Create(ValidData() with { RegimenFiscal = regimenFiscal });

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Update_with_invalid_data_keeps_the_previous_values()
    {
        var emisor = Emisor.Create(ValidData()).Value!;

        var errors = emisor.Update(ValidData() with { Rfc = "INVALIDO", LegalName = "Otra empresa" });

        Assert.NotEmpty(errors);
        Assert.Equal("ABC120101AB1", emisor.Rfc);
        Assert.Equal("Distribuidora del Norte, S.A. de C.V.", emisor.LegalName);
    }
}
