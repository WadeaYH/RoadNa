"use strict";

// Presentation only. The municipalities on the platform come from shared/tenants.js (sample registry).
// "Act as" makes the super admin work inside that municipality's console; ASP.NET will scope every
// query to it on the server. Nothing is stored or sent.
const T = window.RoadNaTenants;
const M = window.RoadNaMap;
const A = window.RoadNaAccess;
const $ = (id) => document.getElementById(id);
const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
const fmt = (n) => Number(n).toLocaleString("en");

const here = T.current().id;
const live = T.LIST.filter((m) => m.status === "live");

$("t-live").textContent = live.length;
$("t-setup").textContent = T.LIST.length - live.length;
$("t-reports").textContent = fmt(T.LIST.reduce((n, m) => n + m.reports, 0));
$("t-staff").textContent = fmt(T.LIST.reduce((n, m) => n + m.staff, 0));

const fact = (term, value) => `<div><dt>${esc(term)}</dt><dd>${value}</dd></div>`;
$("mcards").innerHTML = T.LIST.map((m, i) => {
  const isHere = m.id === here;
  const status = m.status === "live" ? '<span class="chip chip--resolved">Live</span>' : '<span class="chip chip--progress">Setting up</span>';
  const facts = m.status === "live"
    ? fact("Manager", esc(T.managerOf(m))) + fact("Joined", esc(m.joined)) + fact("Staff accounts", fmt(m.staff)) + fact("Crews", fmt(m.crews)) + fact("Reports this month", fmt(m.reports)) + fact("On time (SLA)", `${m.sla}%`)
    : fact("Joined", esc(m.joined)) + fact("Staff accounts", fmt(m.staff));
  const actions = m.status !== "live"
    ? `<p class="mcard__note">${esc(m.setupNote)}</p><button class="btn btn--outline" type="button" data-preview-action="Finishing the setup will be available when the service is connected. This is a frontend preview.">Continue setup</button>`
    : isHere
      ? '<span class="mcard__here">You are acting as this municipality</span><a class="btn btn--outline" href="../../admin/dashboard/dashboard.html">Open its dashboard</a>'
      : `<button class="btn btn--primary" type="button" data-act="${m.id}">Act as ${esc(m.short)}</button>`;
  return `<li class="mcard${isHere ? " is-here" : ""}${m.status !== "live" ? " is-setup" : ""}" id="m-${m.id}">`
    + `<div class="mcard__top"><span class="muni__code">${esc(m.code)}</span><div class="mcard__name"><h3>${esc(m.name)}</h3><p lang="ar" dir="rtl">${esc(m.ar)}</p></div>${status}</div>`
    + `<dl class="mcard__facts">${facts}</dl><div class="mcard__actions">${actions}</div></li>`;
}).join("");
$("mcards").querySelectorAll(".mcard").forEach((card, i) => card.style.setProperty("--i", i));

// Acting as a municipality opens its dashboard. A visitor without a preview role becomes the super admin first.
$("mcards").addEventListener("click", (e) => {
  const btn = e.target.closest("[data-act]");
  if (!btn) return;
  if (A && A.role !== "admin") A.set("admin");
  T.go(btn.dataset.act, "../../admin/dashboard/dashboard.html");
});

// Pins across Jordan; picking one brings its card into view
const map = M?.create($("plat-map"), { zoom: 7, minZoom: 6, center: [31.3, 36.0], wheel: true, label: "Map of the municipalities on RoadNa" });
if (map) {
  T.LIST.forEach((m) => {
    const marker = M.pin(map, { lat: m.center[0], lng: m.center[1], tone: m.status === "live" ? (m.id === here ? "amber" : "teal") : "slate", label: `${m.name}${m.status === "live" ? "" : ", setting up"}` });
    marker?.on("click", () => {
      const card = $(`m-${m.id}`);
      card.scrollIntoView({ behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "center" });
      card.classList.remove("is-flash");
      void card.offsetWidth;
      card.classList.add("is-flash");
      card.querySelector("button, a")?.focus({ preventScroll: true });
    });
  });
  const all = T.LIST.map((m) => m.center);
  M.fit(map, all, 30, 9);
  window.setTimeout(() => { map.invalidateSize({ animate: false }); M.fit(map, all, 30, 9); }, 300);
}
