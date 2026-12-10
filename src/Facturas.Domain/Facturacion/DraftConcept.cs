using Facturas.Domain.Common;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Una partida del <see cref="DraftInvoice"/>: clave de producto SAT, clave de unidad,
/// cantidad, valor unitario e impuestos.
/// </summary>
public sealed class DraftConcept
{
    public const int MaxDescriptionLength = 1000;

    public const int MaxUnitLength = 100;

    public const decimal DefaultTaxRate = 0.16m;

    public const string QuantityError = "La cantidad debe ser mayor que cero.";

    public const string UnitValueError = "El valor unitario no puede ser negativo.";

    public Guid Id { get; private set; }

    public string ProductSatKey { get; private set; } = string.Empty;

    public string UnitKey { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public string Unit { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitValue { get; private set; }

    /// <summary>
    /// Valor unitario con el que el Concepto entró al borrador, antes de aplicar el Factor.
    /// Una edición manual del valor unitario lo reemplaza.
    /// </summary>
    public decimal OriginalUnitValue { get; private set; }

    public decimal TaxRate { get; private set; }

    /// <summary>
    /// Importe de la partida: cantidad por valor unitario, redondeado a dos decimales.
    /// </summary>
    public decimal Amount => Money.Round(Quantity * UnitValue);

    /// <summary>
    /// Impuesto de la partida: importe por tasa, redondeado a dos decimales.
    /// </summary>
    public decimal Tax => Money.Round(Amount * TaxRate);

    private DraftConcept()
    {
    }

    internal static Result<DraftConcept> Create(DraftConceptData data)
    {
        var line = new DraftConcept { Id = Guid.NewGuid(), TaxRate = DefaultTaxRate };
        var errors = line.Update(data);
        return errors.Count == 0 ? Result<DraftConcept>.Success(line) : Result<DraftConcept>.Failure(errors);
    }

    internal static DraftConcept Restore(DraftConceptState state) => new()
    {
        Id = state.Id,
        ProductSatKey = state.ProductSatKey,
        UnitKey = state.UnitKey,
        Description = state.Description,
        Unit = state.Unit,
        Quantity = state.Quantity,
        UnitValue = state.UnitValue,
        OriginalUnitValue = state.OriginalUnitValue,
        TaxRate = state.TaxRate,
    };

    /// <summary>
    /// Valida y aplica los datos. Si hay errores, la partida conserva sus valores anteriores.
    /// </summary>
    internal IReadOnlyList<ValidationError> Update(DraftConceptData data, bool keepOriginalUnitValue = false)
    {
        var normalized = Normalize(data);
        var errors = Validate(normalized);
        if (errors.Count > 0)
        {
            return errors;
        }

        ProductSatKey = normalized.ProductSatKey;
        UnitKey = normalized.UnitKey;
        Description = normalized.Description;
        Unit = normalized.Unit;
        Quantity = normalized.Quantity;
        UnitValue = normalized.UnitValue;
        if (!keepOriginalUnitValue)
        {
            OriginalUnitValue = normalized.UnitValue;
        }

        TaxRate = normalized.TaxRate;
        return errors;
    }

    /// <summary>
    /// Aplica el Factor sobre el valor unitario original del Concepto.
    /// </summary>
    internal void ApplyFactor(decimal factor) => UnitValue = FactorCalculator.Apply(OriginalUnitValue, factor);

    private static DraftConceptData Normalize(DraftConceptData data) => new(
        (data.ProductSatKey ?? string.Empty).Trim(),
        (data.UnitKey ?? string.Empty).Trim().ToUpperInvariant(),
        (data.Description ?? string.Empty).Trim(),
        data.Quantity,
        data.UnitValue,
        data.TaxRate,
        (data.Unit ?? string.Empty).Trim());

    private static IReadOnlyList<ValidationError> Validate(DraftConceptData data)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrEmpty(data.ProductSatKey))
        {
            errors.Add(new(nameof(DraftConcept.ProductSatKey), "La clave de producto SAT es obligatoria."));
        }
        else if (data.ProductSatKey.Length != 8 || !data.ProductSatKey.All(char.IsAsciiDigit))
        {
            errors.Add(new(nameof(DraftConcept.ProductSatKey), "La clave de producto SAT debe tener 8 dígitos."));
        }

        if (string.IsNullOrEmpty(data.UnitKey))
        {
            errors.Add(new(nameof(DraftConcept.UnitKey), "La clave de unidad es obligatoria."));
        }

        if (string.IsNullOrEmpty(data.Description))
        {
            errors.Add(new(nameof(DraftConcept.Description), "La descripción es obligatoria."));
        }
        else if (data.Description.Length > MaxDescriptionLength)
        {
            errors.Add(new(nameof(DraftConcept.Description), $"La descripción no debe exceder {MaxDescriptionLength} caracteres."));
        }

        if (data.Unit.Length > MaxUnitLength)
        {
            errors.Add(new(nameof(DraftConcept.Unit), $"La unidad no debe exceder {MaxUnitLength} caracteres."));
        }

        if (data.Quantity <= 0)
        {
            errors.Add(new(nameof(DraftConcept.Quantity), QuantityError));
        }

        if (data.UnitValue < 0)
        {
            errors.Add(new(nameof(DraftConcept.UnitValue), UnitValueError));
        }

        if (data.TaxRate is < 0 or > 1)
        {
            errors.Add(new(nameof(DraftConcept.TaxRate), "La tasa de impuesto debe estar entre 0 y 1."));
        }

        return errors;
    }
}
