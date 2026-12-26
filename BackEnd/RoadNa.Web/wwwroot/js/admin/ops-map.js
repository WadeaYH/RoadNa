"use strict";

// Operations map. Reports and the newest position of each crew's van come from the server (#ops-data) and are drawn on the real
// map (js/map.js) with the shared pins (js/map-pins.js). A chip shows or hides one kind; a pin or a list row opens its details.
const M = window.RoadNaMap;
const Pins = window.RoadNaPins;
const L = window.L;
const data = JSON.parse(document.querySelector("#ops-data").textContent);
const card = document.querySelector("#ops-card");
const attention = document.querySelector("#attention");
const calm = window.matchMedia("(prefers-reduced-motion: reduce)");
const stacked = window.matchMedia("(max-width: 980px)");
const LAYERS = { ...Pins.STATES, crews: "Crews" };
// How far back the fixed layer reaches, when it is on.
let days = Pins.FIXED_FIRST;
const onMap = (r) => r.status !== "fixed" || Pins.fixedWithin(r.closedAt, data.now, days);
// Late work lies on top, what is fixed lies under everything.
const height = (r) => (r.status === "fixed" ? -500 : r.late ? 500 : r.status === "waiting" ? 200 : 0);

const map = M.create(document.querySelector("#ops-map"), { zoom: 14, wheel: true, center: M.CITY, label: "Operations map. Pins are reports, square labels are crews." });
const groups = Object.fromEntries(Object.keys(LAYERS).map((key) => [key, L.layerGroup()]));
// ?show=progress (the Work board): only this kind, and the list beside the map holds all of it.
const only = ["review", "waiting", "progress", "check"].find((key) => key === new URLSearchParams(location.search).get("show"));
const visible = new Set(only ? [only] : [...data.startStatuses, ...(data.startWithTeams ? ["crews"] : [])]);
const markers = new Map();
const fresh = Pins.fresh(data.cityId, data.reports.filter((r) => r.status !== "fixed").map((r) => r.id));

function addMarker(key, group, at, html, className, label, z, onPick) {
  const marker = L.marker([at.lat, at.lng], {
    icon: L.divIcon({ className: `rn-marker ${className}`, html, iconSize: [44, 44], iconAnchor: [22, 22] }), riseOnHover: true, zIndexOffset: z,
  });
  // Leaflet makes the element again each time its layer is switched on.
  marker.on("add", () => {
    const node = marker.getElement();
    node.setAttribute("role", "button");
    node.setAttribute("aria-label", label);
    node.title = label;
    node.classList.toggle("is-active", key === picked);
  });
  marker.on("click", onPick);
  marker.on("keypress", (e) => { if (e.originalEvent.key === " ") { e.originalEvent.preventDefault(); onPick(); } });
  groups[group].addLayer(marker);
  markers.set(key, marker);
}
let picked = null;
data.reports.forEach((r) => addMarker(`r${r.id}`, r.status, r, Pins.html(r), "rn-marker--pin", `${r.title}, ${r.reference}. ${Pins.stateText(r)}`, height(r), () => showReport(r)));
data.teams.forEach((t) => addMarker(`t${t.id}`, "crews", t, Pins.crewHtml(t.name), "rn-marker--crew", t.name, 800, () => showCrew(t)));

// ----- The card -----
const text = (tag, value, className) => Object.assign(document.createElement(tag), { textContent: value, className: className ?? "" });
function show(key, nodes) {
  picked = key;
  card.replaceChildren(...nodes);
  markers.forEach((marker, k) => marker.getElement()?.classList.toggle("is-active", k === key));
  attention.querySelectorAll("button").forEach((b) => (b.dataset.key === key ? b.setAttribute("aria-current", "true") : b.removeAttribute("aria-current")));
}
function showReport(r) {
  const tag = text("span", Pins.stateText(r), "ops-card__tag");
  tag.dataset.state = r.status;
  const where = text("p", `${r.place || "Place not named"}, `);
  where.append(text("bdi", r.reference));
  const nodes = [tag, text("h2", r.title), where, text("p", `${r.priority[0].toUpperCase()}${r.priority.slice(1)} priority, reported ${r.reported}`)];
  if (r.href) nodes.push(Object.assign(text("a", r.open, "btn btn--primary"), { href: r.href }));
  show(`r${r.id}`, nodes);
}
const showCrew = (t) => show(`t${t.id}`, [text("h2", t.name), text("p", `${t.kind}, ${t.plate}`), text("p", `Last position ${t.seen}`)]);

