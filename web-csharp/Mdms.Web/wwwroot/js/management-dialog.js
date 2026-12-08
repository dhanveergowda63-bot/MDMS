const headers = { "X-MDMS-Dialog": "1" };
const dialog = document.createElement("dialog");
dialog.className = "management-dialog";
dialog.setAttribute("aria-labelledby", "management-dialog-title");
dialog.innerHTML = '<header class="management-dialog__header"><h2 id="management-dialog-title"></h2><button class="icon-btn" type="button" aria-label="Close">×</button></header><p class="field__error" role="status" hidden></p><div class="management-dialog__content"></div>';
const heading = dialog.querySelector("h2");
const close = dialog.querySelector("button");
const feedback = dialog.querySelector("[role=status]");
const content = dialog.querySelector(".management-dialog__content");

let opener;
let destination;
let busy = false;
let disposePicker;
let sequence = 0;

function report(message) {
    feedback.textContent = message;
    feedback.hidden = !message;
}

function setBusy(value) {
    busy = value;
    close.disabled = value;
    content.inert = value;
    dialog.setAttribute("aria-busy", String(value));
}

function closeDialog() {
    if (!busy) dialog.close();
}

dialog.addEventListener("cancel", (event) => {
    if (busy) event.preventDefault();
});
close.addEventListener("click", closeDialog);
dialog.addEventListener("close", () => {
    sequence++;
    disposePicker?.();
    disposePicker = undefined;
    content.replaceChildren();
    const focusTarget = opener?.getClientRects().length ? opener : opener?.closest("details")?.querySelector("summary");
    focusTarget?.focus();
});

async function renderForm(html, revision) {
    if (!dialog.open || revision !== sequence) return true;
    const page = new DOMParser().parseFromString(html, "text/html");
    const form = page.querySelector("[data-management-form]");
    if (!form) return false;
    for (const style of page.querySelectorAll("link[data-map-css]")) {
        const source = new URL(style.getAttribute("href"), location.href).href;
        if (!Array.from(document.querySelectorAll("link[data-map-css]")).some((link) => link.href === source))
            document.head.append(document.importNode(style, true));
    }
    const module = page.querySelector("script[data-map-module]");
    const pickerModule = module ? new URL(module.getAttribute("src"), location.href).href : null;
    form.querySelectorAll("link[data-map-css], script[data-map-module]").forEach((asset) => asset.remove());
    disposePicker?.();
    disposePicker = undefined;
    heading.textContent = page.querySelector("h1")?.textContent || "Manage record";
    form.classList.remove("narrow");
    content.replaceChildren(form);
    form.querySelector("[data-management-footer] a")?.addEventListener("click", (event) => {
        event.preventDefault();
        closeDialog();
    });
    if (form.matches("[data-meter-form]")) window.mdmsSetupMeterAssignment(form);
    form.addEventListener("submit", submit);
    setBusy(false);
    (form.querySelector(".input-validation-error:not(:disabled)") ??
        form.querySelector("[data-alert-note]") ??
        form.querySelector("input:not([type=hidden]):not(:disabled), select:not(:disabled)"))?.focus();

    const picker = form.querySelector("[data-location-picker]");
    if (picker && pickerModule) {
        try {
            const maps = await import(pickerModule);
            if (dialog.open && revision === sequence) disposePicker = maps.enterLocationPicker(picker);
        } catch {
            report("The map picker could not load. You can enter coordinates manually.");
        }
    }
    return true;
}

async function submit(event) {
    event.preventDefault();
    if (busy) return;
    const form = event.currentTarget;
    const body = new URLSearchParams(new FormData(form));
    const button = form.querySelector("button[type=submit]");
    const label = button.textContent;
    button.textContent = button.dataset.busyText || "Saving…";
    report("");
    setBusy(true);
    const revision = ++sequence;
    try {
        const response = await fetch(destination, { method: "POST", body, headers, redirect: "manual" });
        if (response.type === "opaqueredirect") {
            location.assign(destination);
            return;
        }
        if (response.ok && response.headers.get("content-type")?.includes("application/json")) {
            const result = await response.json();
            const target = new URL(result.location, location.origin);
            if (target.origin !== location.origin) throw new Error();
            location.assign(target.href);
            return;
        }
        if (!response.ok || !await renderForm(await response.text(), revision))
            throw new Error();
    } catch {
        button.textContent = label;
        setBusy(false);
        report("The save result could not be confirmed. Check the management list before retrying.");
    }
}

async function openForm(url, trigger) {
    if (dialog.open) return;
    opener = trigger;
    destination = url;
    const revision = ++sequence;
    heading.textContent = trigger.textContent.trim();
    if (!dialog.isConnected) document.body.append(dialog);
    report("Loading form…");
    setBusy(false);
    dialog.showModal();
    try {
        const response = await fetch(destination, { headers, cache: "no-store", redirect: "manual" });
        if (!dialog.open || revision !== sequence) return;
        report("");
        if (!response.ok || !await renderForm(await response.text(), revision))
            location.assign(destination);
    } catch {
        if (dialog.open && revision === sequence) location.assign(destination);
    }
}

document.addEventListener("click", (event) => {
    const link = event.target.closest("a[data-management-dialog]");
    if (!link || event.defaultPrevented || event.button || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    openForm(link.href, link);
});

function validateAlertNote(note) {
    const length = note.value.trim().length;
    note.setCustomValidity(note.required && length === 0 ? "Enter a resolution note." :
        length > 500 ? "Enter a note of at most 500 characters." : "");
}

document.addEventListener("input", (event) => {
    if (event.target.matches("textarea[data-alert-note]")) validateAlertNote(event.target);
});

// Validate before either the modal save handler or the normal form submission runs.
document.addEventListener("submit", (event) => {
    const note = event.target.querySelector("textarea[data-alert-note]");
    if (!note) return;
    validateAlertNote(note);
    if (!note.reportValidity()) {
        event.preventDefault();
        event.stopImmediatePropagation();
    }
}, true);

document.addEventListener("submit", (event) => {
    const form = event.target;
    if (!form.matches("[data-status-selection]") || !event.submitter || event.defaultPrevented) return;
    const url = new URL(form.action);
    url.search = new URLSearchParams(new FormData(form, event.submitter)).toString();
    event.preventDefault();
    openForm(url.href, event.submitter);
});

