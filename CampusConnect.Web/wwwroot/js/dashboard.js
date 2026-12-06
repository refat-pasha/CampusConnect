// Dashboard chart rendering.
//
// Every canvas is paired with a sibling <script type="application/json"> block holding its
// series, so no data is interpolated into JavaScript by the server. Each chart is looked up by
// the id the server assigned, which means hiding one widget never shifts the others.
(function () {
    "use strict";

    // Chart.js is vendored, but a deployment can still be missing or blocked the file. Rendering
    // nothing silently would look like a broken page, so each canvas is replaced with an
    // explanation instead.
    if (typeof window.Chart === "undefined") {
        document.querySelectorAll(".chart-canvas-wrap canvas").forEach(function (canvas) {
            var wrap = canvas.parentElement;
            if (!wrap) { return; }

            var note = document.createElement("p");
            note.className = "chart-empty";
            note.textContent = "Charts could not be loaded. The figures above are still accurate.";
            wrap.replaceChildren(note);
        });
        return;
    }

    // One restrained palette, cycling per dataset so adjacent charts stay visually distinct.
    var PALETTE = [
        "#4f6df5", "#0ea5a4", "#f59e0b", "#ec4899",
        "#8b5cf6", "#10b981", "#ef4444", "#64748b"
    ];

    function readSeries(canvas) {
        var node = document.getElementById("data-" + canvas.id);
        if (!node) { return []; }

        try {
            var parsed = JSON.parse(node.textContent || "[]");
            return Array.isArray(parsed) ? parsed : [];
        } catch (e) {
            // Malformed payload must not take the whole dashboard down.
            return [];
        }
    }

    function baseOptions(valueFormatter) {
        return {
            responsive: true,
            maintainAspectRatio: false,
            animation: { duration: 350 },
            plugins: {
                legend: { display: false },
                tooltip: {
                    callbacks: { label: valueFormatter }
                }
            }
        };
    }
    function renderBar(canvas, series, hasSecondary) {
        var labels = series.map(function (p) { return p.label; });
        var datasets = [{
            label: "Total",
            data: series.map(function (p) { return Number(p.value) || 0; }),
            backgroundColor: PALETTE[0],
            borderRadius: 4,
            maxBarThickness: 46
        }];

        if (hasSecondary) {
            // Attendance-style pairing: held sessions against sessions actually attended.
            datasets.push({
                label: "Attended",
                data: series.map(function (p) { return Number(p.secondary) || 0; }),
                backgroundColor: PALETTE[1],
                borderRadius: 4,
                maxBarThickness: 46
            });
        }

        var options = baseOptions(function (ctx) {
            return ctx.dataset.label + ": " + ctx.parsed.y.toLocaleString();
        });

        options.scales = {
            x: {
                grid: { display: false },
                // Long course codes overlap badly on a narrow screen; Chart.js rotates them.
                ticks: { maxRotation: 45, minRotation: 0, autoSkip: true }
            },
            y: { beginAtZero: true, ticks: { precision: 0 } }
        };

        // A single dataset needs no legend; the paired one does, or the colours are unexplained.
        if (hasSecondary) {
            options.plugins.legend = { display: true, position: "bottom" };
        }

        return new window.Chart(canvas.getContext("2d"), {
            type: "bar",
            data: { labels: labels, datasets: datasets },
            options: options
        });
    }

    function renderDoughnut(canvas, series) {
        var colors = series.map(function (_, i) { return PALETTE[i % PALETTE.length]; });

        var options = baseOptions(function (ctx) {
            var raw = ctx.parsed;
            // Values are counts for most charts but money for the finance ones. A currency
            // figure is large enough that showing it to the cent is noise.
            return Math.abs(raw) >= 1000
                ? (ctx.label || "") + ": " + raw.toLocaleString(undefined, { maximumFractionDigits: 0 })
                : (ctx.label || "") + ": " + raw.toLocaleString();
        });

        options.plugins.legend = { display: true, position: "right" };
        options.cutout = "58%";

        return new window.Chart(canvas.getContext("2d"), {
            type: "doughnut",
            data: {
                labels: series.map(function (p) { return p.label; }),
                datasets: [{
                    data: series.map(function (p) { return Number(p.value) || 0; }),
                    backgroundColor: colors,
                    borderWidth: 2,
                    borderColor: "#ffffff"
                }]
            },
            options: options
        });
    }
    function renderLine(canvas, series) {
        var options = baseOptions(function (ctx) {
            return ctx.parsed.y.toLocaleString();
        });

        options.scales = {
            x: { grid: { display: false }, ticks: { maxRotation: 0, autoSkip: true } },
            y: { beginAtZero: true, ticks: { precision: 0 } }
        };

        return new window.Chart(canvas.getContext("2d"), {
            type: "line",
            data: {
                labels: series.map(function (p) { return p.label; }),
                datasets: [{
                    label: "Registrations",
                    data: series.map(function (p) { return Number(p.value) || 0; }),
                    borderColor: PALETTE[0],
                    backgroundColor: "rgba(79, 109, 245, 0.14)",
                    fill: true,
                    tension: 0.28,
                    pointRadius: 3,
                    pointBackgroundColor: PALETTE[0]
                }]
            },
            options: options
        });
    }

    document.querySelectorAll("canvas[data-chart-kind]").forEach(function (canvas) {
        var series = readSeries(canvas);
        if (!series.length) { return; }

        var kind = canvas.getAttribute("data-chart-kind");
        var hasSecondary = canvas.getAttribute("data-chart-has-secondary") === "true";

        try {
            if (kind === "Doughnut") {
                renderDoughnut(canvas, series);
            } else if (kind === "Line") {
                renderLine(canvas, series);
            } else {
                renderBar(canvas, series, hasSecondary);
            }
        } catch (e) {
            // One unrenderable chart must not stop the others from drawing.
            if (window.console && window.console.warn) {
                window.console.warn("Chart '" + canvas.id + "' could not be drawn.", e);
            }
        }
    });
})();