// ═══════════════════════════════════════════════════════════════
//  Market mode charts
// ═══════════════════════════════════════════════════════════════
// Blazor pages call these with plain numbers, e.g.
//     await JS.InvokeVoidAsync("marketCharts.hourly", "hourlyChart", labels, revenue, items, "Revenue", "Items sold");
// All the Chart.js look-and-feel lives here (copied from the old Django templates),
// so the C# side never has to build chart settings.
//
// Chart.js itself is stored in the app (js/vendor/chart.umd.min.js), not loaded from the internet,
// so the charts still draw when the phone is offline.

window.marketCharts = (function () {
    "use strict";

    // Reads a colour from the CSS variables in app.css, e.g. cssVar('--chart-1')
    function cssVar(name) {
        return getComputedStyle(document.documentElement).getPropertyValue(name).trim();
    }

    // Shared Chart.js settings, set once the first time a chart is drawn
    var defaultsSet = false;
    function setDefaults() {
        if (defaultsSet) return;
        Chart.defaults.font.family = "'Poppins', sans-serif";
        Chart.defaults.font.size = 12;
        Chart.defaults.color = cssVar('--chart-tick');
        Chart.defaults.plugins.legend.display = false;
        Chart.defaults.plugins.tooltip.backgroundColor = cssVar('--text-dark');
        Chart.defaults.plugins.tooltip.padding = 10;
        Chart.defaults.plugins.tooltip.cornerRadius = 8;
        defaultsSet = true;
    }

    // Draws a chart on the <canvas id="...">. If a chart is already there (the page is redrawing
    // with new data), the old one is removed first, otherwise Chart.js complains.
    function draw(canvasId, config) {
        var canvas = document.getElementById(canvasId);
        if (!canvas || !window.Chart) return;
        setDefaults();
        var old = Chart.getChart(canvas);
        if (old) old.destroy();
        new Chart(canvas, config);
    }

    function gradient(ctx, area, from, to) {
        var g = ctx.createLinearGradient(0, area.bottom, 0, area.top);
        g.addColorStop(0, from);
        g.addColorStop(1, to);
        return g;
    }

    // Tiny charts inside the KPI cards have no axes
    var noAxes = { x: { display: false }, y: { display: false } };

    return {
        // Revenue line + items-sold bars per hour (two y axes). Used by the detail page and the dashboard.
        hourly: function (canvasId, labels, revenue, items, revenueLabel, itemsLabel) {
            var tick = cssVar('--chart-tick'), grid = cssVar('--chart-grid'), accent = cssVar('--chart-1'), surface = cssVar('--surface-page');
            draw(canvasId, {
                data: {
                    labels: labels,
                    datasets: [
                        {
                            type: 'line', label: revenueLabel, data: revenue, yAxisID: 'y', order: 0,
                            borderColor: accent, backgroundColor: 'rgba(232,146,124,0.14)', fill: true, tension: 0.35,
                            borderWidth: 2.5, pointBackgroundColor: accent, pointBorderColor: surface,
                            pointBorderWidth: 2, pointRadius: 4, pointHoverRadius: 6
                        },
                        {
                            type: 'bar', label: itemsLabel, data: items, yAxisID: 'y1', order: 1,
                            borderRadius: 6, maxBarThickness: 26,
                            backgroundColor: function (c) {
                                var a = c.chart.chartArea;
                                return a ? gradient(c.chart.ctx, a, 'rgba(224,177,94,0.30)', 'rgba(224,177,94,0.80)') : 'rgba(224,177,94,0.6)';
                            }
                        }
                    ]
                },
                options: {
                    responsive: true, maintainAspectRatio: false,
                    interaction: { mode: 'index', intersect: false },
                    scales: {
                        x: { grid: { display: false }, ticks: { color: tick }, border: { display: false } },
                        y: { position: 'left', beginAtZero: true, grid: { color: grid }, border: { display: false },
                             ticks: { color: tick, callback: function (v) { return '$' + v; } } },
                        y1: { position: 'right', beginAtZero: true, grid: { display: false }, border: { display: false },
                              ticks: { color: tick, precision: 0 } }
                    }
                }
            });
        },

        // Little bar chart in the "Live Revenue" card (revenue per hour)
        sparkBars: function (canvasId, values) {
            draw(canvasId, {
                type: 'bar',
                data: {
                    labels: values.map(function (_, i) { return i; }),
                    datasets: [{ data: values, backgroundColor: 'rgba(232,146,124,0.55)', borderRadius: 3, maxBarThickness: 14 }]
                },
                options: { responsive: true, maintainAspectRatio: false, scales: noAxes, plugins: { tooltip: { enabled: false } } }
            });
        },

        // Little line chart in the "Avg Sale Value" card (each sale's total, oldest first)
        sparkLine: function (canvasId, values) {
            draw(canvasId, {
                type: 'line',
                data: {
                    labels: values.map(function (_, i) { return i; }),
                    datasets: [{ data: values, borderColor: cssVar('--chart-1'), borderWidth: 2, tension: 0.4, pointRadius: 0,
                                 fill: true, backgroundColor: 'rgba(232,146,124,0.12)' }]
                },
                options: { responsive: true, maintainAspectRatio: false, scales: noAxes, plugins: { tooltip: { enabled: false } } }
            });
        },

        // Cash vs card doughnut in the "Performance" panel
        payment: function (canvasId, cash, card) {
            draw(canvasId, {
                type: 'doughnut',
                data: {
                    labels: ['Cash', 'Card'],
                    datasets: [{ data: [cash, card], backgroundColor: [cssVar('--chart-2'), cssVar('--chart-3')],
                                 borderColor: cssVar('--surface-page'), borderWidth: 4 }]
                },
                options: { responsive: true, maintainAspectRatio: false, cutout: '72%' }
            });
        }
    };
})();
