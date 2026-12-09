// Small enhancements only: every page works without JavaScript.
(function () {
  "use strict";
  var root = document.documentElement;
  function setupMeterAssignment(form) {
    var newCustomer = form.querySelector('#owner-new');
    if (!newCustomer) return;
    var ownerFields = form.querySelector('[data-owner-fields]');
    var customerFields = form.querySelector('[data-customer-fields]');
    function updateAssignment() {
      ownerFields.hidden = newCustomer.checked;
      customerFields.hidden = !newCustomer.checked;
      ownerFields.querySelector('select').disabled = newCustomer.checked;
      ownerFields.querySelector('select').required = !newCustomer.checked;
      customerFields.querySelectorAll('input').forEach(function (input) {
        input.disabled = !newCustomer.checked;
        input.required = newCustomer.checked;
      });
    }
    form.querySelectorAll('[name="OwnerMode"]').forEach(function (radio) { radio.addEventListener('change', updateAssignment); });
    updateAssignment();
  }
  window.mdmsSetupMeterAssignment = setupMeterAssignment;
  document.querySelectorAll('[data-meter-form]').forEach(setupMeterAssignment);
  document.querySelector(".input-validation-error:not(:disabled)")?.focus();
  var sidebarButton = document.querySelector(".app-header [data-sidebar-toggle]");
  try {
    document.body.classList.toggle("sidebar-collapsed", localStorage.getItem("mdms.sidebarCollapsed") === "true");
  } catch (e) { }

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
      if (small) {
        if (sidebarButton) sidebarButton.setAttribute("aria-expanded", String(document.body.classList.contains("sidebar-open")));
      } else {
        try { localStorage.setItem("mdms.sidebarCollapsed", String(document.body.classList.contains("sidebar-collapsed"))); } catch (e) { }
      }
    });
  });

  // Close open dropdowns (bell, profile menu) on an outside click or Escape.
  function closeMenus(except) {
    document.querySelectorAll("details.native-menu[open]").forEach(function (d) { if (d !== except) d.removeAttribute("open"); });
  }
  document.addEventListener("click", function (e) {
    var inside = e.target.closest ? e.target.closest("details") : null;
    closeMenus(inside);
  });
  document.addEventListener("keydown", function (e) {
    if (e.key !== "Escape") return;
    var rowMenu = document.activeElement?.closest(".table-wrap details.native-menu[open]");
    rowMenu?.querySelector("summary")?.focus();
    closeMenus(null);
  });

  // Position row menus against the viewport so the table's scroll region cannot clip them.
  document.querySelectorAll(".table-wrap details.native-menu").forEach(function (details) {
    details.addEventListener("toggle", function () {
      if (!details.open) return;
      var trigger = details.querySelector("summary").getBoundingClientRect();
      var menu = details.querySelector(".menu");
      var gutter = 8;
      var gap = 4;
      var below = window.innerHeight - trigger.bottom - gap - gutter;
      var above = trigger.top - gap - gutter;
      var openAbove = below < menu.scrollHeight + 2 && above > below;
      menu.style.setProperty("--row-menu-height", Math.max(0, openAbove ? above : below) + "px");
      menu.style.setProperty("--row-menu-left", Math.max(gutter, trigger.right - menu.offsetWidth) + "px");
      menu.style.setProperty("--row-menu-top", (openAbove ? trigger.top - gap - menu.offsetHeight : trigger.bottom + gap) + "px");
    });
  });
  function closeRowMenus(event) {
    if (event.target.closest?.(".table-wrap .menu")) return;
    document.querySelectorAll(".table-wrap details.native-menu[open]").forEach(function (details) {
      details.open = false;
    });
  }
  document.addEventListener("scroll", closeRowMenus, true);
  window.addEventListener("resize", closeRowMenus);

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
  document.querySelectorAll('input[type="password"][id]').forEach(function (input) {
    var wrapper = document.createElement("span");
    wrapper.className = "password-control";
    input.before(wrapper);
    wrapper.append(input);
    var toggle = document.createElement("button");
    toggle.type = "button";
    toggle.setAttribute("aria-controls", input.id);
    function update() {
      var visible = input.type === "text";
      toggle.textContent = visible ? "Hide" : "Show";
      toggle.setAttribute("aria-label", (visible ? "Hide " : "Show ") + "password");
    }
    toggle.addEventListener("click", function () {
      input.type = input.type === "password" ? "text" : "password";
      update();
    });
    update();
    wrapper.append(toggle);
  });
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

  var bulk = document.querySelector("[data-status-selection]");
  if (bulk) {
    var boxes = Array.from(document.querySelectorAll('input[form="status-selection"]'));
    var selectPage = document.querySelector("[data-select-page]");
    var bulkButtons = bulk.querySelectorAll("button");
    function updateSelection() {
      var selected = boxes.filter(function (box) { return box.checked; }).length;
      bulkButtons.forEach(function (button) { button.disabled = selected === 0; });
      if (selectPage) {
        selectPage.checked = boxes.length > 0 && selected === boxes.length;
        selectPage.indeterminate = selected > 0 && selected < boxes.length;
        selectPage.disabled = boxes.length === 0;
      }
      bulk.querySelector("[data-selection-hint]").textContent = selected ? selected + " selected" : "";
    }
    boxes.forEach(function (box) { box.addEventListener("change", updateSelection); });
    if (selectPage) selectPage.addEventListener("change", function () {
      boxes.forEach(function (box) { box.checked = selectPage.checked; });
      updateSelection();
    });
    updateSelection();
  }

  // Meter commands: "select all" ticks every meter on the page; Send stays off until one is ticked.
  document.querySelectorAll("[data-pick-form]").forEach(function (form) {
    var boxes = Array.from(form.querySelectorAll('input[name="MeterIds"]'));
    var all = form.querySelector("[data-pick-all]");
    var hint = form.querySelector("[data-pick-hint]");
    var send = form.querySelector('button[type="submit"]');
    var submitting = false;
    function updatePicked() {
      var picked = boxes.filter(function (box) { return box.checked; }).length;
      all.checked = boxes.length > 0 && picked === boxes.length;
      all.indeterminate = picked > 0 && picked < boxes.length;
      hint.textContent = picked ? picked + " selected" : "Select at least one meter.";
      send.disabled = submitting || picked === 0;
    }
    form.addEventListener("submit", function (event) {
      if (submitting) event.preventDefault();
      submitting = true;
    });
    boxes.forEach(function (box) { box.addEventListener("change", updatePicked); });
    all.addEventListener("change", function () {
      boxes.forEach(function (box) { box.checked = all.checked; });
      updatePicked();
    });
    updatePicked();
  });

  // Toasts close by themselves after a few seconds.
  document.querySelectorAll("[data-toast]").forEach(function (toast) {
    var close = function () { toast.remove(); };
    var button = toast.querySelector("[data-toast-close]");
    if (button) button.addEventListener("click", close);
    setTimeout(close, 6000);
  });

  // Enterprise auto-logout: after the set minutes without activity, show Session expired.
  // The server enforces the same limit on every request (ApiSessionRefresher); the ping tells
  // it about activity on a page that sends no requests, e.g. while typing a long form.
  // Tabs share the last activity, so an idle tab does not end the session of one in use.
  var idleMinutes = Number(document.body.dataset.idleMinutes);
  if (idleMinutes > 0) {
    var idleMs = idleMinutes * 60000;
    var activityKey = "mdms.lastActivity";
    var lastHere = Date.now(); // loading a page is activity: the server saw the request
    var lastPing = lastHere;
    var handledAt = 0;
    var storeActivity = function (time) {
      try { localStorage.setItem(activityKey, String(time)); } catch (e) { }
    };
    var lastActivity = function () {
      var stored = 0;
      try { stored = Number(localStorage.getItem(activityKey)) || 0; } catch (e) { }
      return Math.max(lastHere, stored);
    };
    var isIdle = function () { return Date.now() - lastActivity() >= idleMs; };
    var expire = function () {
      location.href = "/session-expired?returnUrl=" + encodeURIComponent(location.pathname + location.search);
    };
    var onActivity = function () {
      var now = Date.now();
      if (now - handledAt < 1000) return; // pointermove fires many times a second
      handledAt = now;
      // Checked first, so the first move after a long sleep cannot keep the session.
      if (isIdle()) { expire(); return; }
      lastHere = now;
      storeActivity(now);
      if (now - lastPing >= 30000) {
        lastPing = now;
        fetch("/session/ping", { cache: "no-store", redirect: "manual", credentials: "same-origin" }).catch(function () { });
      }
    };
    storeActivity(lastHere);
    ["pointerdown", "pointermove", "keydown", "wheel", "touchstart", "scroll"].forEach(function (type) {
      window.addEventListener(type, onActivity, { capture: true, passive: true });
    });
    document.addEventListener("visibilitychange", function () {
      if (document.visibilityState === "visible" && isIdle()) expire();
    });
    setInterval(function () { if (isIdle()) expire(); }, 15000);
  }
})();
