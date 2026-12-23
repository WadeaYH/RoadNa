"use strict";

// The pin of a report and the label of a crew, drawn the same way on every map (css/map-pins.css).
// The picture is what is broken, the colour is where the job stands, the mark means late. A crew is a square label, not a pin.
// A report this browser has not shown yet lands once; after that its pin rests.
window.RoadNaPins = (() => {
  const STATES = {
    review: "To review",
    waiting: "Waiting for a crew",
    progress: "Being fixed",
    check: "To check",
    fixed: "Fixed",
  };
  const esc = (s) => String(s ?? "").replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const icon = (id, size) => `<svg class="${String(id).startsWith("i-report-") ? "icon ri" : "icon"}" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${esc(id)}"/></svg>`;

  // What a pin says in words: "Waiting for a crew, late".
  const stateText = (r) => `${STATES[r.status] ?? STATES.review}${r.late ? ", late" : ""}`;

  // The pin itself. `stem` stands it on the street of the 3D city.
  const html = (r, { stem = false } = {}) =>
    `<span class="mpin${r.late ? " is-late" : ""}${stem ? " mpin--stem" : ""}" data-state="${esc(r.status)}"><span class="mpin__head${r.status === "fixed" ? " is-fixed" : ""}">${icon(r.icon || "i-report-road", 24)}</span><span class="mpin__late" aria-hidden="true">!</span></span>`;

  // "Roads Crew 4" is "Roads 4" on a map.
  const shortName = (name) => String(name ?? "").replace(/\s*\b(crew|team)\b\s*/i, " ").trim();
  const crewHtml = (name) => `<span class="mcrew">${icon("i-pin-truck", 16)}<span class="mcrew__name">${esc(shortName(name))}</span></span>`;

  // Which reports are new to this browser. The newest number seen is kept for each city; on the very first visit nothing is new.
  function fresh(scope, ids) {
    const key = `roadna-pins-${scope}`, newest = Math.max(0, ...ids);
    let seen = null;
    try { seen = Number(localStorage.getItem(key)) || null; if (newest > (seen ?? 0)) localStorage.setItem(key, String(newest)); } catch { /* private window: no pin lands */ }
    return new Set(seen === null ? [] : ids.filter((id) => id > seen));
  }
  // Lands a pin once. The class goes away at the end, so nothing plays again when a layer is switched off and on.
  function land(el, delay = 0) {
    const pin = el?.querySelector?.(".mpin");
    if (!pin) return;
    pin.style.setProperty("--land-delay", `${delay}s`);
    pin.classList.add("is-landing");
    setTimeout(() => pin.classList.remove("is-landing"), 1200 + delay * 1000);
  }

  return { STATES, stateText, html, crewHtml, shortName, fresh, land };
})();
