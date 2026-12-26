"use strict";

// The server draws the dashboard. This script does four small things: the period buttons reload the page,
// a day on the chart shows its numbers, a manager's decision is opened and sent, and the small map is drawn.
const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? "";

// Period: 7, 14 or 30 days
document.querySelectorAll("#range button").forEach((button) => {
  button.addEventListener("click", () => { window.location.search = `?days=${button.dataset.range}`; });
});

// The chart's days are one stop for the Tab key; the arrow keys move between them. A click keeps a day open.
const days = [...document.querySelectorAll("#week-days button")];
const pick = (day) => days.forEach((d) => { d.tabIndex = d === day ? 0 : -1; });
days.forEach((day, i) => {
  day.addEventListener("focus", () => pick(day));
  day.addEventListener("click", () => {
    const open = day.getAttribute("aria-pressed") !== "true";
    days.forEach((d) => d.setAttribute("aria-pressed", String(d === day && open)));
  });
  day.addEventListener("keydown", (event) => {
    const to = { ArrowLeft: i - 1, ArrowRight: i + 1, Home: 0, End: days.length - 1 }[event.key];
    if (to === undefined || !days[to]) return;
    event.preventDefault();
    days[to].focus();
  });
});

// Decisions: the manager chooses what happens and tells the supervisor
const escList = document.querySelector("#esc-list");
const escStatus = document.querySelector("#esc-status");
const escCount = document.querySelector("#esc-count");
escList?.addEventListener("click", (event) => {
  const button = event.target.closest("[data-open]");
  if (!button) return;
  const form = document.getElementById(button.getAttribute("aria-controls"));
  form.hidden = !form.hidden;
  button.setAttribute("aria-expanded", String(!form.hidden));
  if (!form.hidden) form.elements.choice.focus();
});
escList?.addEventListener("change", (event) => {
  if (event.target.name !== "choice") return;
  event.target.closest("form").querySelector("[data-due]").hidden = event.target.value !== "extend";
});
escList?.addEventListener("submit", async (event) => {
  const form = event.target.closest("[data-decide]");
  if (!form) return;
  event.preventDefault();
  const item = form.closest("li");
  const send = form.querySelector("[type=submit]");
  const data = new FormData(form);
  const body = new URLSearchParams({ __RequestVerificationToken: token, id: item.dataset.id, choice: data.get("choice"), message: data.get("message") });
  if (data.get("choice") === "extend" && data.get("newDueAt")) body.set("newDueAt", new Date(data.get("newDueAt")).toISOString());
  try {
    const result = await window.RoadNa.sending(fetch("/admin/dashboard/decide", { method: "POST", body, credentials: "same-origin" }).then((r) => r.json()), send);
    if (!result.ok) { escStatus.textContent = result.error || "That did not work."; return; }
    item.remove();
    escCount.textContent = escList.children.length;
    document.querySelector("#esc-empty").hidden = escList.children.length > 0;
    if (!escList.children.length) document.querySelector("#esc-jump")?.remove();
    escStatus.textContent = "Decision sent. The supervisor has been told.";
  } catch {
    escStatus.textContent = "We could not reach the server.";
  }
});

// The small map: what is late, waiting or being fixed. It stands still, so it never catches the page's scrolling; the card is a link
// to the full map. It is made when it comes near the screen, so the streets are not loaded for somebody who never scrolls there.
const mapBox = document.querySelector("#dash-map");
if (mapBox && window.L && window.RoadNaMap) {
  const dots = JSON.parse(document.querySelector("#dash-map-data").textContent);
  const draw = () => {
    const { L, RoadNaMap: M, RoadNaPins: Pins } = window;
    const map = M.create(mapBox, { still: true });
    dots.forEach((r) => L.marker([r.lat, r.lng], {
      icon: L.divIcon({ className: "rn-marker", html: Pins.dotHtml(r), iconSize: [24, 24] }), interactive: false, keyboard: false, zIndexOffset: r.late ? 500 : 0,
    }).addTo(map));
    const fit = () => M.fit(map, dots, 26, 15);
    fit();
    new ResizeObserver(fit).observe(mapBox);
  };
  const near = new IntersectionObserver((entries) => { if (entries.some((e) => e.isIntersecting)) { near.disconnect(); draw(); } }, { rootMargin: "300px" });
  near.observe(mapBox);
}
