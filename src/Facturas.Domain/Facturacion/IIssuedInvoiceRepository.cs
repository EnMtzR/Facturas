namespace Facturas.Domain.Facturacion;

/// <summary>
/// Puerto de persistencia de las Facturas emitidas.
/// </summary>
public interface IIssuedInvoiceRepository
{
    Task<IReadOnlyList<IssuedInvoice>> ListAsync(CancellationToken cancellationToken = default);

    Task<IssuedInvoice?> GetAsync(int id, CancellationToken cancellationToken = default);

    Task AddAsync(IssuedInvoice invoice, CancellationToken cancellationToken = default);
}
