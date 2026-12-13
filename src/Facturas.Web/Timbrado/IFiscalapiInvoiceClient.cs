using Fiscalapi.Common;
using Fiscalapi.Models;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Las operaciones del SDK oficial que el adaptador necesita. Aislarlas permite probar
/// el adaptador sin red y sin depender de la superficie completa del SDK.
/// </summary>
public interface IFiscalapiInvoiceClient
{
    /// <summary>
    /// Crea (timbra) la Factura. La llave de idempotencia viaja en la cabecera del SDK y
    /// permite recuperar el resultado original sin timbrar dos veces.
    /// </summary>
    Task<ApiResponse<Invoice>> CreateAsync(Invoice invoice, string idempotencyKey);

    /// <summary>
    /// Lista Facturas ya timbradas para buscar una por Receptor y rango de fechas.
    /// </summary>
    Task<ApiResponse<PagedList<Invoice>>> GetListAsync(InvoiceListFilters filters);

    Task<ApiResponse<FileResponse>> GetXmlAsync(string invoiceId);

    Task<ApiResponse<FileResponse>> GetPdfAsync(CreatePdfRequest request);

    /// <summary>
    /// Envía por correo una Factura ya timbrada.
    /// </summary>
    Task<ApiResponse<bool>> SendAsync(SendInvoiceRequest request);

    /// <summary>
    /// Pide la cancelación al SAT. Fiscalapi firma con el CSD de su panel.
    /// </summary>
    Task<ApiResponse<CancelInvoiceResponse>> CancelAsync(CancelInvoiceRequest request);

    /// <summary>
    /// Consulta directamente al SAT el estado de una Factura.
    /// </summary>
    Task<ApiResponse<InvoiceStatusResponse>> GetStatusAsync(InvoiceStatusRequest request);
}
