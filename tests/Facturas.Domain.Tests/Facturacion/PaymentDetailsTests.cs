using Facturas.Domain.Facturacion;

namespace Facturas.Domain.Tests.Facturacion;

public class PaymentDetailsTests
{
    private static readonly DateTime CreatedAt = new(2026, 12, 9, 10, 0, 0);

    [Fact]
    public void A_new_draft_preloads_cash_paid_in_full_and_the_client_cfdi_use()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        Assert.Equal("01", draft.PaymentFormCode);
        Assert.Equal("PUE", draft.PaymentMethodCode);
        Assert.Equal("G03", draft.UsoCfdi);
        Assert.Equal(string.Empty, draft.PaymentConditions);
    }

    [Fact]
    public void Setting_the_client_reloads_the_cfdi_use_until_the_user_chooses_one()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.SetCliente(7, "G01");

        Assert.Equal("G01", draft.UsoCfdi);

        var update = draft.UpdatePaymentDetails("G02", "03", "PUE", string.Empty);

        Assert.True(update.IsSuccess);
        Assert.Equal("G02", draft.UsoCfdi);

        // Cambiar de Cliente ya no pisa un uso de CFDI elegido a mano.
        draft.SetCliente(8, "G01");
        Assert.Equal("G02", draft.UsoCfdi);
    }

    [Fact]
    public void A_payment_form_other_than_99_and_paid_in_full_needs_no_conditions()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var update = draft.UpdatePaymentDetails("G03", "03", "PUE", string.Empty);

        Assert.True(update.IsSuccess);
        Assert.Equal("03", draft.PaymentFormCode);
    }

    [Fact]
    public void Paying_with_undefined_form_requires_payment_conditions()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var update = draft.UpdatePaymentDetails("G03", "99", "PPD", " ");

        var error = Assert.Single(update.Errors);
        Assert.Equal("PaymentConditions", error.Field);
        Assert.Equal(
            "La forma de pago «99 — Por definir» exige capturar las Condiciones de pago.",
            error.Message);
        Assert.Equal("01", draft.PaymentFormCode);
    }

    [Fact]
    public void Paying_in_installments_requires_payment_conditions()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var update = draft.UpdatePaymentDetails("G03", "01", "PPD", string.Empty);

        var error = Assert.Single(update.Errors);
        Assert.Equal(
            "El método de pago «PPD — Pago en parcialidades o diferido» exige capturar las Condiciones de pago.",
            error.Message);
    }

    [Theory]
    [InlineData("98")]
    [InlineData("99")]
    public void A_payment_form_above_97_cannot_be_combined_with_paid_in_full(string paymentForm)
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var update = draft.UpdatePaymentDetails("G03", paymentForm, "PUE", "Pago en dos partes");

        var error = Assert.Single(update.Errors);
        Assert.Contains("no aplica cuando el método de pago es «PUE", error.Message);
    }

    [Fact]
    public void Paying_in_installments_accepts_a_payment_form_that_is_only_used_with_installments()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var update = draft.UpdatePaymentDetails("G03", "98", "PPD", "Pago diferido a 30 días");

        Assert.True(update.IsSuccess);
        Assert.Equal("98", draft.PaymentFormCode);
        Assert.Equal("PPD", draft.PaymentMethodCode);
        Assert.Equal("Pago diferido a 30 días", draft.PaymentConditions);
    }

    [Fact]
    public void An_unknown_payment_form_or_method_is_rejected_with_a_spanish_message()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var unknownForm = draft.UpdatePaymentDetails("G03", "77", "PUE", string.Empty);
        var unknownMethod = draft.UpdatePaymentDetails("G03", "01", "XX", string.Empty);
        var unknownUse = draft.UpdatePaymentDetails("Z99", "01", "PUE", string.Empty);

        Assert.Equal("La forma de pago no es válida.", Assert.Single(unknownForm.Errors).Message);
        Assert.Equal("El método de pago no es válido.", Assert.Single(unknownMethod.Errors).Message);
        Assert.Equal("El uso de CFDI no es válido.", Assert.Single(unknownUse.Errors).Message);
    }

    [Fact]
    public void Payment_conditions_too_long_are_rejected()
    {
        var draft = DraftInvoice.Create(CreatedAt);

        var update = draft.UpdatePaymentDetails("G03", "01", "PUE", new string('x', 1001));

        var error = Assert.Single(update.Errors);
        Assert.Equal("PaymentConditions", error.Field);
        Assert.Contains("1000", error.Message);
    }

    [Fact]
    public void An_uncertain_draft_rejects_payment_detail_changes_until_it_is_verified()
    {
        var draft = DraftInvoice.Create(CreatedAt);
        draft.MarkStampUncertain();

        var update = draft.UpdatePaymentDetails("G03", "03", "PUE", string.Empty);

        Assert.Contains(update.Errors, error => error.Field == nameof(DraftInvoice.IsStampUncertain));
        Assert.Equal("01", draft.PaymentFormCode);
    }

    [Theory]
    [InlineData("01", "PPD", "")]
    [InlineData("99", "PUE", "Tres pagos mensuales")]
    [InlineData("98", "PUE", "Pago en dos partes")]
    [InlineData("03", "XX", "")]
    [InlineData("9", "PUE", "")]
    public void An_invalid_combination_blocks_the_stamp_and_names_the_field(
        string paymentForm,
        string paymentMethod,
        string conditions)
    {
        var draft = DraftInvoice.Restore(
            1,
            clienteId: 7,
            CreatedAt,
            DraftOrigin.Manual,
            factorValue: null,
            isFactorApplied: false,
            isStampUncertain: false,
            concepts: [],
            useCfdi: "G03",
            paymentFormCode: paymentForm,
            paymentMethodCode: paymentMethod,
            paymentConditions: conditions);

        var blockers = draft.GetStampBlockers();

        Assert.Contains(blockers, error => error.Field is
            "PaymentFormCode" or "PaymentMethodCode" or "UsoCfdi" or "PaymentConditions");
    }
}
