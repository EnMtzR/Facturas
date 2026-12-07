namespace Facturas.Domain.Facturacion;

/// <summary>
/// De dónde nació el <see cref="DraftInvoice"/>: de un CFDI de origen o de una captura
/// manual. El Factor solo aplica a los borradores de origen XML.
/// </summary>
public enum DraftOrigin
{
    Manual = 0,
    Cfdi = 1,
}
