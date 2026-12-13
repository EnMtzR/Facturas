(function () {
    "use strict";

    function parseNumber(value) {
        var parsed = parseFloat(value);
        return isNaN(parsed) ? 0 : parsed;
    }

    function formatNumber(value) {
        return value.toFixed(2);
    }

    function syncRow(row) {
        var previous = row.querySelector("[data-payment-previous]");
        var paid = row.querySelector("[data-payment-paid]");
        var remaining = row.querySelector("[data-payment-remaining]");
        if (!previous || !paid || !remaining) {
            return;
        }

        var value = parseNumber(previous.value) - parseNumber(paid.value);
        remaining.value = value.toFixed(6);
    }

    function syncSummary() {
        var sum = 0;
        var rows = document.querySelectorAll("[data-payment-row]");
        rows.forEach(function (row) {
            var include = row.querySelector("[data-payment-include]");
            var paid = row.querySelector("[data-payment-paid]");
            if (include && include.checked && paid) {
                sum += parseNumber(paid.value);
            }
        });

        var sumLabel = document.getElementById("payment-paid-sum");
        if (sumLabel) {
            sumLabel.textContent = formatNumber(sum);
        }

        var total = document.getElementById("total");
        var warning = document.getElementById("payment-sum-warning");
        if (total && warning) {
            var matches = Math.abs(sum - parseNumber(total.value)) < 0.000001;
            warning.classList.toggle("d-none", matches);
        }
    }

    document.addEventListener("input", function (event) {
        var target = event.target;
        if (!(target instanceof Element)) {
            return;
        }

        if (target.matches("[data-payment-previous], [data-payment-paid]")) {
            var row = target.closest("[data-payment-row]");
            if (row) {
                syncRow(row);
            }
            syncSummary();
            return;
        }

        if (target.id === "total") {
            syncSummary();
        }
    });

    document.addEventListener("change", function (event) {
        var target = event.target;
        if (target instanceof Element && target.matches("[data-payment-include]")) {
            syncSummary();
        }
    });

    document.addEventListener("DOMContentLoaded", function () {
        var filter = document.getElementById("payment-filter-form");
        if (filter) {
            ["filter-cliente", "filter-moneda"].forEach(function (id) {
                var input = document.getElementById(id);
                if (input) {
                    input.addEventListener("change", function () {
                        filter.submit();
                    });
                }
            });
        }

        document.querySelectorAll("[data-payment-row]").forEach(syncRow);
        syncSummary();
    });
})();
