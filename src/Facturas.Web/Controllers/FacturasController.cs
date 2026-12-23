using System.Globalization;
using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;
using Facturas.Domain.Timbrado;
using Facturas.Web.Facturacion;
using Facturas.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Facturas.Web.Controllers;

public class FacturasController(
    IDraftInvoiceRepository draftRepository,
    IIssuedInvoiceRepository issuedInvoiceRepository,
    IPaymentRepository paymentRepository,
    IStampAttemptRepository stampAttemptRepository,
    IClienteRepository clienteRepository,
    IProductoRepository productoRepository,
    IEmisorRepository emisorRepository,
    IStampProvider stampProvider,
    InvoiceStamper invoiceStamper,
    InvoiceEmailSender invoiceEmailSender,
    InvoiceCanceller invoiceCanceller,
    CfdiImportService cfdiImportService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        DateTime? from,
        DateTime? to,
        int? clienteId,
        InvoiceHistoryDocumentFilter tipo,
        CancellationToken cancellationToken)
    {
        var issued = await issuedInvoiceRepository.ListAsync(cancellationToken);
        var uncertain = await draftRepository.ListUncertainAsync(cancellationToken);
        var payments = await paymentRepository.ListAsync(cancellationToken);
        var clientes = await clienteRepository.ListAsync(cancellationToken);
        var clientesById = clientes.ToDictionary(cliente => cliente.Id);

        var entries = issued.Select(InvoiceHistoryEntry.FromIssued).ToList();
        foreach (var draft in uncertain)
        {
            var attempt = await stampAttemptRepository.GetLatestAsync(draft.Id, cancellationToken);
            entries.Add(InvoiceHistoryEntry.FromUncertain(
                draft,
                draft.ClienteId is int draftClienteId && clientesById.TryGetValue(draftClienteId, out var cliente)
                    ? cliente
                    : null,
                attempt?.CreatedAt));
        }

        foreach (var payment in payments)
        {
            entries.AddRange(InvoiceHistoryEntry.FromPayment(payment));
        }

        var filter = new InvoiceHistoryFilter(from, to, clienteId, tipo);
        return View(new InvoiceHistoryViewModel
        {
            Entries = filter.Apply(entries),
            Clientes = clientes,
            Filter = filter,
            CancellationCandidates = CancellationCandidates(issued),
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var draft = await draftRepository.CreateAsync(cancellationToken);
        return RedirectToAction(nameof(Edit), new { id = draft.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoadCfdi(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Selecciona un archivo XML del CFDI de origen.";
            return RedirectToAction(nameof(Index));
        }

        var imported = await ImportCfdiAsync(file, cancellationToken);
        if (!imported.IsSuccess)
        {
            SetLoadError(imported.Errors);
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = BuildLoadMessage(imported.Value!);
        return RedirectToAction(nameof(Edit), new { id = imported.Value!.Draft.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, string? search, CancellationToken cancellationToken) =>
        await EditViewAsync(id, search, cancellationToken);

    private async Task<IActionResult> EditViewAsync(int id, string? search, CancellationToken cancellationToken)
    {
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        var emisor = await emisorRepository.GetAsync(cancellationToken);
        if (draft.IsStampUncertain)
        {
            return View("Uncertain", new UncertainDraftViewModel { Draft = draft });
        }

        // Los borradores creados antes de que el Uso de CFDI fuera propio de la factura
        // nacieron sin él. La primera vez que se abren se siembra desde su Cliente.
        if (draft.ClienteId is int clienteId && draft.UsoCfdi is null)
        {
            var clienteDelBorrador = await clienteRepository.GetAsync(clienteId, cancellationToken);
            if (clienteDelBorrador is not null && draft.SeedUsoCfdi(clienteDelBorrador.UsoCfdi))
            {
                await draftRepository.SaveAsync(draft, cancellationToken);
            }
        }

        var clientes = await clienteRepository.ListAsync(cancellationToken);
        var productos = await productoRepository.ListAsync(
            search,
            isBlacklisted: false,
            cancellationToken);

        return View("Edit", new DraftEditorViewModel
        {
            Draft = draft,
            Clientes = clientes,
            Productos = productos,
            ProductSearch = search?.Trim() ?? string.Empty,
            HasEmisor = emisor is not null,
        });
    }

    /// <summary>
    /// Descarta el borrador actual y lo reemplaza por uno nuevo cargado desde el XML.
    /// Es la única salida cuando el Factor ya se aplicó por error.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReloadCfdi(int id, IFormFile? file, CancellationToken cancellationToken)
    {
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        if (BlockIfUncertain(draft))
        {
            return RedirectToAction(nameof(Edit), new { id });
        }

        if (!draft.IsFromCfdi)
        {
            TempData["Error"] = "Solo los borradores de origen XML se pueden recargar desde un CFDI.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Selecciona un archivo XML del CFDI de origen.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var imported = await ImportCfdiAsync(file, cancellationToken);
        if (!imported.IsSuccess)
        {
            SetLoadError(imported.Errors);
            return RedirectToAction(nameof(Edit), new { id });
        }

        await draftRepository.DeleteAsync(draft.Id, cancellationToken);
        TempData["Success"] = $"{BuildLoadMessage(imported.Value!)} Se descartó el borrador anterior.";
        return RedirectToAction(nameof(Edit), new { id = imported.Value!.Draft.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyFactor(int id, bool applyFactor, CancellationToken cancellationToken)
    {
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        if (BlockIfUncertain(draft))
        {
            return RedirectToAction(nameof(Edit), new { id });
        }

        if (!applyFactor)
        {
            TempData["Error"] = "Marca la casilla para aplicar el Factor.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var result = draft.ApplyFactor();
        if (!result.IsSuccess)
        {
            TempData["Error"] = string.Join(" ", result.Errors.Select(error => error.Message));
            return RedirectToAction(nameof(Edit), new { id });
        }

        await draftRepository.SaveAsync(draft, cancellationToken);
        TempData["Success"] =
            $"Se aplicó el Factor {FormatFactor(draft.FactorValue)} a todos los Conceptos del borrador.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCliente(int id, int? clienteId, CancellationToken cancellationToken)
    {
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        if (BlockIfUncertain(draft))
        {
            return RedirectToAction(nameof(Edit), new { id });
        }

        var cliente = clienteId is int idCliente
            ? await clienteRepository.GetAsync(idCliente, cancellationToken)
            : null;
        if (cliente is null)
        {
            TempData["Error"] = "Selecciona un Cliente válido.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        if (!draft.SetCliente(cliente.Id, cliente.UsoCfdi))
        {
            TempData["Error"] = StampMessages.Locked;
            return RedirectToAction(nameof(Edit), new { id });
        }

        await draftRepository.SaveAsync(draft, cancellationToken);
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateFiscalData(
        int id,
        string field,
        string? value,
        CancellationToken cancellationToken)
    {
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        var result = field switch
        {
            "paymentMethod" => draft.SetMetodoPago(value ?? string.Empty),
            "paymentForm" => draft.SetFormaPago(value ?? string.Empty),
            "cfdiUse" => draft.SetUsoCfdi(value ?? string.Empty),
            "currency" => draft.SetMoneda(value ?? string.Empty),
            "exchangeRate" => SetExchangeRate(draft, value),
            _ => Result<DraftInvoice>.Failure(
                [new(field, "El dato fiscal de la factura no es válido.")]),
        };

        if (!result.IsSuccess)
        {
            return BadRequest(new
            {
                success = false,
                errors = result.Errors.Select(error => new { field = error.Field, message = error.Message }),
            });
        }

        await draftRepository.SaveAsync(draft, cancellationToken);
        return Json(new
        {
            success = true,
            formaPago = draft.FormaPago,
            metodoPago = draft.MetodoPago,
            usoCfdi = draft.UsoCfdi,
            moneda = draft.Moneda,
            tipoCambio = draft.TipoCambio,
        });
    }

    private static Result<DraftInvoice> SetExchangeRate(DraftInvoice draft, string? value)
    {
        if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate))
        {
            return Result<DraftInvoice>.Failure(
                [new(nameof(DraftInvoice.TipoCambio), "El tipo de cambio debe ser un número mayor que cero.")]);
        }

        return draft.SetTipoCambio(rate);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddConcept(
        int id,
        [Bind(Prefix = "NewConcept")] DraftConceptFormModel line,
        CancellationToken cancellationToken)
    {
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        if (BlockIfUncertain(draft))
        {
            return RedirectToAction(nameof(Edit), new { id });
        }

        var producto = await productoRepository.GetAsync(line.ProductoId, cancellationToken);
        if (producto is null)
        {
            TempData["Error"] = "Selecciona un Producto del catálogo.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        if (producto.IsBlacklisted)
        {
            TempData["Error"] = "El Producto está en lista negra y no se puede facturar.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var result = draft.AddConcept(new DraftConceptData(
            producto.ProductSatKey,
            producto.UnitKey,
            producto.Description,
            line.Quantity,
            line.UnitValue,
            Unit: producto.Unit));

        if (!result.IsSuccess)
        {
            TempData["Error"] = string.Join(" ", result.Errors.Select(error => error.Message));
            return RedirectToAction(nameof(Edit), new { id });
        }

        await draftRepository.SaveAsync(draft, cancellationToken);
        return RedirectToAction(nameof(Edit), new { id });
    }

    /// <summary>
    /// Guarda un Concepto editado en línea. Con JavaScript responde JSON con el valor normalizado
    /// y los totales; sin JavaScript hace el POST clásico con recarga.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateConcept(
        int id,
        Guid conceptId,
        string? field,
        string? value,
        string? quantity,
        string? unitValue,
        string? description,
        CancellationToken cancellationToken)
    {
        var isAjax = IsAjaxRequest();
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        if (BlockIfUncertain(draft))
        {
            return isAjax
                ? ConceptError(nameof(DraftInvoice.IsStampUncertain), StampMessages.Locked)
                : RedirectToAction(nameof(Edit), new { id });
        }

        var line = draft.Concepts.FirstOrDefault(candidate => candidate.Id == conceptId);
        if (line is null)
        {
            return isAjax
                ? ConceptError("conceptId", "El Concepto ya no existe en el borrador.")
                : RedirectToAction(nameof(Edit), new { id });
        }

        var editedDescription = line.Description;
        var editedQuantity = line.Quantity;
        var editedUnitValue = line.UnitValue;

        if (!string.IsNullOrEmpty(field))
        {
            switch (field)
            {
                case "description":
                    editedDescription = value ?? string.Empty;
                    break;
                case "quantity":
                    if (!TryParseConceptValue(value, out var parsedQuantity))
                    {
                        return InvalidConceptValue(
                            isAjax, id, "quantity", "La cantidad debe ser un número mayor que cero.");
                    }

                    editedQuantity = parsedQuantity;
                    break;
                case "unitValue":
                    if (!TryParseConceptValue(value, out var parsedUnitValue))
                    {
                        return InvalidConceptValue(
                            isAjax, id, "unitValue", "El valor unitario debe ser un número.");
                    }

                    editedUnitValue = parsedUnitValue;
                    break;
                default:
                    return InvalidConceptValue(
                        isAjax, id, "field", "El campo del Concepto no es válido.");
            }
        }
        else
        {
            // El POST clásico solo reemplaza los campos que el formulario envió. Se mira la
            // presencia en el formulario porque un campo vacío llega como nulo.
            var form = Request.HasFormContentType
                ? await Request.ReadFormAsync(cancellationToken)
                : null;

            if (form is not null && form.ContainsKey("description"))
            {
                editedDescription = description ?? string.Empty;
            }

            if (form is not null && form.ContainsKey("quantity"))
            {
                if (!TryParseConceptValue(quantity, out var parsedQuantity))
                {
                    return InvalidConceptValue(
                        isAjax, id, "quantity", "La cantidad debe ser un número mayor que cero.");
                }

                editedQuantity = parsedQuantity;
            }

            if (form is not null && form.ContainsKey("unitValue"))
            {
                if (!TryParseConceptValue(unitValue, out var parsedUnitValue))
                {
                    return InvalidConceptValue(
                        isAjax, id, "unitValue", "El valor unitario debe ser un número.");
                }

                editedUnitValue = parsedUnitValue;
            }
        }

        var errors = draft.UpdateConcept(conceptId, new DraftConceptData(
            line.ProductSatKey,
            line.UnitKey,
            editedDescription,
            editedQuantity,
            editedUnitValue,
            line.TaxRate,
            line.Unit));

        if (errors.Count > 0)
        {
            if (!isAjax)
            {
                TempData["Error"] = string.Join(" ", errors.Select(error => error.Message));
                return RedirectToAction(nameof(Edit), new { id });
            }

            var error = errors[0];
            return ConceptError(ClientField(error.Field), error.Message);
        }

        await draftRepository.SaveAsync(draft, cancellationToken);
        if (!isAjax)
        {
            return RedirectToAction(nameof(Edit), new { id });
        }

        var updated = draft.Concepts.First(candidate => candidate.Id == conceptId);
        return Json(new
        {
            success = true,
            field = ClientField(field),
            value = EditedConceptValue(updated, field),
            description = updated.Description,
            quantity = FormatConceptQuantity(updated.Quantity),
            unitValue = FormatConceptUnitValue(updated.UnitValue),
            amount = FormatMoney(updated.Amount),
            tax = FormatMoney(updated.Tax),
            lineTotal = FormatMoney(updated.Amount + updated.Tax),
            subtotal = FormatMoney(draft.Subtotal),
            taxes = FormatMoney(draft.Taxes),
            total = FormatMoney(draft.Total),
            moneda = draft.Moneda,
        });
    }

    private bool IsAjaxRequest() =>
        string.Equals(
            Request.Headers["X-Requested-With"],
            "XMLHttpRequest",
            StringComparison.OrdinalIgnoreCase);

    private IActionResult ConceptError(string field, string message) =>
        BadRequest(new { field, message });

    private IActionResult InvalidConceptValue(bool isAjax, int id, string field, string message)
    {
        if (isAjax)
        {
            return ConceptError(field, message);
        }

        TempData["Error"] = message;
        return RedirectToAction(nameof(Edit), new { id });
    }

    private static bool TryParseConceptValue(string? value, out decimal parsed) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out parsed);

    /// <summary>
    /// Traduce el nombre del campo del dominio al nombre que usa la tabla del editor.
    /// </summary>
    private static string ClientField(string? field) => field switch
    {
        nameof(DraftConcept.Description) => "description",
        nameof(DraftConcept.Quantity) => "quantity",
        nameof(DraftConcept.UnitValue) => "unitValue",
        _ => string.IsNullOrEmpty(field) ? "concept" : field,
    };

    private static string EditedConceptValue(DraftConcept concept, string? field) => field switch
    {
        "quantity" => FormatConceptQuantity(concept.Quantity),
        "unitValue" => FormatConceptUnitValue(concept.UnitValue),
        _ => concept.Description,
    };

    // Formato con el que la tabla del editor muestra estos campos y con el que se normaliza
    // el valor que devuelve el guardado en línea, para que el input conserve los decimales.
    private static string FormatConceptQuantity(decimal value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string FormatConceptUnitValue(decimal value) =>
        value.ToString("0.0000", CultureInfo.InvariantCulture);

    private static string FormatMoney(decimal value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveConcept(int id, Guid conceptId, CancellationToken cancellationToken)
    {
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        if (BlockIfUncertain(draft))
        {
            return RedirectToAction(nameof(Edit), new { id });
        }

        if (!draft.RemoveConcept(conceptId))
        {
            TempData["Error"] = "El Concepto ya no existe en el borrador.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        await draftRepository.SaveAsync(draft, cancellationToken);
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Stamp(int id, CancellationToken cancellationToken)
    {
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        if (BlockIfUncertain(draft))
        {
            return RedirectToAction(nameof(Edit), new { id });
        }

        foreach (var blocker in draft.GetStampBlockers())
        {
            ModelState.AddModelError(string.Empty, blocker.Message);
        }

        var emisor = await emisorRepository.GetAsync(cancellationToken);
        if (emisor is null)
        {
            ModelState.AddModelError(string.Empty, "Configura los datos del Emisor antes de timbrar.");
        }

        var cliente = draft.ClienteId is int clienteId
            ? await clienteRepository.GetAsync(clienteId, cancellationToken)
            : null;
        if (draft.ClienteId is not null && cliente is null)
        {
            ModelState.AddModelError(string.Empty, "El Cliente del borrador ya no existe.");
        }

        if (!ModelState.IsValid)
        {
            return await EditViewAsync(id, search: null, cancellationToken);
        }

        var request = BuildStampRequest(draft, emisor!, cliente!, DateTime.Now);
        var outcome = await invoiceStamper.StampAsync(draft, cliente!, request, request.IssuedAt, cancellationToken);
        return RedirectToStampOutcome(outcome, id, isVerification: false);
    }

    /// <summary>
    /// Verifica un resultado incierto: reintenta con la llave original y, si la llave expiró,
    /// busca la factura timbrada. No crea llaves nuevas ni vuelve a timbrar a ciegas.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(int id, CancellationToken cancellationToken)
    {
        var draft = await draftRepository.GetAsync(id, cancellationToken);
        if (draft is null)
        {
            return NotFound();
        }

        var cliente = draft.ClienteId is int clienteId
            ? await clienteRepository.GetAsync(clienteId, cancellationToken)
            : null;
        if (cliente is null)
        {
            TempData["Error"] = "El Cliente del borrador ya no existe; no se puede verificar el timbrado.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var outcome = await invoiceStamper.VerifyAsync(draft, cliente, DateTime.Now, cancellationToken);
        return RedirectToStampOutcome(outcome, id, isVerification: true);
    }

    [HttpGet]
    public async Task<IActionResult> Issued(int id, CancellationToken cancellationToken)
    {
        var invoice = await issuedInvoiceRepository.GetAsync(id, cancellationToken);
        if (invoice is null)
        {
            return NotFound();
        }

        var providerCapabilities = stampProvider.CapabilitiesFor(invoice.ProviderName);

        // Abrir el detalle es una de las dos formas de consultar el estado: la otra es el
        // botón explícito. Solo la consulta puede dejar la Factura Cancelada.
        if (providerCapabilities.CanQueryStatus && !invoice.IsCancelled &&
            !string.IsNullOrWhiteSpace(invoice.ProviderInvoiceId))
        {
            var refresh = await invoiceCanceller.RefreshStatusAsync(invoice, DateTime.Now, cancellationToken);
            if (!refresh.Succeeded)
            {
                TempData["Warning"] = refresh.Message;
            }
        }

        var cliente = await clienteRepository.GetAsync(invoice.ClienteId, cancellationToken);
        var issued = await issuedInvoiceRepository.ListAsync(cancellationToken);
        var payments = await paymentRepository.ListAsync(cancellationToken);
        var ledger = new PaymentLedger(payments);
        var saldo = ledger.RemainingBalance(invoice);
        return View(new IssuedInvoiceViewModel
        {
            Invoice = invoice,
            Cliente = cliente,
            ProviderCanSendEmail = providerCapabilities.CanSendEmail,
            ProviderCanQueryStatus = providerCapabilities.CanQueryStatus,
            CancellationCandidates = CancellationCandidates(issued, invoice.Id),
            CanRegisterPayment = invoice.CanBePaid && saldo > 0m,
            SaldoInsoluto = saldo,
        });
    }

    /// <summary>
    /// Envía la Factura timbrada al correo vigente del Cliente. Si falta el correo o el
    /// Proveedor de timbrado no declara la capacidad, no se llama al proveedor y se explica.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendEmail(int id, CancellationToken cancellationToken)
    {
        var invoice = await issuedInvoiceRepository.GetAsync(id, cancellationToken);
        if (invoice is null)
        {
            return NotFound();
        }

        var cliente = await clienteRepository.GetAsync(invoice.ClienteId, cancellationToken);
        if (cliente is null)
        {
            TempData["Error"] = "El Cliente de la factura ya no existe; no se puede enviar el correo.";
            return RedirectToAction(nameof(Issued), new { id });
        }

        var outcome = await invoiceEmailSender.SendAsync(invoice, cliente, DateTime.Now, cancellationToken);
        if (outcome.Sent)
        {
            TempData["Success"] = outcome.Message;
        }
        else
        {
            TempData["Error"] = outcome.Message;
        }

        return RedirectToAction(nameof(Issued), new { id });
    }

    /// <summary>
    /// Pide la cancelación de la Factura. El resultado inmediato solo deja la solicitud en
    /// trámite o rechazada; el estado final se confirma consultando al SAT.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(
        int id,
        string? reason,
        string? replacementUuid,
        string? returnTo,
        CancellationToken cancellationToken)
    {
        var invoice = await issuedInvoiceRepository.GetAsync(id, cancellationToken);
        if (invoice is null)
        {
            return NotFound();
        }

        var replacementWarning = await MissingReplacementWarningAsync(
            reason,
            replacementUuid,
            cancellationToken);

        var outcome = await invoiceCanceller.CancelAsync(
            invoice,
            reason,
            replacementUuid,
            DateTime.Now,
            cancellationToken);

        if (replacementWarning is not null)
        {
            TempData["Warning"] = replacementWarning;
        }

        if (outcome.Requested)
        {
            TempData["Success"] = outcome.Message;
        }
        else
        {
            TempData["Error"] = outcome.Message;
        }

        return string.Equals(returnTo, "history", StringComparison.Ordinal)
            ? RedirectToAction(nameof(Index))
            : RedirectToAction(nameof(Issued), new { id });
    }

    /// <summary>
    /// Con el motivo 01 la sustituta puede no estar en el Historial: se avisa, no se bloquea.
    /// </summary>
    private async Task<string?> MissingReplacementWarningAsync(
        string? reason,
        string? replacementUuid,
        CancellationToken cancellationToken)
    {
        if (!CancellationReasonCatalog.RequiresReplacementUuid(reason) ||
            !Guid.TryParse(replacementUuid?.Trim(), out var replacement))
        {
            return null;
        }

        var issued = await issuedInvoiceRepository.ListAsync(cancellationToken);
        if (issued.Any(invoice => Guid.TryParse(invoice.Uuid, out var uuid) && uuid == replacement))
        {
            return null;
        }

        return $"El UUID de sustitución {replacement.ToString().ToUpperInvariant()} no está en el Historial. " +
               "La cancelación se envió igualmente; verifica que la Factura sustituta exista en el SAT.";
    }

    /// <summary>
    /// Consulta el estado directamente al SAT. Es la única acción que puede dejar la Factura
    /// Cancelada y también actualiza la cancelabilidad que se muestra en el detalle.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RefreshStatus(int id, CancellationToken cancellationToken)
    {
        var invoice = await issuedInvoiceRepository.GetAsync(id, cancellationToken);
        if (invoice is null)
        {
            return NotFound();
        }

        var outcome = await invoiceCanceller.RefreshStatusAsync(invoice, DateTime.Now, cancellationToken);
        if (outcome.Succeeded)
        {
            TempData["Success"] = outcome.Message;
        }
        else
        {
            TempData["Error"] = outcome.Message;
        }

        return RedirectToAction(nameof(Issued), new { id });
    }

    /// <summary>
    /// Descarga el acuse de cancelación que el SAT devolvió al recibir o rechazar la solicitud.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> DownloadCancellationAcknowledgement(
        int id,
        CancellationToken cancellationToken)
    {
        var invoice = await issuedInvoiceRepository.GetAsync(id, cancellationToken);
        if (invoice is null)
        {
            return NotFound();
        }

        if (!invoice.HasCancellationAcknowledgement)
        {
            TempData["Error"] = CancellationMessages.MissingAcknowledgement;
            return RedirectToAction(nameof(Issued), new { id });
        }

        byte[] content;
        try
        {
            content = Convert.FromBase64String(invoice.CancellationAcknowledgement!);
        }
        catch (FormatException)
        {
            TempData["Error"] = CancellationMessages.UnreadableAcknowledgement;
            return RedirectToAction(nameof(Issued), new { id });
        }

        return File(content, "application/xml", $"{invoice.Uuid}-acuse-cancelacion.xml");
    }

    [HttpGet]
    public Task<IActionResult> DownloadXml(int id, CancellationToken cancellationToken) =>
        DownloadAsync(
            id,
            (provider, invoice) => provider.DownloadXmlAsync(invoice.ToStampReference(), cancellationToken),
            invoice => invoice.XmlContent,
            invoice => $"{(string.IsNullOrWhiteSpace(invoice.Uuid) ? invoice.ProviderInvoiceId : invoice.Uuid)}.xml",
            "application/xml",
            cancellationToken);

    [HttpGet]
    public Task<IActionResult> DownloadPdf(int id, CancellationToken cancellationToken) =>
        DownloadAsync(
            id,
            (provider, invoice) => provider.DownloadPdfAsync(invoice.ToStampReference(), cancellationToken),
            invoice => invoice.PdfContent,
            invoice => $"{(string.IsNullOrWhiteSpace(invoice.Uuid) ? invoice.ProviderInvoiceId : invoice.Uuid)}.pdf",
            "application/pdf",
            cancellationToken);

    private async Task<IActionResult> DownloadAsync(
        int id,
        Func<IStampProvider, IssuedInvoice, Task<Result<StampFile>>> download,
        Func<IssuedInvoice, byte[]?> storedContent,
        Func<IssuedInvoice, string> storedFileName,
        string storedContentType,
        CancellationToken cancellationToken)
    {
        var invoice = await issuedInvoiceRepository.GetAsync(id, cancellationToken);
        if (invoice is null)
        {
            return NotFound();
        }

        if (storedContent(invoice) is { Length: > 0 } content)
        {
            return File(content, storedContentType, storedFileName(invoice));
        }

        if (string.IsNullOrWhiteSpace(invoice.ProviderInvoiceId))
        {
            TempData["Error"] = "Esta factura no tiene identificador del Proveedor de timbrado; no se puede descargar.";
            return RedirectToAction(nameof(Issued), new { id });
        }

        var file = await download(stampProvider, invoice);
        if (!file.IsSuccess)
        {
            TempData["Error"] = string.Join(" ", file.Errors.Select(error => error.Message));
            return RedirectToAction(nameof(Issued), new { id });
        }

        return File(file.Value!.Content, file.Value!.ContentType, file.Value.FileName);
    }

    private async Task<Result<CfdiImportResult>> ImportCfdiAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        using var stream = file.OpenReadStream();
        var parsed = CfdiParser.Parse(stream);
        return parsed.IsSuccess
            ? await cfdiImportService.ImportAsync(parsed.Value!, cancellationToken)
            : Result<CfdiImportResult>.Failure(parsed.Errors);
    }

    private void SetLoadError(IReadOnlyList<ValidationError> errors) =>
        TempData["Error"] = string.Join(" ", errors.Select(error => error.Message));

    /// <summary>
    /// Ninguna acción de edición puede tocar un borrador con un timbrado en duda.
    /// </summary>
    private bool BlockIfUncertain(DraftInvoice draft)
    {
        if (!draft.IsStampUncertain)
        {
            return false;
        }

        TempData["Error"] = StampMessages.Locked;
        return true;
    }

    private IActionResult RedirectToStampOutcome(StampOutcome outcome, int draftId, bool isVerification)
    {
        if (outcome.Status == StampOutcomeStatus.Stamped && outcome.Invoice is not null)
        {
            TempData["Success"] = outcome.Message;
            return RedirectToAction(nameof(Issued), new { id = outcome.Invoice.Id });
        }

        if (isVerification && outcome.Status == StampOutcomeStatus.Rejected)
        {
            TempData["Success"] = outcome.Message;
            return RedirectToAction(nameof(Edit), new { id = draftId });
        }

        // El panel de resultado incierto ya explica qué pasó; no se duplica el aviso.
        if (outcome.Status == StampOutcomeStatus.Uncertain && outcome.Message == StampMessages.Uncertain)
        {
            return RedirectToAction(nameof(Edit), new { id = draftId });
        }

        TempData["Error"] = outcome.Message;
        return RedirectToAction(nameof(Edit), new { id = draftId });
    }

    private static string FormatFactor(decimal? factor) =>
        factor?.ToString("0.######", CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>
    /// Facturas que se pueden elegir como sustituta con el motivo 01. Se excluye la que se está
    /// cancelando y las que ya están canceladas.
    /// </summary>
    private static IReadOnlyList<IssuedInvoice> CancellationCandidates(
        IEnumerable<IssuedInvoice> issued,
        int? excludeId = null) =>
        issued
            .Where(invoice => !invoice.IsCancelled && invoice.Id != excludeId)
            .ToList();

    /// <summary>
    /// Informa cuántos Conceptos entraron al Borrador y, si hubo Lista negra, cuáles se
    /// retiraron con su SKU y descripción. Cuando no entra ninguno, lo dice explícitamente.
    /// </summary>
    private static string BuildLoadMessage(CfdiImportResult result)
    {
        var loaded = result.Draft.Concepts.Count;
        var retired = result.RetiredConcepts;
        if (retired.Count == 0)
        {
            return $"Se cargaron {loaded} Conceptos del CFDI de origen.";
        }

        var retiredDetail = string.Join(
            "; ",
            retired.Select(concept => $"{concept.Sku} — {concept.Description}"));
        if (loaded == 0)
        {
            return retired.Count == 1
                ? $"Se retiró el único Concepto del CFDI de origen por estar en Lista negra: {retiredDetail}. No queda nada que facturar en el borrador."
                : $"Se retiraron los {retired.Count} Conceptos del CFDI de origen por estar en Lista negra: {retiredDetail}. No queda nada que facturar en el borrador.";
        }

        var loadedText = loaded == 1
            ? "Se cargó 1 Concepto del CFDI de origen."
            : $"Se cargaron {loaded} Conceptos del CFDI de origen.";
        var retiredText = retired.Count == 1
            ? "Se retiró 1 Concepto por estar en Lista negra"
            : $"Se retiraron {retired.Count} Conceptos por estar en Lista negra";

        return $"{loadedText} {retiredText}: {retiredDetail}.";
    }

    private static StampRequest BuildStampRequest(DraftInvoice draft, Emisor emisor, Cliente cliente, DateTime issuedAt) => new(
        emisor.Rfc,
        emisor.LegalName,
        emisor.RegimenFiscal,
        emisor.ExpeditionPostalCode,
        emisor.Serie,
        cliente.Rfc,
        cliente.LegalName,
        cliente.PostalCode,
        cliente.RegimenFiscal,
        draft.UsoCfdi!,
        draft.Subtotal,
        draft.Taxes,
        draft.Total,
        draft.Concepts
            .Select(concept => new StampRequestConcept(
                concept.ProductSatKey,
                concept.UnitKey,
                concept.Description,
                concept.Quantity,
                concept.UnitValue,
                concept.TaxRate,
                concept.Unit))
            .ToList(),
        issuedAt,
        draft.FormaPago,
        draft.MetodoPago,
        draft.Moneda,
        draft.TipoCambio!.Value);
}
