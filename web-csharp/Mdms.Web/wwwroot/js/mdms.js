// Small enhancements only: every page works without JavaScript.
(function () {
  "use strict";
  var root = document.documentElement;

  // Light / dark theme, remembered in the browser.
  document.querySelectorAll("[data-theme-toggle]").forEach(function (button) {
    button.addEventListener("click", function () {
      var dark = root.dataset.theme !== "dark";
      if (dark) root.dataset.theme = "dark"; else delete root.dataset.theme;
      try { localStorage.setItem("mdms.theme", dark ? "dark" : "light"); } catch (e) { }
    });
  });

  // Sidebar: slides in on small screens, collapses on large ones.
  document.querySelectorAll("[data-sidebar-toggle]").forEach(function (el) {
    el.addEventListener("click", function () {
      var small = window.matchMedia("(max-width: 900px)").matches;
      document.body.classList.toggle(small ? "sidebar-open" : "sidebar-collapsed");
    });
  });

  // Close open dropdowns (bell, profile menu) on an outside click or Escape.
  function closeMenus(except) {
    document.querySelectorAll("details[open]").forEach(function (d) { if (d !== except) d.removeAttribute("open"); });
  }
  document.addEventListener("click", function (e) {
    var inside = e.target.closest ? e.target.closest("details") : null;
    closeMenus(inside);
  });
  document.addEventListener("keydown", function (e) { if (e.key === "Escape") closeMenus(null); });

  // Filters: changing a dropdown or date submits its form, so the server does the filtering
  // and the choice stays in the address. A new filter always starts at page 1.
  document.querySelectorAll("[data-autosubmit]").forEach(function (input) {
    input.addEventListener("change", function () { input.form && input.form.submit(); });
  });

  // Print / Save as PDF.
  document.querySelectorAll("[data-print]").forEach(function (button) {
    button.addEventListener("click", function () { window.print(); });
  });

  // Password rules tick green while typing (the server checks them again).
  var rules = [
    function (p) { return p.length >= 8; },
    function (p) { return /[A-Z]/.test(p); },
    function (p) { return /[a-z]/.test(p); },
    function (p) { return /\d/.test(p); },
    function (p) { return /[^A-Za-z0-9]/.test(p); }
  ];
  document.querySelectorAll("[data-password-rules]").forEach(function (input) {
    var items = input.form ? input.form.querySelectorAll(".rules li") : [];
    function update() {
      items.forEach(function (li, i) { li.classList.toggle("ok", !!rules[i] && rules[i](input.value)); });
    }
    input.addEventListener("input", update);
    update();
  });

  // Submit buttons show "Saving…" and cannot be pressed twice.
  document.querySelectorAll("form").forEach(function (form) {
    form.addEventListener("submit", function () {
      var button = form.querySelector("[data-busy-text]");
      if (button) { button.disabled = true; button.textContent = button.dataset.busyText; }
    });
  });

  // Toasts close by themselves after a few seconds.
  document.querySelectorAll("[data-toast]").forEach(function (toast) {
    var close = function () { toast.remove(); };
    var button = toast.querySelector("[data-toast-close]");
    if (button) button.addEventListener("click", close);
    setTimeout(close, 6000);
  });
})();
