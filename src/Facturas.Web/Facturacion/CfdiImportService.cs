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
        // Valida todos los Conceptos antes de tocar Productos: si una tasa o cantidad
        // es inválida, la carga falla sin dejar cambios parciales en el catálogo.
        var validationDraft = DraftInvoice.Create(DateTime.Now);
        foreach (var concept in concepts)
        {
            var check = validationDraft.AddConcept(concept.ToDraftConceptData());
            if (!check.IsSuccess)
            {
                return Result<DraftInvoice>.Failure(check.Errors);
            }
        }

        var products = new Dictionary<string, Producto>(StringComparer.Ordinal);
        foreach (var concept in concepts)
        {
            var data = concept.ToProductoData();

            if (products.TryGetValue(concept.Sku, out var repeated))
            {
                var repeatedErrors = repeated.Update(KeepUnitIfMissing(data, repeated));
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

                products[concept.Sku] = created.Value!;
                continue;
            }

            var errors = existing.Update(KeepUnitIfMissing(data, existing));
            if (errors.Count > 0)
            {
                return Result<DraftInvoice>.Failure(errors);
            }

            products[concept.Sku] = existing;
        }

        var draft = await draftRepository.CreateAsync(cancellationToken);
        foreach (var concept in concepts)
        {
            var added = draft.AddConcept(concept.ToDraftConceptData());
            if (!added.IsSuccess)
            {
                await draftRepository.DeleteAsync(draft.Id, cancellationToken);
                return Result<DraftInvoice>.Failure(added.Errors);
            }
        }

        foreach (var product in products.Values)
        {
            await productoRepository.SaveAsync(product, cancellationToken);
        }

        await draftRepository.SaveAsync(draft, cancellationToken);
        return Result<DraftInvoice>.Success(draft);
    }

    /// <summary>
    /// El CFDI no siempre trae la Unidad escrita. Si viene vacía, se conserva la que ya
    /// tenía el Producto en lugar de borrarla.
    /// </summary>
    private static ProductoData KeepUnitIfMissing(ProductoData data, Producto product) =>
        data.Unit.Length > 0 ? data : data with { Unit = product.Unit };
}
