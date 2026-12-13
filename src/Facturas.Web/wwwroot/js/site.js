// Utilidades compartidas por los formularios que guardan por AJAX.
(function () {
    "use strict";

    window.Facturas = window.Facturas || {};

    // Envía un formulario por POST y devuelve { ok, data } con la respuesta JSON.
    window.Facturas.postForm = function (url, fields, token) {
        var body = new URLSearchParams();
        Object.keys(fields).forEach(function (name) {
            body.set(name, fields[name]);
        });
        if (token) {
            body.set("__RequestVerificationToken", token);
        }

        return fetch(url, {
            method: "POST",
            headers: {
                "Content-Type": "application/x-www-form-urlencoded; charset=UTF-8",
                "RequestVerificationToken": token || "",
                "X-Requested-With": "XMLHttpRequest",
                Accept: "application/json"
            },
            body: body.toString()
        }).then(function (response) {
            return response.json().then(function (data) {
                return { ok: response.ok, data: data };
            });
        });
    };

    // El UUID de sustitución solo aplica al motivo 01 y se puede elegir del Historial o
    // escribir a mano. Un único diálogo sirve al detalle y al Historial.
    function selectedCancellationReason(reason) {
        return reason && reason.selectedIndex >= 0
            ? reason.options[reason.selectedIndex]
            : null;
    }

    function requiresCancellationReplacement(reason) {
        var option = selectedCancellationReason(reason);
        return option ? option.getAttribute("data-requires-replacement") === "true" : false;
    }

    function updateCancellationWarning() {
        var reason = document.getElementById("cancelReason");
        var input = document.getElementById("cancelReplacementUuid");
        var warning = document.getElementById("cancelReplacementWarning");
        if (!reason || !input || !warning) {
            return;
        }

        var value = (input.value || "").trim().toUpperCase();
        if (!requiresCancellationReplacement(reason) || !value) {
            warning.classList.add("d-none");
            return;
        }

        var options = document.querySelectorAll("#cancelReplacementOptions option");
        var found = Array.prototype.some.call(options, function (option) {
            return (option.value || "").trim().toUpperCase() === value;
        });
        warning.classList.toggle("d-none", found);
    }

    function syncCancellationDialog() {
        var reason = document.getElementById("cancelReason");
        var group = document.getElementById("cancelReplacementGroup");
        var input = document.getElementById("cancelReplacementUuid");
        if (!reason || !group || !input) {
            return;
        }

        var requiresReplacement = requiresCancellationReplacement(reason);
        group.hidden = !requiresReplacement;
        input.required = requiresReplacement;
        if (!requiresReplacement) {
            input.value = "";
        }
        updateCancellationWarning();
    }

    document.addEventListener("DOMContentLoaded", function () {
        var dialog = document.getElementById("cancelInvoiceDialog");
        if (!dialog) {
            return;
        }

        var reason = document.getElementById("cancelReason");
        var replacement = document.getElementById("cancelReplacementUuid");
        if (reason) {
            reason.addEventListener("change", syncCancellationDialog);
        }
        if (replacement) {
            replacement.addEventListener("input", updateCancellationWarning);
            replacement.addEventListener("blur", updateCancellationWarning);
        }
        syncCancellationDialog();

        document.addEventListener("click", function (event) {
            var button = event.target instanceof Element
                ? event.target.closest("[data-cancel-invoice]")
                : null;
            if (!button) {
                return;
            }

            var id = document.getElementById("cancelInvoiceId");
            if (id) {
                id.value = button.getAttribute("data-cancel-invoice") || "";
            }

            var folio = document.getElementById("cancelInvoiceFolio");
            if (folio) {
                folio.textContent = button.getAttribute("data-cancel-folio") || "";
            }

            if (reason) {
                reason.value = reason.getAttribute("data-default-reason") || reason.value;
            }
            if (replacement) {
                replacement.value = "";
            }
            syncCancellationDialog();

            window.bootstrap.Modal.getOrCreateInstance(dialog).show();
        });
    });
})();
