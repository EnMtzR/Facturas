using Facturas.Domain;
using Facturas.Domain.Configuracion;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;

namespace Facturas.Web.Facturacion;

/// <summary>
/// Convierte los Conceptos de un CFDI de origen en Productos del catálogo y en un
/// Borrador de factura. Los Productos se identifican por su SKU: los nuevos se crean
/// y los existentes se actualizan sin duplicarse (ver ADR-0001). Los Conceptos de
/// Productos en Lista negra no entran al Borrador y se informan como retirados.
/// </summary>
public sealed class CfdiImportService(
    IProductoRepository productoRepository,
    IDraftInvoiceRepository draftRepository,
    IFactorRepository factorRepository)
{
    public async Task<Result<CfdiImportResult>> ImportAsync(
        SourceCfdi source,
        CancellationToken cancellationToken = default)
    {
        var concepts = source.Concepts;
        var existingProducts = new Dictionary<string, Producto?>(StringComparer.Ordinal);
        var draftConcepts = new List<SourceConcept>();
        var retiredConcepts = new List<RetiredConcept>();

        foreach (var concept in concepts)
        {
            if (!existingProducts.TryGetValue(concept.Sku, out var existing))
            {
                existing = await productoRepository.GetBySkuAsync(concept.Sku, cancellationToken);
                existingProducts[concept.Sku] = existing;
            }

            if (existing is { IsBlacklisted: true })
            {
                retiredConcepts.Add(new RetiredConcept(concept.Sku, concept.Description));
                continue;
            }

            draftConcepts.Add(concept);
        }

        // Valida los Conceptos que sí entran al Borrador antes de tocar Productos: si una
        // tasa o cantidad es inválida, la carga falla sin dejar cambios parciales en el
        // catálogo. Los datos propios del Concepto retirado no bloquean la carga.
        var validationDraft = DraftInvoice.Create(DateTime.Now);
        foreach (var concept in draftConcepts)
        {
            var check = validationDraft.AddConcept(concept.ToDraftConceptData());
            if (!check.IsSuccess)
            {
                return Result<CfdiImportResult>.Failure(check.Errors);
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
                    return Result<CfdiImportResult>.Failure(repeatedErrors);
                }

                continue;
            }

            var existing = existingProducts[concept.Sku];
            if (existing is null)
            {
                var created = Producto.Create(data);
                if (!created.IsSuccess)
                {
                    return Result<CfdiImportResult>.Failure(created.Errors);
                }

                products[concept.Sku] = created.Value!;
                continue;
            }

            var errors = existing.Update(KeepUnitIfMissing(data, existing));
            if (errors.Count > 0)
            {
                return Result<CfdiImportResult>.Failure(errors);
            }

            products[concept.Sku] = existing;
        }

        // El Factor vigente se guarda en el borrador para que un cambio posterior en la
        // configuración solo afecte a los borradores nuevos. Sin configuración queda nulo y
        // el borrador no ofrece la casilla hasta que se configure.
        var factor = (await factorRepository.GetAsync(cancellationToken))?.Value;
        var draft = await draftRepository.CreateAsync(
            DraftOrigin.Cfdi,
            factor,
            source.Uuid,
            useCfdi: null,
            cancellationToken);
        foreach (var concept in draftConcepts)
        {
            var added = draft.AddConcept(concept.ToDraftConceptData());
            if (!added.IsSuccess)
            {
                await draftRepository.DeleteAsync(draft.Id, cancellationToken);
                return Result<CfdiImportResult>.Failure(added.Errors);
            }
        }

        foreach (var product in products.Values)
        {
            await productoRepository.SaveAsync(product, cancellationToken);
        }

        await draftRepository.SaveAsync(draft, cancellationToken);
        return Result<CfdiImportResult>.Success(new CfdiImportResult(draft, retiredConcepts));
    }

    /// <summary>
    /// El CFDI no siempre trae la Unidad escrita. Si viene vacía, se conserva la que ya
    /// tenía el Producto en lugar de borrarla.
    /// </summary>
    private static ProductoData KeepUnitIfMissing(ProductoData data, Producto product) =>
        data.Unit.Length > 0 ? data : data with { Unit = product.Unit };
}
