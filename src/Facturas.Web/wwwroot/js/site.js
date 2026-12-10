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
})();
