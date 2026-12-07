using System.Text.RegularExpressions;

namespace Facturas.Domain.Emisores;

internal static class EmisorValidator
{
    private static readonly Regex RfcFormat = new(
        "^[A-ZÑ&]{3,4}\\d{6}[A-Z0-9]{3}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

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
        else if (!RfcFormat.IsMatch(data.Rfc) || !HasValidDatePart(data.Rfc))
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

    /// <summary>
    /// El RFC lleva YYMMDD en las posiciones 4-9 (persona moral) o 5-10 (persona física).
    /// </summary>
    private static bool HasValidDatePart(string rfc)
    {
        var dateStart = rfc.Length == 12 ? 3 : 4;
        var month = int.Parse(rfc.AsSpan(dateStart + 2, 2));
        var day = int.Parse(rfc.AsSpan(dateStart + 4, 2));

        if (month is < 1 or > 12)
        {
            return false;
        }

        // El año de dos dígitos no define el siglo; se usa un año bisiesto para admitir el 29 de febrero.
        return day >= 1 && day <= DateTime.DaysInMonth(2000, month);
    }
}
