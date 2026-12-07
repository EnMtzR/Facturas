namespace Facturas.Domain.Emisores;

/// <summary>
/// El emisor de las facturas. Sus datos se capturan una vez y se reutilizan en cada factura.
/// </summary>
public sealed class Emisor
{
    public const int MaxRfcLength = 13;

    public const int MaxLegalNameLength = 254;

    public const int PostalCodeLength = 5;

    public const int MaxSerieLength = 25;

    public int Id { get; private set; }

    public string Rfc { get; private set; } = string.Empty;

    public string LegalName { get; private set; } = string.Empty;

    public string RegimenFiscal { get; private set; } = string.Empty;

    public string ExpeditionPostalCode { get; private set; } = string.Empty;

    public string Serie { get; private set; } = string.Empty;

    private Emisor()
    {
    }

    public static Result<Emisor> Create(EmisorData data)
    {
        var emisor = new Emisor();
        var errors = emisor.Update(data);
        return errors.Count == 0 ? Result<Emisor>.Success(emisor) : Result<Emisor>.Failure(errors);
    }

    /// <summary>
    /// Valida y aplica los datos. Si hay errores, el emisor conserva sus valores anteriores.
    /// </summary>
    public IReadOnlyList<ValidationError> Update(EmisorData data)
    {
        var normalized = EmisorValidator.Normalize(data);
        var errors = EmisorValidator.Validate(normalized);
        if (errors.Count > 0)
        {
            return errors;
        }

        Rfc = normalized.Rfc;
        LegalName = normalized.LegalName;
        RegimenFiscal = normalized.RegimenFiscal;
        ExpeditionPostalCode = normalized.ExpeditionPostalCode;
        Serie = normalized.Serie;
        return errors;
    }
}
