using Facturas.Domain.Common;

namespace Facturas.Domain.Emisores;

internal static class EmisorValidator
{
    public static EmisorData Normalize(EmisorData data) => new(
        (data.Rfc ?? string.Empty).Trim().ToUpperInvariant(),
        (data.LegalName ?? string.Empty).Trim(),
        (data.RegimenFiscal ?? string.Empty).Trim(),
        (data.ExpeditionPostalCode ?? string.Empty).Trim(),
        (data.Serie ?? string.Empty).Trim());

    public static IReadOnlyList<ValidationError> Validate(EmisorData data)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrEmpty(data.Rfc))
        {
            errors.Add(new(nameof(Emisor.Rfc), "El RFC es obligatorio."));
        }
        else if (!RfcValidator.IsValid(data.Rfc))
        {
            errors.Add(new(nameof(Emisor.Rfc), "El RFC no tiene un formato válido."));
        }

        if (string.IsNullOrEmpty(data.LegalName))
        {
            errors.Add(new(nameof(Emisor.LegalName), "La razón social es obligatoria."));
        }
        else if (data.LegalName.Length > Emisor.MaxLegalNameLength)
        {
            errors.Add(new(nameof(Emisor.LegalName), $"La razón social no debe exceder {Emisor.MaxLegalNameLength} caracteres."));
        }

        if (string.IsNullOrEmpty(data.RegimenFiscal))
        {
            errors.Add(new(nameof(Emisor.RegimenFiscal), "El régimen fiscal es obligatorio."));
        }
        else if (!RegimenFiscalCatalog.Codes.Contains(data.RegimenFiscal))
        {
            errors.Add(new(nameof(Emisor.RegimenFiscal), "El régimen fiscal no es válido."));
        }

        if (string.IsNullOrEmpty(data.ExpeditionPostalCode))
        {
            errors.Add(new(nameof(Emisor.ExpeditionPostalCode), "El código postal de expedición es obligatorio."));
        }
        else if (data.ExpeditionPostalCode.Length != Emisor.PostalCodeLength ||
                 !data.ExpeditionPostalCode.All(char.IsAsciiDigit))
        {
            errors.Add(new(nameof(Emisor.ExpeditionPostalCode), "El código postal de expedición debe tener 5 dígitos."));
        }

        if (data.Serie.Length > Emisor.MaxSerieLength)
        {
            errors.Add(new(nameof(Emisor.Serie), $"La serie no debe exceder {Emisor.MaxSerieLength} caracteres."));
        }

        return errors;
    }
}
