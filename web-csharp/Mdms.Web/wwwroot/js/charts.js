// Draws every <canvas data-chart="…"> with Chart.js (served from wwwroot/vendor, no CDN).
// The numbers come from the server (API data); the colours come from the CSS theme,
// so charts follow light / dark mode and are redrawn when the theme is switched.
(function () {
  "use strict";
  var canvases = document.querySelectorAll("canvas[data-chart]");
  if (canvases.length === 0) return;

  var script = document.currentScript;
  var charts = [];

  function css(name) {
    return getComputedStyle(document.documentElement).getPropertyValue(name).trim();
  }

  function theme() {
    var series = [];
    for (var i = 1; i <= 8; i++) series.push(css("--series-" + i));
    return {
      text: css("--text-muted"),
      grid: css("--chart-grid"),
      surface: css("--surface"),
      single: css("--chart-1"),
      series: series
    };
  }

  function number(value, maximumFractionDigits = 2) {
    return Number(value).toLocaleString("en-IN", { maximumFractionDigits: maximumFractionDigits });
  }

  function consumptionTick(value, index, ticks) {
    var previous = ticks[index - 1];
    var next = ticks[index + 1];
    var gap = Math.min(previous ? Math.abs(value - previous.value) : Infinity,
      next ? Math.abs(next.value - value) : Infinity);
    var digits = gap > 0 && gap < 0.01 ? Math.min(20, Math.ceil(-Math.log10(gap))) : 2;
    return number(value, digits);
  }

  function config(spec, t) {
    var many = spec.series.length > 1;
    var line = spec.type === "line";
    var datasets = spec.series.map(function (s, i) {
      var color = many ? t.series[i % t.series.length] : t.single;
      return {
        label: s.label,
        data: s.values,
        backgroundColor: color,
        borderColor: color,
        borderWidth: line ? 2 : 0,
        borderRadius: line ? 0 : 4,
        maxBarThickness: 46,
        pointRadius: line && spec.labels.length <= 60 ? 3 : 0, // long periods: a clean line, points on hover
        pointHoverRadius: line ? 4 : 0,
        pointBackgroundColor: color,
        pointBorderColor: t.surface,
        tension: 0.25,
        fill: false
      };
    });
    return {
      type: line ? "line" : "bar",
      data: { labels: spec.labels, datasets: datasets },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? false : { duration: 300 },
        interaction: { mode: "index", intersect: false },
        plugins: {
          legend: { display: many, position: "bottom", labels: { color: t.text, boxWidth: 12, usePointStyle: true } },
          tooltip: {
            callbacks: {
              label: function (item) {
                return (many ? item.dataset.label + ": " : "") + number(item.parsed.y) + " " + spec.unit;
              }
            }
          }
        },
        scales: {
          x: { ticks: { color: t.text, autoSkip: true, maxRotation: 0 }, grid: { display: false }, border: { color: t.grid } },
          y: {
            beginAtZero: true,
            ticks: { color: t.text, callback: spec.unit === "kWh" ? consumptionTick : function (v) { return number(v); } },
            grid: { color: t.grid },
            border: { display: false },
            title: { display: true, text: spec.unit, color: t.text }
          }
        }
      }
    };
  }

  function drawAll() {
    charts.forEach(function (c) { c.destroy(); });
    charts = [];
    var t = theme();
    Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
    canvases.forEach(function (canvas) {
      try {
        charts.push(new Chart(canvas, config(JSON.parse(canvas.dataset.chart), t)));
      } catch (e) {
        if (window.console) console.error("Chart could not be drawn", e);
      }
    });
  }

  function start() {
    drawAll();
    // Redraw with the other colours when the theme toggle changes <html data-theme>.
    new MutationObserver(drawAll).observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
  }

  if (window.Chart) { start(); return; }
  var lib = document.createElement("script");
  lib.src = script.dataset.chartjs;
  lib.onload = start;
  document.head.appendChild(lib);
})();
