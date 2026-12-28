// Shifts (/admin/shifts). The server draws the week; this script shows one day at a time on a phone, sends one choice for a day,
// and draws the plan again after a change. The server checks every rule again, also when two people plan the same day.
(() => {
  "use strict";
  const plan = () => document.getElementById("plan");
  if (!plan()) return;

  // ---------- One day at a time (phones) ----------
  const show = (index) => {
    plan().dataset.shown = index;
    plan().querySelectorAll("[data-show]").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.show === String(index))));
  };

  // ---------- The plan as it is on the server now ----------
  async function redraw() {
    try {
      const response = await fetch(location.href, { credentials: "same-origin", headers: { Accept: "text/html" } });
      const next = new DOMParser().parseFromString(await response.text(), "text/html").getElementById("plan");
      if (!response.ok || !next) throw new Error("not this page");
      const shown = plan().dataset.shown;
      plan().replaceWith(next);
      show(shown);
    } catch { location.reload(); }   // the server decides: sign in again, or an error page
  }

  // ---------- The box of one day ----------
  const box = document.getElementById("shift-box");
  let cell = null, busy = false;
  const cellOf = (crew, day) => plan().querySelector(`[data-crew="${crew}"][data-day="${day}"]`);
  const error = box?.querySelector(".form-error");
  const clear = box?.querySelector("[data-clear]").cloneNode(true);

  function fill() {
    const d = cell.dataset;
    box.querySelector("h2").textContent = d.name;
    box.querySelector("[data-when]").textContent = d.when;
    box.querySelector("[data-changed]").textContent = d.changed || "Not planned yet.";
    box.querySelector("[data-clear]").hidden = !d.kind;
    box.querySelectorAll("[data-kind]").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.kind === d.kind)));
  }

  function open(button) {
    cell = button;
    error.hidden = true;
    // A pressed button keeps its tick for a moment and takes no press meanwhile (ui.js). This box is used for the next day at once: a new button.
    box.querySelector("[data-clear]").replaceWith(clear.cloneNode(true));
    fill();
    box.showModal();
    (box.querySelector("[aria-pressed=true]") ?? box.querySelector("[data-kind]")).focus();
  }

  async function save(kind, name) {
    if (busy) return;
    const d = cell.dataset;
    if (kind === (d.kind || "")) { box.close(); return; }
    busy = true;
    error.hidden = true;
    const result = await RoadNa.post("/admin/shifts/save", { crew: d.crew, day: d.day, kind, seen: d.kind || "" }, { quiet: true });
    if (result.ok || result.stale) { await redraw(); cell = cellOf(d.crew, d.day); }
    busy = false;
    if (result.ok) {
      box.close();
      RoadNa.toast(`${d.name}, ${d.when}: ${name}.`);
      return;
    }
    // Someone else was first: the box stays, with their choice in it, so the second person sees it and decides again.
    if (!cell) { box.close(); RoadNa.toast(result.error); return; }
    if (result.stale) fill();
    error.textContent = result.error || "That did not work. Please try again.";
    error.hidden = false;
  }

  box?.addEventListener("click", (event) => {
    const button = event.target.closest("button");
    if (!button) { if (event.target === box && !busy) box.close(); return; }
    if (button.matches("[data-cancel]")) box.close();
    else if (button.matches("[data-clear]")) save("", "Not planned");
    else if (button.dataset.kind) save(button.dataset.kind, button.querySelector("strong").textContent);
  });
  box?.querySelector("form").addEventListener("submit", (event) => event.preventDefault());
  box?.addEventListener("close", () => cell?.focus());   // the day was drawn again, so the browser cannot find its way back alone

  // The plan is drawn again after a change, so its buttons are found when pressed.
  document.addEventListener("click", async (event) => {
    const button = event.target.closest("#plan button");
    if (!button) return;
    if (button.dataset.show) show(button.dataset.show);
    else if (button.dataset.crew) open(button);
    else if (button.matches("[data-copy]")) {
      const result = await RoadNa.post("/admin/shifts/copy-last-week", { week: plan().dataset.week });
      if (!result.ok && !result.stale) return;
      await redraw();
      if (result.ok) RoadNa.toast(`${result.days === 1 ? "1 day" : `${result.days} days`} copied from the week before.`);
      plan().querySelector("[data-crew]")?.focus({ preventScroll: true });
    }
  });
})();
