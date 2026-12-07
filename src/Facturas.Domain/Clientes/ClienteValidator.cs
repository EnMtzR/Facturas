using System.Net.Mail;
using Facturas.Domain.Common;
using Facturas.Domain.Emisores;

namespace Facturas.Domain.Clientes;

internal static class ClienteValidator
{
    public static ClienteData Normalize(ClienteData data) => new(
        (data.Rfc ?? string.Empty).Trim().ToUpperInvariant(),
        (data.LegalName ?? string.Empty).Trim(),
        (data.PostalCode ?? string.Empty).Trim(),
        (data.RegimenFiscal ?? string.Empty).Trim(),
        (data.UsoCfdi ?? string.Empty).Trim().ToUpperInvariant(),
        (data.Email ?? string.Empty).Trim());

    public static IReadOnlyList<ValidationError> Validate(ClienteData data)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrEmpty(data.Rfc))
        {
            errors.Add(new(nameof(Cliente.Rfc), "El RFC es obligatorio."));
        }
        else if (!RfcValidator.IsValid(data.Rfc))
        {
            errors.Add(new(nameof(Cliente.Rfc), "El RFC no tiene un formato válido."));
        }

        if (string.IsNullOrEmpty(data.LegalName))
        {
            errors.Add(new(nameof(Cliente.LegalName), "La razón social es obligatoria."));
        }
        else if (data.LegalName.Length > Cliente.MaxLegalNameLength)
        {
            errors.Add(new(nameof(Cliente.LegalName), $"La razón social no debe exceder {Cliente.MaxLegalNameLength} caracteres."));
        }

        if (string.IsNullOrEmpty(data.PostalCode))
        {
            errors.Add(new(nameof(Cliente.PostalCode), "El código postal es obligatorio."));
        }
        else if (data.PostalCode.Length != Cliente.PostalCodeLength || !data.PostalCode.All(char.IsAsciiDigit))
        {
            errors.Add(new(nameof(Cliente.PostalCode), "El código postal debe tener 5 dígitos."));
        }

        if (string.IsNullOrEmpty(data.RegimenFiscal))
        {
            errors.Add(new(nameof(Cliente.RegimenFiscal), "El régimen fiscal es obligatorio."));
        }
        else if (!RegimenFiscalCatalog.Codes.Contains(data.RegimenFiscal))
        {
            errors.Add(new(nameof(Cliente.RegimenFiscal), "El régimen fiscal no es válido."));
        }

        if (string.IsNullOrEmpty(data.UsoCfdi))
        {
            errors.Add(new(nameof(Cliente.UsoCfdi), "El uso de CFDI es obligatorio."));
        }
        else if (!UsoCfdiCatalog.Codes.Contains(data.UsoCfdi))
        {
            errors.Add(new(nameof(Cliente.UsoCfdi), "El uso de CFDI no es válido."));
        }

        if (data.Email.Length > Cliente.MaxEmailLength)
        {
            errors.Add(new(nameof(Cliente.Email), $"El correo no debe exceder {Cliente.MaxEmailLength} caracteres."));
        }
        else if (data.Email.Length > 0 && !MailAddress.TryCreate(data.Email, out _))
        {
            errors.Add(new(nameof(Cliente.Email), "El correo no tiene un formato válido."));
        }

        return errors;
    }
}