// ----- The chips -----
const chips = new Map(Object.entries(LAYERS).map(([key, label]) => {
  const chip = text("button", "", "map-chip"), li = document.createElement("li");
  const count = key === "crews" ? data.teams.length : data.reports.filter((r) => r.status === key && onMap(r)).length;
  chip.type = "button";
  if (key === "crews") chip.insertAdjacentHTML("beforeend", '<svg class="icon" width="18" height="18" aria-hidden="true" focusable="false"><use href="#i-pin-truck"/></svg>');
  else { const dot = text("i", "", "pin-dot"); dot.dataset.state = key; chip.append(dot); }
  chip.append(text("span", label), text("strong", String(count)));
  chip.addEventListener("click", () => { if (!visible.delete(key)) visible.add(key); applyLayers(); });
  li.append(chip);
  document.querySelector("#ops-layers").append(li);
  return [key, chip];
}));

// ----- Fixed: off when the page opens; on, it shows the last 7 days, or 30 -----
const range = document.createElement("li");
const daysSwitch = Pins.fixedDays((picked) => { days = picked; fillFixed(); }, "mapwin__group");
range.append(daysSwitch.box);
chips.get("fixed").parentElement.after(range);
function fillFixed() {
  groups.fixed.clearLayers();
  data.reports.filter((r) => r.status === "fixed" && onMap(r)).forEach((r) => groups.fixed.addLayer(markers.get(`r${r.id}`)));
  chips.get("fixed").querySelector("strong").textContent = String(groups.fixed.getLayers().length);
}

// ----- Needs attention: late first, then the ones no crew has -----
const ORDER = ["waiting", "check", "review"];
const attentionTitle = document.querySelector("#attn-title"), usualTitle = attentionTitle.textContent;
function renderAttention() {
  const one = only && visible.has(only) && data.startStatuses.every((key) => key === only || !visible.has(key));
  attentionTitle.textContent = one ? Pins.STATES[only] : usualTitle;
  const items = data.reports.filter((r) => (one ? r.status === only : ORDER.includes(r.status) && visible.has(r.status)))
    .sort((a, b) => b.late - a.late || ORDER.indexOf(a.status) - ORDER.indexOf(b.status)).slice(0, one ? undefined : 7);
  attention.replaceChildren(...(items.length ? items.map((r) => {
    const li = document.createElement("li"), row = text("button", "", "attn__item"), words = text("span", "", "attn__words");
    row.type = "button";
    row.dataset.key = `r${r.id}`;
    row.insertAdjacentHTML("beforeend", Pins.html(r));
    words.append(text("strong", r.title), text("span", Pins.stateText(r)), text("span", `${r.place || "Place not named"}, ${r.reported}`));
    row.append(words);
    row.addEventListener("click", () => { M.lookAt(map, r, 15, sidePad()); showReport(r); });
    li.append(row);
    return li;
  }) : [text("li", "Nothing needs attention in the layers you are showing.", "attn__empty")]));
}

function applyLayers() {
  Object.entries(groups).forEach(([key, group]) => {
    visible.has(key) ? group.addTo(map) : group.remove();
    chips.get(key).setAttribute("aria-pressed", String(visible.has(key)));
  });
  range.hidden = !visible.has("fixed");
  renderAttention();
}

// The room the panels take on a wide screen: what you look for is never behind them.
const sidePad = () => (stacked.matches ? null : { paddingTopLeft: [40, 100], paddingBottomRight: [400, 110] });
const fit = () => {
  const shown = data.reports.filter((r) => visible.has(r.status) && onMap(r)).concat(visible.has("crews") ? data.teams : []);
  M.fit(map, (shown.length ? shown : data.reports).map((p) => [p.lat, p.lng]), sidePad() ?? 36, 15);
};
M.zoom(map, document.querySelector("#map-zoom"), fit);
map.invalidateSize({ animate: false });
fillFixed();
fit();
applyLayers();
if (!calm.matches) fresh.forEach((id) => { const node = markers.get(`r${id}`)?.getElement(); if (node) Pins.land(node, 0.3); });

// A report found by the top-bar search arrives as ?q=: its layer is shown and its card opened.
const wanted = new URLSearchParams(location.search).get("q")?.toUpperCase();
const found = wanted && data.reports.find((r) => r.reference.toUpperCase() === wanted);
if (found) {
  visible.add(found.status);
  if (!onMap(found)) { days = 30; daysSwitch.show(days); fillFixed(); }
  applyLayers();
  M.lookAt(map, found, 15, sidePad());
  showReport(found);
}
