using Facturas.Domain.Facturacion;

namespace Facturas.Domain.Tests.Facturacion;

public class DraftInvoiceTests
{
    private static readonly DateTime CreatedAt = new(2026, 12, 6, 10, 0, 0);

    [Fact]
    public void AddLine_recalculates_subtotal_taxes_and_total_with_two_decimals()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var result = draft.AddLine(new DraftLineData("01010101", "H87", "Martillo", 3m, 10.005m, 0.16m));

        Assert.True(result.IsSuccess);
        Assert.Equal(30.02m, draft.Subtotal);
        Assert.Equal(4.80m, draft.Taxes);
        Assert.Equal(34.82m, draft.Total);
    }

    [Fact]
    public void Adding_a_second_line_adds_its_rounded_amounts_to_the_totals()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.AddLine(new DraftLineData("01010101", "H87", "Martillo", 3m, 10.005m, 0.16m));

        draft.AddLine(new DraftLineData("01010102", "H87", "Clavo", 1m, 0.335m, 0.16m));

        Assert.Equal(30.36m, draft.Subtotal);
        Assert.Equal(4.85m, draft.Taxes);
        Assert.Equal(35.21m, draft.Total);
    }

    [Fact]
    public void Updating_quantity_and_unit_value_recalculates_the_totals()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        var line = draft.AddLine(new DraftLineData("01010101", "H87", "Martillo", 3m, 10.005m, 0.16m)).Value!;

        var errors = draft.UpdateLine(line.Id, new DraftLineData("01010101", "H87", "Martillo", 4m, 10.005m, 0.16m));

        Assert.Empty(errors);
        Assert.Equal(40.02m, draft.Subtotal);
        Assert.Equal(6.40m, draft.Taxes);
        Assert.Equal(46.42m, draft.Total);
    }

    [Fact]
    public void Removing_a_line_recalculates_the_totals()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        var first = draft.AddLine(new DraftLineData("01010101", "H87", "Martillo", 3m, 10.005m, 0.16m)).Value!;
        draft.AddLine(new DraftLineData("01010102", "H87", "Clavo", 1m, 0.335m, 0.16m));

        var removed = draft.RemoveLine(first.Id);

        Assert.True(removed);
        Assert.Single(draft.Lines);
        Assert.Equal(0.34m, draft.Subtotal);
        Assert.Equal(0.05m, draft.Taxes);
        Assert.Equal(0.39m, draft.Total);
    }

    [Fact]
    public void Removing_every_line_leaves_the_totals_at_zero()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        var line = draft.AddLine(new DraftLineData("01010101", "H87", "Martillo", 1m, 100m, 0.16m)).Value!;

        draft.RemoveLine(line.Id);

        Assert.Empty(draft.Lines);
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
            e => Assert.Equal((nameof(DraftInvoice.Lines), "Agrega al menos un Concepto antes de timbrar."), (e.Field, e.Message)));
    }

    [Fact]
    public void A_draft_with_concepts_but_without_client_cannot_be_stamped()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.AddLine(new DraftLineData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        var blockers = draft.GetStampBlockers();

        var error = Assert.Single(blockers);
        Assert.Equal(nameof(DraftInvoice.ClienteId), error.Field);
        Assert.Equal("Selecciona un Cliente antes de timbrar.", error.Message);
    }

    [Fact]
    public void A_draft_with_client_but_without_concepts_cannot_be_stamped()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7);

        var blockers = draft.GetStampBlockers();

        var error = Assert.Single(blockers);
        Assert.Equal(nameof(DraftInvoice.Lines), error.Field);
        Assert.Equal("Agrega al menos un Concepto antes de timbrar.", error.Message);
    }

    [Fact]
    public void A_draft_with_client_and_concepts_has_no_blockers()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7);
        draft.AddLine(new DraftLineData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

        Assert.Empty(draft.GetStampBlockers());
    }

    [Theory]
    [InlineData("", "H87", "Martillo", 1, 100, "La clave de producto SAT es obligatoria.")]
    [InlineData("ABC", "H87", "Martillo", 1, 100, "La clave de producto SAT debe tener 8 dígitos.")]
    [InlineData("01010101", "", "Martillo", 1, 100, "La clave de unidad es obligatoria.")]
    [InlineData("01010101", "H87", "", 1, 100, "La descripción es obligatoria.")]
    [InlineData("01010101", "H87", "Martillo", 0, 100, "La cantidad debe ser mayor que cero.")]
    [InlineData("01010101", "H87", "Martillo", 1, -1, "El valor unitario no puede ser negativo.")]
    public void AddLine_rejects_invalid_data_with_a_spanish_message(
        string productSatKey,
        string unitKey,
        string description,
        decimal quantity,
        decimal unitValue,
        string expectedMessage)
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var result = draft.AddLine(new DraftLineData(productSatKey, unitKey, description, quantity, unitValue, 0.16m));

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(expectedMessage, error.Message);
        Assert.Empty(draft.Lines);
    }
}
