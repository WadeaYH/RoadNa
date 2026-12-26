"use strict";

// The Work board. The server draws the five columns; this script draws the small map of a card without a photo when it comes
// into view, and on a narrow page turns the five names into tabs (css/admin/work-board.css decides what is narrow).
const board = document.querySelector("#board");
const tabs = document.querySelector(".wb-tabs");
const buttons = [...tabs.querySelectorAll("button")];
const columns = [...board.querySelectorAll(".wb-col")];

// ----- Where it is, for reports without a photo -----
const seen = new IntersectionObserver((entries) => entries.forEach(({ target, isIntersecting }) => {
  if (!isIntersecting) return;
  seen.unobserve(target);
  const at = [Number(target.dataset.lat), Number(target.dataset.lng)];
  const map = window.RoadNaMap?.create(target, { still: true, zoom: 15, center: at });
  if (!map) return;
  const html = window.RoadNaPins.dotHtml({ status: target.closest(".wb-col").dataset.state, late: Boolean(target.dataset.late) });
  window.L.marker(at, { interactive: false, keyboard: false, icon: window.L.divIcon({ className: "rn-marker", html, iconSize: [24, 24], iconAnchor: [12, 12] }) }).addTo(map);
}), { rootMargin: "200px" });
board.querySelectorAll(".wb-card__map").forEach((el) => seen.observe(el));
// A photo that cannot be loaded makes room for the map.
board.querySelectorAll(".wb-card__pic img").forEach((img) => {
  const lost = () => {
    const place = Object.assign(document.createElement("div"), { className: "wb-card__map rn-map" });
    Object.assign(place.dataset, img.dataset);
    place.setAttribute("aria-hidden", "true");
    img.replaceWith(place);
    seen.observe(place);
  };
  if (img.complete && !img.naturalWidth && img.currentSrc) lost(); else img.addEventListener("error", lost, { once: true });
});

// ----- The tabs -----
function open(key, moved) {
  buttons.forEach((b) => { const on = b.dataset.show === key; b.setAttribute("aria-selected", String(on)); b.tabIndex = on ? 0 : -1; });
  columns.forEach((c) => c.classList.toggle("is-open", c.dataset.state === key));
  if (!moved) return;
  // The address keeps the choice, so Back from a card returns to the same column.
  const url = new URL(location.href);
  url.searchParams.set("show", key);
  history.replaceState(null, "", url);
}
buttons.forEach((b, i) => {
  b.addEventListener("click", () => open(b.dataset.show, true));
  b.addEventListener("keydown", (e) => {
    const to = { ArrowRight: i + 1, ArrowLeft: i - 1, Home: 0, End: buttons.length - 1 }[e.key];
    if (to === undefined) return;
    e.preventDefault();
    const next = buttons[(to + buttons.length) % buttons.length];
    next.focus();
    open(next.dataset.show, true);
  });
});
tabs.hidden = false;
open(board.dataset.open);

// Side by side the columns are plain sections with a heading; one at a time they are the panels of the tabs.
new ResizeObserver(() => {
  const narrow = getComputedStyle(tabs).display !== "none";
  columns.forEach((c) => {
    if (narrow) c.setAttribute("role", "tabpanel"); else c.removeAttribute("role");
    c.setAttribute("aria-labelledby", `${narrow ? "wb-tab" : "wb-title"}-${c.dataset.state}`);
  });
}).observe(board);
