using Facturas.Domain.Facturacion;

namespace Facturas.Domain.Tests.Facturacion;

public class FactorApplicationTests
{
    private static readonly DateTime CreatedAt = new(2026, 12, 6, 10, 0, 0);

    [Theory]
    [InlineData(23.706897, 1.35, 32.1)]
    [InlineData(23.793103, 1.35, 32.2)]
    [InlineData(10, 1.35, 13.5)]
    [InlineData(10.005, 1.35, 13.6)]
    public void Applying_the_factor_rounds_the_unit_value_up_to_one_decimal(
        decimal unitValue,
        decimal factor,
        decimal expected)
    {
        Assert.Equal(expected, FactorCalculator.Apply(unitValue, factor));
    }

    [Fact]
    public void The_two_sample_concepts_get_the_unit_value_amount_and_tax_from_the_factor()
    {
        var draft = DraftInvoice.Create(CreatedAt, DraftOrigin.Cfdi, 1.35m);
        var antenna = draft.AddConcept(new DraftConceptData(
            "43221703", "H87", "Antena Para Tv DE PVC Modelo T 3 mts", 6m, 23.706897m, 0.16m)).Value!;
        var heater = draft.AddConcept(new DraftConceptData(
            "40101815", "H87", "Calentador para agua de acero inox. 35 lts ASGA", 180m, 23.793103m, 0.16m)).Value!;

        var result = draft.ApplyFactor();

        Assert.True(result.IsSuccess);
        Assert.Equal(32.1m, antenna.UnitValue);
        Assert.Equal(192.60m, antenna.Amount);
        // El ticket #8 anota 30.74, pero 192.60 × 0.16 = 30.816 y redondea a 30.82.
        Assert.Equal(30.82m, antenna.Tax);
        Assert.Equal(32.2m, heater.UnitValue);
        Assert.Equal(5796.00m, heater.Amount);
        Assert.Equal(927.36m, heater.Tax);
    }

    [Fact]
    public void Without_applying_the_factor_the_origin_unit_value_is_kept()
    {
        var draft = DraftInvoice.Create(CreatedAt, DraftOrigin.Cfdi, 1.35m);
        var antenna = draft.AddConcept(new DraftConceptData(
            "43221703", "H87", "Antena", 6m, 23.706897m, 0.16m)).Value!;

        Assert.False(draft.IsFactorApplied);
        Assert.Equal(23.706897m, antenna.UnitValue);
        Assert.Equal(142.24m, antenna.Amount);
    }

    [Fact]
    public void The_factor_applies_to_every_concept_including_lines_added_by_hand()
    {
        var draft = DraftInvoice.Create(CreatedAt, DraftOrigin.Cfdi, 1.35m);
        draft.AddConcept(new DraftConceptData("43221703", "H87", "Del XML", 6m, 23.706897m, 0.16m));
        var manual = draft.AddConcept(new DraftConceptData("01010101", "H87", "Agregado a mano", 2m, 10m, 0.16m)).Value!;

        draft.ApplyFactor();

        Assert.Equal(32.1m, draft.Concepts[0].UnitValue);
        Assert.Equal(13.5m, manual.UnitValue);
        Assert.Equal(27.00m, manual.Amount);
    }

    [Fact]
    public void A_line_added_after_applying_the_factor_also_gets_it()
    {
        var draft = DraftInvoice.Create(CreatedAt, DraftOrigin.Cfdi, 1.35m);
        draft.AddConcept(new DraftConceptData("43221703", "H87", "Del XML", 1m, 10m, 0.16m));
        draft.ApplyFactor();

        var added = draft.AddConcept(new DraftConceptData("01010101", "H87", "Agregado después", 1m, 10m, 0.16m)).Value!;

        Assert.Equal(13.5m, added.UnitValue);
    }

    [Fact]
    public void A_price_corrected_before_applying_the_factor_is_the_one_used()
    {
        var draft = DraftInvoice.Create(CreatedAt, DraftOrigin.Cfdi, 1.35m);
        var concept = draft.AddConcept(new DraftConceptData("43221703", "H87", "Antena", 1m, 10m, 0.16m)).Value!;

        draft.UpdateConcept(concept.Id, new DraftConceptData("43221703", "H87", "Antena", 1m, 20m, 0.16m));
        draft.ApplyFactor();

        Assert.Equal(20m, concept.OriginalUnitValue);
        Assert.Equal(27m, concept.UnitValue);
    }

    [Fact]
    public void Editing_a_line_after_applying_the_factor_keeps_the_original_value()
    {
        var draft = DraftInvoice.Create(CreatedAt, DraftOrigin.Cfdi, 1.35m);
        var concept = draft.AddConcept(new DraftConceptData(
            "43221703", "H87", "Antena", 6m, 23.706897m, 0.16m)).Value!;
        draft.ApplyFactor();

        var errors = draft.UpdateConcept(concept.Id, new DraftConceptData(
            "43221703", "H87", "Antena", 7m, 32.1m, 0.16m));

        Assert.Empty(errors);
        Assert.Equal(32.1m, concept.UnitValue);
        Assert.Equal(23.706897m, concept.OriginalUnitValue);
        Assert.Equal(224.70m, concept.Amount);
    }

    [Fact]
    public void Applying_the_factor_twice_is_rejected_and_keeps_the_applied_values()
    {
        var draft = DraftInvoice.Create(CreatedAt, DraftOrigin.Cfdi, 1.35m);
        var concept = draft.AddConcept(new DraftConceptData("43221703", "H87", "Antena", 6m, 23.706897m, 0.16m)).Value!;
        draft.ApplyFactor();

        var result = draft.ApplyFactor();

        Assert.False(result.IsSuccess);
        Assert.Equal("El Factor ya se aplicó a este borrador y no se puede deshacer.", Assert.Single(result.Errors).Message);
        Assert.True(draft.IsFactorApplied);
        Assert.Equal(32.1m, concept.UnitValue);
    }

    [Fact]
    public void A_manual_draft_cannot_apply_the_factor()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 10m, 0.16m));

        var result = draft.ApplyFactor();

        Assert.False(result.IsSuccess);
        Assert.Equal("El Factor solo aplica a borradores de origen XML.", Assert.Single(result.Errors).Message);
        Assert.False(draft.IsFactorApplied);
    }
}
