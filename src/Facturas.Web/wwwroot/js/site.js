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
    function syncCancellationDialog() {
        var reason = document.getElementById("cancelReason");
        var group = document.getElementById("cancelReplacementGroup");
        var input = document.getElementById("cancelReplacementUuid");
        if (!reason || !group || !input) {
            return;
        }

        var requiresReplacement = reason.value === "01";
        group.hidden = !requiresReplacement;
        input.required = requiresReplacement;
        if (!requiresReplacement) {
            input.value = "";
        }
    }

    document.addEventListener("DOMContentLoaded", function () {
        var dialog = document.getElementById("cancelInvoiceDialog");
        if (!dialog) {
            return;
        }

        var reason = document.getElementById("cancelReason");
        if (reason) {
            reason.addEventListener("change", syncCancellationDialog);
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
                reason.value = "02";
            }
            var replacement = document.getElementById("cancelReplacementUuid");
            if (replacement) {
                replacement.value = "";
            }
            syncCancellationDialog();

            window.bootstrap.Modal.getOrCreateInstance(dialog).show();
        });
    });
})();
