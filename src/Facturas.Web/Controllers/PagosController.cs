using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Facturas.Web.Controllers;

/// <summary>
/// Pantalla de Pagos: registra la transferencia, la relaciona con Facturas PPD y emite o cancela
/// su Complemento de pago. El timbrado del complemento usa el mismo Intento idempotente que una
/// Factura (ver ADR-0004).
/// </summary>
public class PagosController(
    IPaymentRepository paymentRepository,
    IIssuedInvoiceRepository issuedInvoiceRepository,
    IClienteRepository clienteRepository,
    IEmisorRepository emisorRepository,
    IStampProvider stampProvider,
    PaymentStamper paymentStamper,
    InvoiceCanceller invoiceCanceller,
    InvoiceEmailSender invoiceEmailSender) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        DateTime? from,
        DateTime? to,
        int? clienteId,
        CancellationToken cancellationToken)
    {
        var payments = await paymentRepository.ListAsync(cancellationToken);
        var clientes = await clienteRepository.ListAsync(cancellationToken);
        return View(new PaymentIndexViewModel
        {
            Payments = PaymentIndexViewModel.Apply(payments, from, to, clienteId),
            Clientes = clientes,
            From = from,
            To = to,
            ClienteId = clienteId,
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(
        int? clienteId,
        string? moneda,
        int? invoiceId,
        CancellationToken cancellationToken)
    {
        var clientes = await clienteRepository.ListAsync(cancellationToken);
        var invoices = await issuedInvoiceRepository.ListAsync(cancellationToken);
        var payments = await paymentRepository.ListAsync(cancellationToken);
        var ledger = new PaymentLedger(payments);

        var selectedInvoice = invoiceId is int preselectedId
            ? invoices.FirstOrDefault(invoice => invoice.Id == preselectedId)
            : null;
        var selectedClienteId = selectedInvoice?.ClienteId ?? clienteId;
        var selectedCliente = clientes.FirstOrDefault(cliente => cliente.Id == selectedClienteId);
        var selectedMoneda = NormalizeMoneda(selectedInvoice?.Moneda ?? moneda);

        var form = new PaymentFormModel
        {
            ClienteId = selectedCliente?.Id,
            PaymentDate = DateTime.Today,
            FormaPago = FormaPagoCatalog.Transferencia,
            Moneda = selectedMoneda,
            Total = selectedInvoice is null ? null : ledger.RemainingBalance(selectedInvoice),
            Documents = BuildCandidateRows(
                invoices,
                ledger,
                selectedCliente?.Id,
                selectedMoneda,
                includeInvoiceId: selectedInvoice?.Id,
                postedRows: null),
        };

        return View(new PaymentFormViewModel
        {
            Form = form,
            Clientes = clientes,
            ClienteLabel = selectedCliente is null
                ? "Selecciona un Cliente"
                : $"{selectedCliente.Rfc} — {selectedCliente.LegalName}",
            IsEdit = false,
            CanEmit = true,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind(Prefix = "")] PaymentFormModel form,
        bool emit,
        CancellationToken cancellationToken)
    {
        var clientes = await clienteRepository.ListAsync(cancellationToken);
        var cliente = clientes.FirstOrDefault(candidate => candidate.Id == form.ClienteId);
        var emisor = await emisorRepository.GetAsync(cancellationToken);
        var invoices = await issuedInvoiceRepository.ListAsync(cancellationToken);
        var payments = await paymentRepository.ListAsync(cancellationToken);
        var ledger = new PaymentLedger(payments);

        if (cliente is null)
        {
            ModelState.AddModelError(nameof(PaymentFormModel.ClienteId), "Selecciona un Cliente válido.");
        }

        if (ModelState.IsValid)
        {
            var created = Payment.Create(
                cliente!,
                form.PaymentDate ?? default,
                form.FormaPago,
                form.Moneda,
                form.Total ?? 0m,
                form.OperationNumber,
                DateTime.Now);
            if (!created.IsSuccess)
            {
                AddErrors(created.Errors);
            }
            else
            {
                var payment = created.Value!;
                AddDocuments(payment, form, invoices, ledger, emisor);
                if (ModelState.IsValid)
                {
                    var id = await paymentRepository.AddAsync(payment, cancellationToken);
                    return await AfterSaveAsync(payment, cliente!, emisor, invoices, ledger, emit, id, cancellationToken);
                }
            }
        }

        return FormView(form, clientes, cliente, isEdit: false, canEmit: true, invoices, ledger);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        if (!payment.CanEdit)
        {
            TempData["Error"] = PaymentLockedMessage(payment);
            return RedirectToAction(nameof(Detail), new { id });
        }

        var clientes = await clienteRepository.ListAsync(cancellationToken);
        var cliente = clientes.FirstOrDefault(candidate => candidate.Id == payment.ClienteId);
        var invoices = await issuedInvoiceRepository.ListAsync(cancellationToken);
        var payments = await paymentRepository.ListAsync(cancellationToken);
        var ledger = new PaymentLedger(payments);

        var form = ToForm(payment);
        form.Documents = BuildCandidateRows(
            invoices,
            ledger,
            payment.ClienteId,
            payment.Moneda,
            includeInvoiceId: null,
            postedRows: form.Documents);

        return View(new PaymentFormViewModel
        {
            Form = form,
            Clientes = clientes,
            ClienteLabel = cliente is null
                ? payment.ClienteRfc
                : $"{cliente.Rfc} — {cliente.LegalName}",
            IsEdit = true,
            CanEmit = payment.CanStamp,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind(Prefix = "")] PaymentFormModel form,
        bool emit,
        CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        var clientes = await clienteRepository.ListAsync(cancellationToken);
        var cliente = clientes.FirstOrDefault(candidate => candidate.Id == payment.ClienteId);
        var emisor = await emisorRepository.GetAsync(cancellationToken);
        var invoices = await issuedInvoiceRepository.ListAsync(cancellationToken);
        var payments = await paymentRepository.ListAsync(cancellationToken);
        var ledger = new PaymentLedger(payments);

        if (!payment.CanEdit)
        {
            TempData["Error"] = PaymentLockedMessage(payment);
            return RedirectToAction(nameof(Detail), new { id });
        }

        if (ModelState.IsValid)
        {
            var updated = payment.UpdateHeader(
                form.PaymentDate ?? default,
                form.FormaPago,
                form.Moneda,
                form.Total ?? 0m,
                form.OperationNumber);
            if (!updated.IsSuccess)
            {
                AddErrors(updated.Errors);
            }
            else
            {
                var cleared = payment.ClearDocuments();
                if (!cleared.IsSuccess)
                {
                    AddErrors(cleared.Errors);
                }
                else
                {
                    AddDocuments(payment, form, invoices, ledger, emisor);
                    if (ModelState.IsValid)
                    {
                        await paymentRepository.SaveAsync(payment, cancellationToken);
                        return await AfterSaveAsync(
                            payment,
                            cliente!,
                            emisor,
                            invoices,
                            ledger,
                            emit,
                            id,
                            cancellationToken);
                    }
                }
            }
        }

        form.Id = id;
        return FormView(form, clientes, cliente, isEdit: true, canEmit: payment.CanStamp, invoices, ledger);
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        var complement = payment.ActiveComplement;
        var providerCapabilities = stampProvider.CapabilitiesFor(
            complement?.ProviderName ?? stampProvider.CurrentProviderName);
        if (complement is not null &&
            providerCapabilities.CanQueryStatus &&
            !complement.IsCancelled &&
            !string.IsNullOrWhiteSpace(complement.ProviderInvoiceId))
        {
            var refresh = await invoiceCanceller.RefreshStatusAsync(payment, DateTime.Now, cancellationToken);
            if (!refresh.Succeeded)
            {
                TempData["Warning"] = refresh.Message;
            }
        }

        var cliente = await clienteRepository.GetAsync(payment.ClienteId, cancellationToken);
        return View(new PaymentDetailViewModel
        {
            Payment = payment,
            Cliente = cliente,
            ProviderCanSendEmail = providerCapabilities.CanSendEmail,
            ProviderCanQueryStatus = providerCapabilities.CanQueryStatus,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Stamp(int id, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        var cliente = await clienteRepository.GetAsync(payment.ClienteId, cancellationToken);
        var emisor = await emisorRepository.GetAsync(cancellationToken);
        if (cliente is null || emisor is null)
        {
            TempData["Error"] = cliente is null
                ? "El Cliente del Pago ya no existe; no se puede emitir el complemento."
                : "Configura los datos del Emisor antes de emitir el complemento de pago.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var invoices = await issuedInvoiceRepository.ListAsync(cancellationToken);
        var payments = await paymentRepository.ListAsync(cancellationToken);
        var ledger = new PaymentLedger(payments);
        var outcome = await TryStampAsync(payment, cliente, emisor, invoices, ledger, cancellationToken);
        return RedirectToStampOutcome(outcome, id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(int id, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        var outcome = await paymentStamper.VerifyAsync(payment, DateTime.Now, cancellationToken);
        return RedirectToStampOutcome(outcome, id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        if (!payment.CanDelete)
        {
            TempData["Error"] = PaymentLockedMessage(payment);
            return RedirectToAction(nameof(Detail), new { id });
        }

        await paymentRepository.DeleteAsync(id, cancellationToken);
        TempData["Success"] = PaymentMessages.Deleted;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(
        int id,
        string? reason,
        string? replacementUuid,
        CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        var outcome = await invoiceCanceller.CancelAsync(
            payment,
            reason,
            replacementUuid,
            DateTime.Now,
            cancellationToken);

        TempData[outcome.Requested ? "Success" : "Error"] = outcome.Message;
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RefreshStatus(int id, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        var outcome = await invoiceCanceller.RefreshStatusAsync(payment, DateTime.Now, cancellationToken);
        TempData[outcome.Succeeded ? "Success" : "Error"] = outcome.Message;
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpGet]
    public Task<IActionResult> DownloadXml(int id, int? complementId, CancellationToken cancellationToken) =>
        DownloadAsync(
            id,
            complementId,
            (provider, complement) => provider.DownloadXmlAsync(
                complement.ToStampReference(),
                cancellationToken),
            complement => complement.XmlContent,
            complement => $"{(string.IsNullOrWhiteSpace(complement.Uuid) ? complement.ProviderInvoiceId : complement.Uuid)}.xml",
            "application/xml",
            cancellationToken);

    [HttpGet]
    public Task<IActionResult> DownloadPdf(int id, int? complementId, CancellationToken cancellationToken) =>
        DownloadAsync(
            id,
            complementId,
            (provider, complement) => provider.DownloadPdfAsync(
                complement.ToStampReference(),
                cancellationToken),
            complement => complement.PdfContent,
            complement => $"{(string.IsNullOrWhiteSpace(complement.Uuid) ? complement.ProviderInvoiceId : complement.Uuid)}.pdf",
            "application/pdf",
            cancellationToken);

    [HttpGet]
    public async Task<IActionResult> DownloadCancellationAcknowledgement(
        int id,
        int? complementId,
        CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        var complement = PickComplement(payment, complementId);
        if (complement is null || !complement.HasCancellationAcknowledgement)
        {
            TempData["Error"] = CancellationMessages.MissingAcknowledgement;
            return RedirectToAction(nameof(Detail), new { id });
        }

        byte[] content;
        try
        {
            content = Convert.FromBase64String(complement.CancellationAcknowledgement!);
        }
        catch (FormatException)
        {
            TempData["Error"] = CancellationMessages.UnreadableAcknowledgement;
            return RedirectToAction(nameof(Detail), new { id });
        }

        return File(content, "application/xml", $"{complement.Uuid}-acuse-cancelacion.xml");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendEmail(int id, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        var cliente = await clienteRepository.GetAsync(payment.ClienteId, cancellationToken);
        if (cliente is null)
        {
            TempData["Error"] = "El Cliente del Pago ya no existe; no se puede enviar el correo.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var outcome = await invoiceEmailSender.SendAsync(payment, cliente, DateTime.Now, cancellationToken);
        TempData[outcome.Sent ? "Success" : "Error"] = outcome.Message;
        return RedirectToAction(nameof(Detail), new { id });
    }

    private async Task<IActionResult> AfterSaveAsync(
        Payment payment,
        Cliente cliente,
        Emisor? emisor,
        IReadOnlyList<IssuedInvoice> invoices,
        PaymentLedger ledger,
        bool emit,
        int id,
        CancellationToken cancellationToken)
    {
        if (!emit)
        {
            TempData["Success"] =
                "El Pago se registró. Revisa los datos y emite su complemento cuando estén completos.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        if (emisor is null)
        {
            TempData["Error"] = "Configura los datos del Emisor antes de emitir el complemento de pago.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var outcome = await TryStampAsync(payment, cliente, emisor, invoices, ledger, cancellationToken);
        return RedirectToStampOutcome(outcome, id);
    }

    private async Task<PaymentStampOutcome> TryStampAsync(
        Payment payment,
        Cliente cliente,
        Emisor emisor,
        IReadOnlyList<IssuedInvoice> invoices,
        PaymentLedger ledger,
        CancellationToken cancellationToken)
    {
        var blockers = payment.GetStampBlockers(cliente, invoices, ledger);
        if (blockers.Count > 0)
        {
            return new PaymentStampOutcome(
                PaymentStampOutcomeStatus.Blocked,
                null,
                string.Join(" ", blockers.Select(blocker => blocker.Message)));
        }

        return await paymentStamper.StampAsync(payment, cliente, emisor, DateTime.Now, cancellationToken);
    }

    private IActionResult RedirectToStampOutcome(PaymentStampOutcome outcome, int paymentId)
    {
        if (outcome.Status == PaymentStampOutcomeStatus.Stamped)
        {
            TempData["Success"] = outcome.Message;
            return RedirectToAction(nameof(Detail), new { id = paymentId });
        }

        // El detalle ya explica el resultado incierto genérico; un motivo específico de la
        // verificación (no encontrado, consulta fallida) sí debe mostrarse.
        if (outcome.Status == PaymentStampOutcomeStatus.Uncertain &&
            outcome.Message == PaymentMessages.Uncertain)
        {
            return RedirectToAction(nameof(Detail), new { id = paymentId });
        }

        TempData["Error"] = outcome.Message;
        return RedirectToAction(nameof(Detail), new { id = paymentId });
    }

    private async Task<IActionResult> DownloadAsync(
        int id,
        int? complementId,
        Func<IStampProvider, PaymentComplement, Task<Result<StampFile>>> download,
        Func<PaymentComplement, byte[]?> storedContent,
        Func<PaymentComplement, string> storedFileName,
        string storedContentType,
        CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetAsync(id, cancellationToken);
        if (payment is null)
        {
            return NotFound();
        }

        var complement = PickComplement(payment, complementId);
        if (complement is null)
        {
            TempData["Error"] = PaymentMessages.MissingComplement;
            return RedirectToAction(nameof(Detail), new { id });
        }

        if (storedContent(complement) is { Length: > 0 } content)
        {
            return File(content, storedContentType, storedFileName(complement));
        }

        if (string.IsNullOrWhiteSpace(complement.ProviderInvoiceId))
        {
            TempData["Error"] = PaymentMessages.MissingComplement;
            return RedirectToAction(nameof(Detail), new { id });
        }

        var file = await download(stampProvider, complement);
        if (!file.IsSuccess)
        {
            TempData["Error"] = string.Join(" ", file.Errors.Select(error => error.Message));
            return RedirectToAction(nameof(Detail), new { id });
        }

        return File(file.Value!.Content, file.Value!.ContentType, file.Value.FileName);
    }

    /// <summary>
    /// El detalle y sus acciones usan el complemento vigente; el Historial puede pedir uno
    /// concreto —por ejemplo, uno cancelado— por su identificador.
    /// </summary>
    private static PaymentComplement? PickComplement(Payment payment, int? complementId) =>
        complementId is int selected
            ? payment.Complements.FirstOrDefault(complement => complement.Id == selected)
            : payment.CurrentComplement;

    private void AddDocuments(
        Payment payment,
        PaymentFormModel form,
        IReadOnlyList<IssuedInvoice> invoices,
        PaymentLedger ledger,
        Emisor? emisor)
    {
        var included = form.Documents.Where(document => document.Included).ToList();
        if (included.Count == 0)
        {
            ModelState.AddModelError(
                nameof(PaymentFormModel.Documents),
                "Incluye al menos una Factura PPD en el Pago.");
            return;
        }

        foreach (var row in included)
        {
            var invoice = invoices.FirstOrDefault(candidate => candidate.Id == row.InvoiceId);
            if (invoice is null)
            {
                ModelState.AddModelError(
                    nameof(PaymentFormModel.Documents),
                    "Una de las Facturas seleccionadas ya no existe.");
                continue;
            }

            var remaining = ledger.RemainingBalance(invoice);
            if (remaining <= 0m)
            {
                ModelState.AddModelError(
                    nameof(PaymentFormModel.Documents),
                    $"La Factura {invoice.Folio} ya no tiene saldo insoluto.");
                continue;
            }

            var previousBalance = row.PreviousBalance ?? remaining;
            if (previousBalance > decimal.Round(remaining, PaymentDocument.MaxDecimals))
            {
                ModelState.AddModelError(
                    nameof(PaymentFormModel.Documents),
                    $"El saldo anterior de la Factura {invoice.Folio} no puede ser mayor que su saldo " +
                    $"insoluto vigente ({remaining:0.######}).");
                continue;
            }

            var paidAmount = row.PaidAmount ?? previousBalance;
            var remainingBalance = row.RemainingBalance ?? (previousBalance - paidAmount);
            var taxRate = invoice.TaxRate ?? 0m;
            var taxBase = row.TaxBase ?? PaymentDocument.DefaultTaxBase(paidAmount, taxRate);
            var partiality = row.Partiality ?? ledger.NextPartiality(invoice.Id);
            var expectedPartiality = ledger.NextPartiality(invoice.Id);
            if (partiality != expectedPartiality)
            {
                ModelState.AddModelError(
                    nameof(PaymentFormModel.Documents),
                    $"La parcialidad de la Factura {invoice.Folio} debe ser {expectedPartiality}.");
                continue;
            }

            var invoiceSeries = !string.IsNullOrWhiteSpace(invoice.Series)
                ? invoice.Series
                : emisor?.Serie ?? string.Empty;
            var added = payment.AddDocument(
                invoice,
                invoiceSeries,
                partiality,
                previousBalance,
                paidAmount,
                remainingBalance,
                taxBase);
            if (!added.IsSuccess)
            {
                AddErrors(added.Errors);
            }
        }
    }

    private IActionResult FormView(
        PaymentFormModel form,
        IReadOnlyList<Cliente> clientes,
        Cliente? cliente,
        bool isEdit,
        bool canEmit,
        IReadOnlyList<IssuedInvoice> invoices,
        PaymentLedger ledger)
    {
        form.Documents = BuildCandidateRows(
            invoices,
            ledger,
            form.ClienteId,
            NormalizeMoneda(form.Moneda),
            includeInvoiceId: null,
            postedRows: form.Documents);

        return View(isEdit ? "Edit" : "Create", new PaymentFormViewModel
        {
            Form = form,
            Clientes = clientes,
            ClienteLabel = cliente is null
                ? "Selecciona un Cliente"
                : $"{cliente.Rfc} — {cliente.LegalName}",
            IsEdit = isEdit,
            CanEmit = canEmit,
        });
    }

    /// <summary>
    /// Filas del formulario: las Facturas elegibles del Cliente y la moneda, más las que ya
    /// venían capturadas (para editar o corregir un envío). Las no elegibles se conservan para
    /// que la persona pueda quitarlas.
    /// </summary>
    private static List<PaymentDocumentFormModel> BuildCandidateRows(
        IReadOnlyList<IssuedInvoice> invoices,
        PaymentLedger ledger,
        int? clienteId,
        string moneda,
        int? includeInvoiceId,
        IReadOnlyList<PaymentDocumentFormModel>? postedRows)
    {
        if (clienteId is null)
        {
            return [];
        }

        var postedByInvoice = (postedRows ?? [])
            .GroupBy(row => row.InvoiceId)
            .ToDictionary(group => group.Key, group => group.First());

        var candidates = invoices
            .Where(invoice => invoice.ClienteId == clienteId.Value)
            .Where(invoice =>
                string.Equals(invoice.Moneda, moneda, StringComparison.Ordinal) ||
                postedByInvoice.ContainsKey(invoice.Id))
            .Where(invoice =>
                (invoice.CanBePaid && ledger.RemainingBalance(invoice) > 0m) ||
                postedByInvoice.ContainsKey(invoice.Id) ||
                invoice.Id == includeInvoiceId)
            .OrderBy(invoice => invoice.IssuedAt)
            .ThenBy(invoice => invoice.Id)
            .ToList();

        var rows = new List<PaymentDocumentFormModel>();
        foreach (var invoice in candidates)
        {
            var remaining = ledger.RemainingBalance(invoice);
            var taxRate = invoice.TaxRate ?? 0m;
            postedByInvoice.TryGetValue(invoice.Id, out var posted);
            var previous = posted?.PreviousBalance ?? remaining;
            var paid = posted?.PaidAmount ?? remaining;
            var row = new PaymentDocumentFormModel
            {
                InvoiceId = invoice.Id,
                Included = posted?.Included ?? invoice.Id == includeInvoiceId,
                Partiality = posted?.Partiality ?? ledger.NextPartiality(invoice.Id),
                PreviousBalance = previous,
                PaidAmount = paid,
                RemainingBalance = posted?.RemainingBalance ?? (previous - paid),
                TaxBase = posted?.TaxBase ?? PaymentDocument.DefaultTaxBase(paid, taxRate),
                InvoiceFolio = invoice.Folio,
                InvoiceUuid = invoice.Uuid,
                InvoiceCurrency = invoice.Moneda,
                InvoiceTotal = invoice.Total,
                InvoiceRemaining = remaining,
            };
            rows.Add(row);
        }

        return rows;
    }

    private static PaymentFormModel ToForm(Payment payment) => new()
    {
        Id = payment.Id,
        ClienteId = payment.ClienteId,
        PaymentDate = payment.PaymentDate,
        FormaPago = payment.FormaPago,
        Moneda = payment.Moneda,
        Total = payment.Total,
        OperationNumber = payment.OperationNumber,
        Documents = payment.Documents.Select(document => new PaymentDocumentFormModel
        {
            InvoiceId = document.IssuedInvoiceId,
            Included = true,
            Partiality = document.Partiality,
            PreviousBalance = document.PreviousBalance,
            PaidAmount = document.PaidAmount,
            RemainingBalance = document.RemainingBalance,
            TaxBase = document.TaxBase,
            InvoiceFolio = document.InvoiceFolio,
            InvoiceUuid = document.InvoiceUuid,
            InvoiceCurrency = document.InvoiceCurrency,
        }).ToList(),
    };

    private static string NormalizeMoneda(string? moneda)
    {
        var normalized = (moneda ?? string.Empty).Trim().ToUpperInvariant();
        return MonedaCatalog.Codes.Contains(normalized) ? normalized : MonedaCatalog.Mxn;
    }

    private static string PaymentLockedMessage(Payment payment) =>
        payment.IsStampUncertain ? PaymentMessages.Locked : PaymentMessages.ActiveComplementExists;

    private void AddErrors(IReadOnlyList<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            ModelState.AddModelError(error.Field, error.Message);
        }
    }
}
