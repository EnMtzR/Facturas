using Facturas.Domain;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;

namespace Facturas.Web.Facturacion;

/// <summary>
/// Convierte los Conceptos de un CFDI de origen en Productos del catálogo y en un
/// Borrador de factura. Los Productos se identifican por su SKU: los nuevos se crean
/// y los existentes se actualizan sin duplicarse (ver ADR-0001).
/// </summary>
public sealed class CfdiImportService(
    IProductoRepository productoRepository,
    IDraftInvoiceRepository draftRepository)
{
    public async Task<Result<DraftInvoice>> ImportAsync(
        IReadOnlyList<SourceConcept> concepts,
        CancellationToken cancellationToken = default)
    {
        var productos = new Dictionary<string, Producto>(StringComparer.Ordinal);
        foreach (var concept in concepts)
        {
            var data = new ProductoData(
                concept.Sku,
                concept.ProductSatKey,
                concept.UnitKey,
                concept.Description,
                concept.Unit);

            if (productos.TryGetValue(concept.Sku, out var repeated))
            {
                var repeatedErrors = repeated.Update(data);
                if (repeatedErrors.Count > 0)
                {
                    return Result<DraftInvoice>.Failure(repeatedErrors);
                }

                continue;
            }

            var existing = await productoRepository.GetBySkuAsync(concept.Sku, cancellationToken);
            if (existing is null)
            {
                var created = Producto.Create(data);
                if (!created.IsSuccess)
                {
                    return Result<DraftInvoice>.Failure(created.Errors);
                }

                productos[concept.Sku] = created.Value!;
                continue;
            }

            var errors = existing.Update(data);
            if (errors.Count > 0)
            {
                return Result<DraftInvoice>.Failure(errors);
            }

            productos[concept.Sku] = existing;
        }

        var draft = await draftRepository.CreateAsync(cancellationToken);
        foreach (var concept in concepts)
        {
            var added = draft.AddConcept(new DraftConceptData(
                concept.ProductSatKey,
                concept.UnitKey,
                concept.Description,
                concept.Quantity,
                concept.UnitValue,
                concept.TaxRate,
                concept.Unit));

            if (!added.IsSuccess)
            {
                await draftRepository.DeleteAsync(draft.Id, cancellationToken);
                return Result<DraftInvoice>.Failure(added.Errors);
            }
        }

        foreach (var producto in productos.Values)
        {
            await productoRepository.SaveAsync(producto, cancellationToken);
        }

        await draftRepository.SaveAsync(draft, cancellationToken);
        return Result<DraftInvoice>.Success(draft);
    }
}
