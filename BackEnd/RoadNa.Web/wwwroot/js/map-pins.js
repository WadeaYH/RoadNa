"use strict";

// The pin of a report and the label of a crew, drawn the same way on every map (css/map-pins.css).
// The picture is what is broken, the colour is where the job stands, the mark means it needs a hurry. A crew is a square label, not a pin.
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

  // The mark has two reasons, and each has its own words. A job past its deadline is "late", as on the dashboard and Deadlines.
  // A report no crew has yet, after the city's time to respond, waits "too long". The server sends both as `late`.
  const noCrew = (status) => status === "review" || status === "waiting";
  const lateText = (r) => (!r.late ? "" : noCrew(r.status) ? ", too long" : ", late");
  // What a pin says in words: "Being fixed, late" or "Waiting for a crew, too long".
  const stateText = (r) => `${STATES[r.status] ?? STATES.review}${lateText(r)}`;

  // The pin itself. `stem` stands it on the street of the 3D city.
  const html = (r, { stem = false } = {}) =>
    `<span class="mpin${r.late ? " is-late" : ""}${stem ? " mpin--stem" : ""}" data-state="${esc(r.status)}"><span class="mpin__head${r.status === "fixed" ? " is-fixed" : ""}">${icon(r.icon || "i-report-road", 24)}</span><span class="mpin__late" aria-hidden="true">!</span></span>`;

  // The same colour and mark on a small map, without the picture.
  const dotHtml = (r) => `<span class="mpin mpin--dot${r.late ? " is-late" : ""}" data-state="${esc(r.status)}"><span class="mpin__head"></span><span class="mpin__late">!</span></span>`;

  // "Roads Crew 4" is "Roads 4" on a map.
  const shortName = (name) => String(name ?? "").replace(/\s*\b(crew|team)\b\s*/i, " ").trim();
  // A crew without a working vehicle shows people, not a truck.
  const crewHtml = (name, truck = true) => `<span class="mcrew">${icon(truck ? "i-pin-truck" : "i-groups", 16)}<span class="mcrew__name">${esc(shortName(name))}</span></span>`;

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

  // ----- Fixed reports -----
  // The server sends every report fixed in the last 30 days (Infrastructure/MapRules.cs). A staff map opens without them;
  // turned on, it shows the last 7 days, or all 30.
  const FIXED_FIRST = 7, DAY = 86400000;
  const when = (iso) => Date.parse(/Z$|[+-]\d\d:\d\d$/.test(iso) ? iso : `${iso}Z`);
  // One fixed while the page is open has no date yet: it is new, so it shows.
  const fixedWithin = (closedAt, now, days) => !closedAt || when(String(now)) - when(String(closedAt)) <= days * DAY;

  // "23 Dec, 11:09 am" in Jordan's time, as the server writes it on the Operations map
  const DAY_TIME = new Intl.DateTimeFormat("en-GB", { timeZone: "Asia/Amman", day: "numeric", month: "short", hour: "numeric", minute: "2-digit", hour12: true });
  const dayTime = (iso) => DAY_TIME.format(when(String(iso)));

  /** The two buttons "7 days" and "30 days". */
  function fixedDays(onPick, className = "") {
    const box = document.createElement("div");
    box.className = `segmented fixed-days ${className}`.trim();
    box.setAttribute("role", "group");
    box.setAttribute("aria-label", "Fixed in the last");
    // Said aloud by the group's name already, so the word is for the eyes.
    box.append(Object.assign(document.createElement("span"), { className: "fixed-days__label", ariaHidden: "true", textContent: "Fixed" }));
    const show = (days) => box.querySelectorAll("button").forEach((b) => b.setAttribute("aria-pressed", String(Number(b.dataset.days) === days)));
    [FIXED_FIRST, 30].forEach((days) => {
      const button = Object.assign(document.createElement("button"), { type: "button", textContent: `${days} days` });
      button.dataset.days = String(days);
      button.addEventListener("click", () => { show(days); onPick(days); });
      box.append(button);
    });
    show(FIXED_FIRST);
    return { box, show };
  }

  // A map that cannot draw every report says so and offers one kind at a time (Views/Shared/_MapCut.cshtml).
  document.addEventListener("change", (e) => e.target.closest?.("[data-map-cut]")?.requestSubmit());

  return { STATES, noCrew, lateText, stateText, html, dotHtml, crewHtml, shortName, fresh, land, FIXED_FIRST, fixedWithin, fixedDays, dayTime };
})();
