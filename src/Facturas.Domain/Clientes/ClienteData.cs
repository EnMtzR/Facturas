namespace Facturas.Domain.Clientes;

/// <summary>
/// Datos fiscales capturables del <see cref="Cliente"/>, tal como llegan del formulario.
/// </summary>
public sealed record ClienteData(
    string Rfc,
    string LegalName,
    string PostalCode,
    string RegimenFiscal,
    string UsoCfdi,
    string Email);
