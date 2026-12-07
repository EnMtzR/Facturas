using Facturas.Domain.Clientes;

namespace Facturas.Domain.Tests.Clientes;

public class ClienteTests
{
    private static ClienteData ValidData() => new(
        Rfc: "XAXX010101000",
        LegalName: "Comercializadora del Valle, S.A. de C.V.",
        PostalCode: "64000",
        RegimenFiscal: "601",
        UsoCfdi: "G03",
        Email: "cliente@example.com");

    [Fact]
    public void Create_with_valid_data_keeps_every_field()
    {
        var result = Cliente.Create(ValidData());

        Assert.True(result.IsSuccess);
        var cliente = result.Value!;
        Assert.Equal("XAXX010101000", cliente.Rfc);
        Assert.Equal("Comercializadora del Valle, S.A. de C.V.", cliente.LegalName);
        Assert.Equal("64000", cliente.PostalCode);
        Assert.Equal("601", cliente.RegimenFiscal);
        Assert.Equal("G03", cliente.UsoCfdi);
        Assert.Equal("cliente@example.com", cliente.Email);
    }

    [Fact]
    public void Create_normalizes_rfc_uso_cfdi_and_trims_fields()
    {
        var result = Cliente.Create(ValidData() with
        {
            Rfc = "  xaxx010101000 ",
            LegalName = "  Comercializadora del Valle  ",
            PostalCode = " 64000 ",
            RegimenFiscal = " 601 ",
            UsoCfdi = " g03 ",
            Email = " cliente@example.com ",
        });

        Assert.True(result.IsSuccess);
        var cliente = result.Value!;
        Assert.Equal("XAXX010101000", cliente.Rfc);
        Assert.Equal("Comercializadora del Valle", cliente.LegalName);
        Assert.Equal("64000", cliente.PostalCode);
        Assert.Equal("601", cliente.RegimenFiscal);
        Assert.Equal("G03", cliente.UsoCfdi);
        Assert.Equal("cliente@example.com", cliente.Email);
    }

    [Fact]
    public void Create_allows_an_empty_email()
    {
        var result = Cliente.Create(ValidData() with { Email = "" });

        Assert.True(result.IsSuccess);
        Assert.Equal("", result.Value!.Email);
    }

    [Fact]
    public void Create_rejects_an_email_with_invalid_format()
    {
        var result = Cliente.Create(ValidData() with { Email = "no-es-un-correo" });

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(Cliente.Email), error.Field);
        Assert.Equal("El correo no tiene un formato válido.", error.Message);
    }

    [Theory]
    [InlineData("ABC12010AB1")]
    [InlineData("AB120101AB1")]
    [InlineData("ABC991332AB1")]
    [InlineData("ABC120230AB1")]
    public void Create_rejects_an_rfc_with_invalid_format(string rfc)
    {
        var result = Cliente.Create(ValidData() with { Rfc = rfc });

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(Cliente.Rfc), error.Field);
        Assert.Equal("El RFC no tiene un formato válido.", error.Message);
    }

    [Fact]
    public void Create_reports_every_empty_required_field_by_name()
    {
        var result = Cliente.Create(new ClienteData("", " ", "", "", "", ""));

        Assert.False(result.IsSuccess);
        Assert.Collection(
            result.Errors,
            e => Assert.Equal((nameof(Cliente.Rfc), "El RFC es obligatorio."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Cliente.LegalName), "La razón social es obligatoria."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Cliente.PostalCode), "El código postal es obligatorio."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Cliente.RegimenFiscal), "El régimen fiscal es obligatorio."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Cliente.UsoCfdi), "El uso de CFDI es obligatorio."), (e.Field, e.Message)));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("6400")]
    [InlineData("640001")]
    public void Create_rejects_a_postal_code_that_is_not_five_digits(string postalCode)
    {
        var result = Cliente.Create(ValidData() with { PostalCode = postalCode });

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(Cliente.PostalCode), error.Field);
        Assert.Equal("El código postal debe tener 5 dígitos.", error.Message);
    }

    [Fact]
    public void Create_rejects_unknown_regimen_fiscal_and_uso_cfdi()
    {
        var result = Cliente.Create(ValidData() with { RegimenFiscal = "999", UsoCfdi = "ZZZ" });

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, e =>
            e.Field == nameof(Cliente.RegimenFiscal) &&
            e.Message == "El régimen fiscal no es válido.");
        Assert.Contains(result.Errors, e =>
            e.Field == nameof(Cliente.UsoCfdi) &&
            e.Message == "El uso de CFDI no es válido.");
    }

    [Fact]
    public void Update_with_invalid_data_keeps_the_previous_values()
    {
        var cliente = Cliente.Create(ValidData()).Value!;

        var errors = cliente.Update(ValidData() with { Rfc = "INVALIDO", LegalName = "Otra empresa" });

        Assert.NotEmpty(errors);
        Assert.Equal("XAXX010101000", cliente.Rfc);
        Assert.Equal("Comercializadora del Valle, S.A. de C.V.", cliente.LegalName);
    }
}
