using Facturas.Domain.Facturacion;

namespace Facturas.Domain.Tests.Facturacion;

public class DraftInvoiceTests
{
    private static readonly DateTime CreatedAt = new(2026, 12, 6, 10, 0, 0);

    [Fact]
    public void AddConcept_recalculates_subtotal_taxes_and_total_with_two_decimals()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var result = draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 3m, 10.005m, 0.16m));

        Assert.True(result.IsSuccess);
        Assert.Equal(30.02m, draft.Subtotal);
        Assert.Equal(4.80m, draft.Taxes);
        Assert.Equal(34.82m, draft.Total);
    }

    [Fact]
    public void AddConcept_keeps_the_unit_from_the_product()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, Unit: " Pieza "));

        var concept = Assert.Single(draft.Concepts);
        Assert.Equal("Pieza", concept.Unit);
    }

    [Fact]
    public void Adding_a_second_concept_adds_its_rounded_amounts_to_the_totals()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 3m, 10.005m, 0.16m));

        draft.AddConcept(new DraftConceptData("01010102", "H87", "Clavo", 1m, 0.335m, 0.16m));

        Assert.Equal(30.36m, draft.Subtotal);
        Assert.Equal(4.85m, draft.Taxes);
        Assert.Equal(35.21m, draft.Total);
    }

    [Fact]
    public void Updating_quantity_and_unit_value_recalculates_the_totals()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        var concept = draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 3m, 10.005m, 0.16m)).Value!;

        var errors = draft.UpdateConcept(concept.Id, new DraftConceptData("01010101", "H87", "Martillo", 4m, 10.005m, 0.16m));

        Assert.Empty(errors);
        Assert.Equal(40.02m, draft.Subtotal);
        Assert.Equal(6.40m, draft.Taxes);
        Assert.Equal(46.42m, draft.Total);
    }

    [Fact]
    public void Removing_a_concept_recalculates_the_totals()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        var first = draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 3m, 10.005m, 0.16m)).Value!;
        draft.AddConcept(new DraftConceptData("01010102", "H87", "Clavo", 1m, 0.335m, 0.16m));

        var removed = draft.RemoveConcept(first.Id);

        Assert.True(removed);
        Assert.Single(draft.Concepts);
        Assert.Equal(0.34m, draft.Subtotal);
        Assert.Equal(0.05m, draft.Taxes);
        Assert.Equal(0.39m, draft.Total);
    }

    [Fact]
    public void Removing_every_concept_leaves_the_totals_at_zero()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        var concept = draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m)).Value!;

        draft.RemoveConcept(concept.Id);

        Assert.Empty(draft.Concepts);
        Assert.Equal(0m, draft.Subtotal);
        Assert.Equal(0m, draft.Taxes);
        Assert.Equal(0m, draft.Total);
    }

    [Fact]
    public void An_empty_draft_reports_both_the_missing_client_and_the_missing_concepts()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var blockers = draft.GetStampBlockers();

        Assert.Collection(
            blockers,
            e => Assert.Equal((nameof(DraftInvoice.ClienteId), "Selecciona un Cliente antes de timbrar."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(DraftInvoice.Concepts), "Agrega al menos un Concepto antes de timbrar."), (e.Field, e.Message)));
    }

    [Fact]
    public void A_draft_with_concepts_but_without_client_cannot_be_stamped()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        var blockers = draft.GetStampBlockers();

        var error = Assert.Single(blockers);
        Assert.Equal(nameof(DraftInvoice.ClienteId), error.Field);
        Assert.Equal("Selecciona un Cliente antes de timbrar.", error.Message);
    }

    [Fact]
    public void A_draft_with_client_but_without_concepts_cannot_be_stamped()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G03");

        var blockers = draft.GetStampBlockers();

        var error = Assert.Single(blockers);
        Assert.Equal(nameof(DraftInvoice.Concepts), error.Field);
        Assert.Equal("Agrega al menos un Concepto antes de timbrar.", error.Message);
    }

    [Fact]
    public void A_draft_with_client_and_concepts_has_no_blockers()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G03");
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        Assert.Empty(draft.GetStampBlockers());
    }

    [Fact]
    public void An_uncertain_draft_rejects_edits_until_the_result_is_verified()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G03");
        var concept = draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m)).Value!;
        draft.MarkStampUncertain();

        Assert.False(draft.SetCliente(8, "G03"));
        Assert.Contains(
            nameof(DraftInvoice.IsStampUncertain),
            draft.AddConcept(new DraftConceptData("01010101", "H87", "Clavo", 1m, 10m, 0.16m)).Errors.Select(error => error.Field));
        Assert.Contains(
            nameof(DraftInvoice.IsStampUncertain),
            draft.UpdateConcept(concept.Id, new DraftConceptData("01010101", "H87", "Martillo", 2m, 100m, 0.16m))
                .Select(error => error.Field));
        Assert.False(draft.RemoveConcept(concept.Id));
        Assert.Contains(
            draft.GetStampBlockers(),
            error => error.Field == nameof(DraftInvoice.IsStampUncertain));
    }

    [Theory]
    [InlineData("", "H87", "Martillo", 1, 100, "La clave de producto SAT es obligatoria.")]
    [InlineData("ABC", "H87", "Martillo", 1, 100, "La clave de producto SAT debe tener 8 dígitos.")]
    [InlineData("01010101", "", "Martillo", 1, 100, "La clave de unidad es obligatoria.")]
    [InlineData("01010101", "H87", "", 1, 100, "La descripción es obligatoria.")]
    [InlineData("01010101", "H87", "Martillo", 0, 100, "La cantidad debe ser mayor que cero.")]
    [InlineData("01010101", "H87", "Martillo", 1, -1, "El valor unitario no puede ser negativo.")]
    public void AddConcept_rejects_invalid_data_with_a_spanish_message(
        string productSatKey,
        string unitKey,
        string description,
        decimal quantity,
        decimal unitValue,
        string expectedMessage)
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var result = draft.AddConcept(new DraftConceptData(productSatKey, unitKey, description, quantity, unitValue, 0.16m));

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(expectedMessage, error.Message);
        Assert.Empty(draft.Concepts);
    }
}
