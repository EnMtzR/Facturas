namespace Facturas.Domain.Clientes;

/// <summary>
/// La persona física o moral a la que se factura. Al emitir, juega el papel de Receptor.
/// </summary>
public sealed class Cliente
{
    public const int MaxRfcLength = 13;

    public const int MaxLegalNameLength = 254;

    public const int PostalCodeLength = 5;

    public const int MaxEmailLength = 254;

    public int Id { get; private set; }

    public string Rfc { get; private set; } = string.Empty;

    public string LegalName { get; private set; } = string.Empty;

    public string PostalCode { get; private set; } = string.Empty;

    public string RegimenFiscal { get; private set; } = string.Empty;

    public string UsoCfdi { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    private Cliente()
    {
    }

    public static Result<Cliente> Create(ClienteData data)
    {
        var cliente = new Cliente();
        var errors = cliente.Update(data);
        return errors.Count == 0 ? Result<Cliente>.Success(cliente) : Result<Cliente>.Failure(errors);
    }

    /// <summary>
    /// Valida y aplica los datos. Si hay errores, el cliente conserva sus valores anteriores.
    /// </summary>
    public IReadOnlyList<ValidationError> Update(ClienteData data)
    {
        var normalized = ClienteValidator.Normalize(data);
        var errors = ClienteValidator.Validate(normalized);
        if (errors.Count > 0)
        {
            return errors;
        }

        Rfc = normalized.Rfc;
        LegalName = normalized.LegalName;
        PostalCode = normalized.PostalCode;
        RegimenFiscal = normalized.RegimenFiscal;
        UsoCfdi = normalized.UsoCfdi;
        Email = normalized.Email;
        return errors;
    }
}
