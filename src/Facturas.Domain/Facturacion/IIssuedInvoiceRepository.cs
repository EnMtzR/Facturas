namespace Facturas.Domain.Facturacion;

/// <summary>
/// Puerto de persistencia de las Facturas emitidas.
/// </summary>
public interface IIssuedInvoiceRepository
{
    Task<IReadOnlyList<IssuedInvoice>> ListAsync(CancellationToken cancellationToken = default);

    Task<IssuedInvoice?> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca una Factura emitida por su UUID. Sirve para que la resolución de un timbrado
    /// incierto no registre dos veces la misma Factura si la aplicación se reinició a medias.
    /// </summary>
    Task<IssuedInvoice?> GetByUuidAsync(string uuid, CancellationToken cancellationToken = default);

    Task AddAsync(IssuedInvoice invoice, CancellationToken cancellationToken = default);

    /// <summary>
    /// Guarda los cambios de una Factura emitida, por ejemplo el resultado de su Envío por correo.
    /// </summary>
    Task SaveAsync(IssuedInvoice invoice, CancellationToken cancellationToken = default);
}
