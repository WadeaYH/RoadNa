"use strict";

// The heat map. The server hands this page the last 90 days of reports (as points), the areas and the crews in #heat-data.
// The script puts the points in hexagons on the real map (Leaflet + OpenStreetMap through map.js) for the chosen kind, period
// and district, and counts them by area. Every number is counted here from those points; nothing is guessed or stored.
const M = window.RoadNaMap;
const data = JSON.parse(document.querySelector("#heat-data").textContent);
const Pins = window.RoadNaPins;
const $ = (s) => document.querySelector(s);
const category = $("#category"), district = $("#district"), period = $("#period"), filters = $("#filters");
const ranking = $("#ranking");

const now = new Date(data.now).getTime();
const DAY = 86400000;
const categoryName = new Map(data.categories.map((c) => [c.id, c.name]));
const areaById = new Map(data.areas.map((a) => [a.id, a]));
const points = data.points.map((p) => ({ ...p, at: new Date(p.createdAt).getTime() }));
const plural = (n, word) => `${n} ${word}${n === 1 ? "" : "s"}`;
const make = (tag, className = "", text = "") => Object.assign(document.createElement(tag), { className, textContent: text });
// [["Roads & Potholes", 5], ...], the most common first
const kindsOf = (reports) => [...reports.reduce((m, r) => m.set(r.categoryId, (m.get(r.categoryId) ?? 0) + 1), new Map())]
  .sort((a, b) => b[1] - a[1]).map(([id, n]) => [categoryName.get(id) ?? "Other", n]);
// How busy, from 1 to 4, beside the busiest of all. The same four colours on the map, in the key and in the list.
const levelOf = (n, most) => Math.ceil((4 * n) / Math.max(most, 4));

const map = M?.create($("#heat-map"), { zoom: 13, wheel: true, label: "Map of the city. Hexagons show where reports gather. Use the arrow keys to pan and plus or minus to zoom, or Tab to go to the hexagons." });
const groups = window.L ? { heat: L.layerGroup(), numbers: L.layerGroup(), dots: L.layerGroup(), names: L.layerGroup(), crews: L.layerGroup() } : {};

// ---------- What is shown ----------
const NORMAL = { days: 30, kind: "all", district: "all", heat: true, dots: false, crews: false };
const view = { ...NORMAL };
let activeId = null, spots = [], shown = [];

const inView = (p) => (view.kind === "all" || String(p.categoryId) === view.kind) && (view.district === "all" || String(p.areaId) === view.district);
const between = (from, to) => points.filter((p) => now - p.at > from * DAY && now - p.at <= to * DAY && inView(p));

const countAreas = () => {
  const byArea = new Map();
  shown.forEach((p) => { if (areaById.has(p.areaId)) byArea.set(p.areaId, [...(byArea.get(p.areaId) ?? []), p]); });
  const list = [...byArea].map(([id, reports]) => ({ ...areaById.get(id), count: reports.length, top: kindsOf(reports)[0][0] })).sort((a, b) => b.count - a.count);
  list.forEach((s) => { s.level = levelOf(s.count, list[0].count); });
  return list;
};

// ---------- The hexagons ----------
// The grid lies still on the ground while the map moves. Each zoom step has its own grid, so a hexagon stays about 45 px wide:
// large enough for its number and for a finger. From the 15th step on it is one block of streets and only grows on the screen.
const SIDE_PX = 26, FINEST = 15;
const sideNow = () => (SIDE_PX * 156543.034) / 2 ** Math.min(FINEST, Math.round(map.getZoom()));
const BESIDE = [[1, 0], [0, 1], [-1, 1], [-1, 0], [0, -1], [1, -1]];
const cellOf = (p, r) => {
  const { x, y } = L.CRS.EPSG3857.project(L.latLng(p.lat, p.lng));
  const q = (Math.sqrt(3) / 3 * x - y / 3) / r, s = (2 / 3 * y) / r, t = -q - s;
  let [rq, rs, rt] = [q, s, t].map(Math.round);
  const [dq, ds, dt] = [Math.abs(rq - q), Math.abs(rs - s), Math.abs(rt - t)];
  if (dq > ds && dq > dt) rq = -rs - rt; else if (ds > dt) rs = -rq - rt;
  return [rq, rs];
};
const placeOf = (q, s, r) => { const at = L.point(r * Math.sqrt(3) * (q + s / 2), r * 1.5 * s); return { at, center: L.CRS.EPSG3857.unproject(at) }; };
const cornersOf = (at, r) => Array.from({ length: 6 }, (_, i) => {
  const a = Math.PI / 180 * (60 * i + 30);
  return L.CRS.EPSG3857.unproject(L.point(at.x + r * 0.96 * Math.cos(a), at.y + r * 0.96 * Math.sin(a)));
});

let hexes = new Map(), side = 0, picked = null;
const note = window.L ? L.popup({ closeButton: false, className: "hex-note", autoPanPadding: [16, 16], minWidth: 150, maxWidth: 250, offset: [0, 2] }) : null;

function buildHexes() {
  side = sideNow();
  hexes = new Map();
  const cell = (q, s) => { const key = `${q},${s}`; return hexes.get(key) ?? hexes.set(key, { key, q, s, reports: [], beside: 0, ...placeOf(q, s, side) }).get(key); };
  shown.forEach((p) => cell(...cellOf(p, side)).reports.push(p));
  for (const hex of [...hexes.values()]) for (const [q, s] of BESIDE) cell(hex.q + q, hex.s + s).beside += hex.reports.length;
}
const wordsOf = (hex) => {
  const n = hex.reports.length, area = areaById.get(hex.reports[0]?.areaId)?.name;
  return n ? [`${plural(n, "report")} here`, [area, ...kindsOf(hex.reports).slice(0, 3).map(([name, k]) => `${name} ${k}`)].filter(Boolean)]
    : ["0 reports here", [`It is beside ${plural(hex.beside, "report")}`]];
};
let tabHex = null;
function drawHexes() {
  const hadFocus = Boolean(document.activeElement?.dataset?.hex);
  buildHexes();
  groups.heat.clearLayers();
  groups.numbers.clearLayers();
  const most = Math.max(0, ...[...hexes.values()].map((h) => h.reports.length));
  // The pale ones first, so the edge of a hexagon with reports is always whole
  for (const hex of [...hexes.values()].sort((a, b) => a.reports.length - b.reports.length)) {
    const n = hex.reports.length;
    hex.shape = L.polygon(cornersOf(hex.at, side), { className: `hex hex--${n ? levelOf(n, most) : 0}`, weight: 1, bubblingMouseEvents: false });
    hex.shape.on("click", () => pick(hex.key));
    hex.shape.on("add", () => {
      const el = hex.shape.getElement();
      el.setAttribute("role", "button");
      el.setAttribute("aria-label", wordsOf(hex).flat().join(", "));
      el.setAttribute("tabindex", hex === tabHex ? "0" : "-1");
      el.dataset.hex = hex.key;
    });
    groups.heat.addLayer(hex.shape);
    if (n) groups.numbers.addLayer(L.marker(hex.center, { icon: L.divIcon({ className: "rn-marker hex-number", html: `<span aria-hidden="true">${n}</span>`, iconSize: [0, 0] }), interactive: false, keyboard: false }));
  }
  const first = [...hexes.values()].sort((a, b) => b.reports.length - a.reports.length)[0];
  if (first) tabTo(first, hadFocus);
}
// One stop with Tab, on the busiest hexagon; the arrow keys go to the next one and Enter shows its number
function tabTo(hex, focus = false) {
  tabHex?.shape.getElement()?.setAttribute("tabindex", "-1");
  tabHex = hex;
  hex.shape.getElement()?.setAttribute("tabindex", "0");
  if (focus) hex.shape.getElement()?.focus();
}
const ARROWS = { ArrowRight: [1, 0], ArrowLeft: [-1, 0], ArrowUp: [0, 1], ArrowDown: [0, -1] };
map?.getContainer().addEventListener("keydown", (e) => {
  const from = hexes.get(e.target.dataset?.hex);
  if (!from) return;
  if (e.key === "Enter" || e.key === " ") pick(from.key);
  else if (ARROWS[e.key]) {
    const [dx, dy] = ARROWS[e.key];
    const next = [...hexes.values()].map((h) => ({ h, x: h.at.x - from.at.x, y: h.at.y - from.at.y }))
      .filter(({ x, y }) => x * dx + y * dy > side / 2 && Math.abs(x * dy) + Math.abs(y * dx) <= x * dx + y * dy + 1)
      .sort((a, b) => Math.hypot(a.x, a.y) - Math.hypot(b.x, b.y))[0]?.h;
    if (next) { tabTo(next, true); map.panInside(next.center, sidePad() ?? { padding: [40, 40] }); }
  } else return;
  e.preventDefault();
  e.stopPropagation();   // the map itself would pan or zoom
}, true);

function pick(key) {
  drop();
  const hex = hexes.get(key), [title, lines] = wordsOf(hex), box = make("div");
  picked = hex;
  tabTo(hex);
  hex.shape.getElement()?.classList.add("is-picked");
  hex.shape.bringToFront();
  box.append(make("strong", "", title), ...lines.map((line) => make("span", "", line)));
  const pad = sidePad();
  note.options.autoPanPaddingTopLeft = pad ? L.point(24, pad.paddingTopLeft[1]) : null;
  note.options.autoPanPaddingBottomRight = pad ? L.point(pad.paddingBottomRight[0] - 40, 24) : null;
  note.setLatLng(hex.center).setContent(box).openOn(map);
  $("#hex-said").textContent = [title, ...lines].join(". ");
}
function drop() {
  picked?.shape.getElement()?.classList.remove("is-picked");
  picked = null;
  if (note?.isOpen()) map.closePopup(note);
}
map?.on("popupclose", () => { picked?.shape.getElement()?.classList.remove("is-picked"); picked = null; });
// Esc closes the number first, and only then what staff-menu.js closes with it
document.addEventListener("keydown", (e) => { if (e.key === "Escape" && picked && !filters.matches(":popover-open")) { drop(); e.preventDefault(); } }, true);

// ---------- Dots, crews and the names of the areas ----------
// A report this browser has not shown yet lands once
const fresh = !map || window.matchMedia("(prefers-reduced-motion: reduce)").matches ? new Set() : Pins.fresh(`heat-${M.CITY}`, points.map((p) => p.id));
const esc = (text) => Object.assign(document.createElement("i"), { textContent: text }).innerHTML;
function drawMarks() {
  groups.dots.clearLayers();
  groups.names.clearLayers();
  if (view.dots) shown.forEach((r) => {
    const isNew = fresh.delete(r.id);
    groups.dots.addLayer(L.marker([r.lat, r.lng], { icon: L.divIcon({ className: "rn-marker", html: `<span class="heat-dot${isNew ? " is-landing" : ""}"></span>`, iconSize: [11, 11], iconAnchor: [5.5, 5.5] }), title: `${r.reference}: ${r.title}`, keyboard: false })
      .on("click", () => { if (view.heat) pick(cellOf(r, side).join(",")); }));
  });
  spots.forEach((spot) => {
    const label = L.marker([spot.lat, spot.lng], {
      icon: L.divIcon({ className: "rn-marker area-marker", html: `<span class="area-label">${esc(spot.name)} <strong>${spot.count}</strong></span>`, iconSize: [0, 0], iconAnchor: [0, 0] }),
      zIndexOffset: 1000, riseOnHover: true,
    });
    label.on("click", () => highlight(spot.id));
    label.on("add", () => { const node = label.getElement(); node.setAttribute("role", "button"); node.setAttribute("aria-label", `${spot.name}, ${plural(spot.count, "report")}, mostly ${spot.top}`); });
    spot.label = label;
    groups.names.addLayer(label);
  });
}
if (map) data.crews.forEach((c) => groups.crews.addLayer(L.marker([c.lat, c.lng], {
  icon: L.divIcon({ className: "rn-marker rn-marker--crew", html: Pins.crewHtml(c.name), iconSize: [44, 44], iconAnchor: [22, 22] }), title: c.name, zIndexOffset: 500,
})));

// Two names never cover each other, and a name leaves the numbers of the hexagons free when there is room beside them: the picked
// area chooses first, then the busiest ones. Each takes the place nearest to its own that covers the least.
const MOVES = [0, -30, 30, -60, 60, -90, 90, -120, 120].flatMap((y) => [0, -45, 45, -90, 90, -135, 135].map((x) => ({ x, y })))
  .sort((a, b) => Math.hypot(a.x, a.y) - Math.hypot(b.x, b.y));
function placeNames() {
  if (!map) return;
  const box = map.getContainer().getBoundingClientRect();
  // The title, the buttons, the key and the zoom buttons count as taken, so no name moves behind them.
  const placed = [...covers("top"), ...covers("foot")].map((r) => ({ x: r.left - box.left + r.width / 2, y: r.top - box.top + r.height / 2, w: r.width / 2, h: r.height / 2 }));
  const numbers = view.heat && !view.dots ? [...hexes.values()].filter((h) => h.reports.length).map((h) => ({ ...map.latLngToContainerPoint(h.center), w: 10, h: 10 })) : [];
  [...spots].sort((a, b) => (b.id === activeId) - (a.id === activeId) || b.count - a.count).forEach((spot) => {
    const label = spot.label?.getElement()?.firstElementChild;
    if (!label) return;
    const at = map.latLngToContainerPoint([spot.lat, spot.lng]), w = label.offsetWidth / 2 + 4, h = label.offsetHeight / 2 + 3;
    const hits = (list, d) => list.filter((p) => Math.abs(p.x - at.x - d.x) < p.w + w && Math.abs(p.y - at.y - d.y) < p.h + h).length;
    let best = MOVES[0], least = Infinity;
    for (const d of MOVES) {
      const cost = hits(placed, d) * 1000 + hits(numbers, d) * 60 + Math.hypot(d.x, d.y);
      if (cost < least) [best, least] = [d, cost];
    }
    label.style.setProperty("--dx", `${best.x}px`);
    label.style.setProperty("--dy", `${best.y}px`);
    placed.push({ x: at.x + best.x, y: at.y + best.y, w, h });
  });
}

function highlight(id, pan = false) {
  activeId = id;
  const spot = spots.find((s) => s.id === id);
  ranking.querySelectorAll(".rank").forEach((rank) => {
    const active = Boolean(spot) && Number(rank.dataset.id) === id;
    rank.classList.toggle("is-active", active);
    rank.setAttribute("aria-pressed", String(active));
  });
  spots.forEach((s) => s.label?.getElement()?.classList.toggle("is-active", s === spot));
  placeNames();
  if (pan && spot) M.lookAt(map, spot, Math.max(map.getZoom(), 13), sidePad());
}

// ---------- The side: how many, and the busiest areas (text only, no markup from data) ----------
function drawSide() {
  const top = spots[0]?.count || 1, total = shown.length;
  // The period before can only be compared while it lies inside the 90 days this page has
  const before = 2 * view.days <= 90 ? between(view.days, 2 * view.days).length : 0;
  const change = before ? Math.round(((total - before) / before) * 100) : null;
  const outside = total - spots.reduce((n, s) => n + s.count, 0);
  $("#trend").textContent = `${plural(total, "report")} in ${view.days} days`
    + (change === null ? "" : change === 0 ? `, the same as the ${view.days} days before` : `, ${Math.abs(change)}% ${change > 0 ? "more" : "fewer"} than the ${view.days} days before`)
    + (outside ? `. ${outside} outside these areas.` : ".");
  $("#trend").hidden = $("#rank-empty").hidden = false;
  if (total) $("#rank-empty").hidden = true; else $("#trend").hidden = true;
  ranking.replaceChildren(...spots.map((spot) => {
    const li = make("li"), button = make("button", "rank"), bar = make("span", "rank__bar"), fill = make("i");
    button.type = "button";
    button.dataset.id = String(spot.id);
    button.dataset.level = spot.level;
    fill.style.transform = `scaleX(${spot.count / top})`;
    bar.setAttribute("aria-hidden", "true");
    bar.append(fill);
    button.append(make("strong", "", spot.name), make("span", "rank__count", String(spot.count)), bar, make("small", "", `Mostly ${spot.top}`));
    button.addEventListener("click", () => highlight(spot.id, true));
    li.append(button);
    return li;
  }));
  // Reports that are still open but older than the chosen days are not on this map.
  const open = data.openOlder.filter((r) => now - new Date(r.createdAt).getTime() > view.days * DAY && inView(r)).length, older = $("#map-older");
  older.hidden = !open;
  older.firstElementChild.textContent = `${open} older ${open === 1 ? "report is" : "reports are"} still open.`;
}

// The line under the title says what is shown, and the Filters button how many of its choices are changed
function drawWords() {
  const extra = [view.dots && "dots", view.crews && "crews"].filter(Boolean).join(" and ");
  $("#map-sub").textContent = [`Last ${view.days} days`, areaById.get(Number(view.district))?.name, categoryName.get(Number(view.kind)), extra && `with ${extra}`, !view.heat && "no heat"].filter(Boolean).join(", ");
  const changed = ["days", "district", "heat", "dots", "crews"].filter((k) => view[k] !== NORMAL[k]).length;
  $("#filters-count").textContent = changed;
  $("#filters-count").hidden = !changed;
  $("#filters-open").setAttribute("aria-label", changed ? `Filters, ${changed} changed` : "Filters");
  $("#filters-reset").setAttribute("aria-disabled", String(!changed && view.kind === NORMAL.kind));
  category.querySelectorAll("button").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.category === view.kind)));
  period.querySelectorAll("button").forEach((b) => b.setAttribute("aria-pressed", String(Number(b.dataset.days) === view.days)));
  filters.querySelectorAll("[data-layer]").forEach((b) => b.setAttribute("aria-pressed", String(view[b.dataset.layer])));
  if (district.value !== view.district) district.value = view.district;
  $("#key-dot").hidden = !view.dots;
}
function drawLayers() {
  if (!map) return;
  // The numbers make room for the dots; a press still says them
  const on = { heat: view.heat, numbers: view.heat && !view.dots, dots: view.dots, names: true, crews: view.crews };
  for (const [name, group] of Object.entries(groups)) on[name] ? group.addTo(map) : group.remove();
}
function refresh() {
  drop();
  shown = between(-1, view.days);
  spots = countAreas();
  if (!spots.some((s) => s.id === activeId)) activeId = spots[0]?.id ?? null;
  drawWords();
  if (filters.matches(":popover-open")) placeFilters();
  drawSide();
  if (map) { drawLayers(); drawHexes(); drawMarks(); }
  highlight(activeId);
}
const change = (what) => { Object.assign(view, what); refresh(); };

category.addEventListener("click", (e) => { const b = e.target.closest("button"); if (b) change({ kind: b.dataset.category }); });
period.addEventListener("click", (e) => { const b = e.target.closest("button"); if (b) change({ days: Number(b.dataset.days) }); });
district.addEventListener("change", () => change({ district: district.value }));
filters.addEventListener("click", (e) => { const layer = e.target.closest("[data-layer]")?.dataset.layer; if (layer) change({ [layer]: !view[layer] }); });
$("#filters-reset").addEventListener("click", () => change(NORMAL));

// The box opens under its button; on a phone it comes from the bottom (css/admin/heatmap.css)
function placeFilters() {
  const at = $("#filters-open").getBoundingClientRect();
  filters.style.setProperty("--from-top", `${Math.round(at.bottom + 8)}px`);
  filters.style.setProperty("--from-right", `${Math.round(Math.max(12, document.documentElement.clientWidth - at.right - 60))}px`);
}
filters.addEventListener("beforetoggle", (e) => { if (e.newState === "open") { placeFilters(); drop(); } });
// On a phone the map goes to the top, so what a choice changes is seen above the box
filters.addEventListener("toggle", (e) => { if (e.newState === "open" && window.matchMedia("(max-width: 720px)").matches) $("#heat-map").scrollIntoView({ block: "start" }); });
window.addEventListener("resize", () => { if (filters.matches(":popover-open")) placeFilters(); });

// ---------- The room the panels take on a wide screen: no area is hidden behind them ----------
// What lies over the top and the bottom wraps to more rows on a narrower window, so its height is measured.
function covers(part) {
  return [...document.querySelectorAll(`.mapwin__${part} > *, .mapwin__${part} > .heat-tools > *`)].map((el) => el.getBoundingClientRect()).filter((r) => r.width);
}
function sidePad() {
  if (!map || window.matchMedia("(max-width: 980px)").matches) return null;
  const box = map.getContainer().getBoundingClientRect();
  const top = Math.max(0, ...covers("top").map((r) => r.bottom - box.top));
  const foot = Math.max(0, ...covers("foot").map((r) => box.bottom - r.top));
  return { paddingTopLeft: [90, top + 32], paddingBottomRight: [460, foot + 32] };
}
const fitAll = () => {
  M?.fit(map, data.areas.filter((a) => points.some((p) => p.areaId === a.id)).map((a) => [a.lat, a.lng]), sidePad() ?? 46, 14);
  placeNames();
};
M?.zoom(map, $("#map-zoom"), fitAll);
map?.on("zoomend", () => { if (sideNow() !== side) { drop(); drawHexes(); } drawLayers(); placeNames(); });

// ---------- The AI card: one sentence until asked for the rest. When it names an area, that area is one press away ----------
const said = $(".ai-wrap .brief__headline")?.textContent.toLowerCase() ?? "";
const named = data.areas.filter((a) => said.includes(a.name.toLowerCase()) && points.some((p) => p.areaId === a.id && now - p.at <= NORMAL.days * DAY)).sort((a, b) => b.name.length - a.name.length)[0];
if (named) {
  $("#brief-show").hidden = false;
  $("#brief-show").addEventListener("click", () => {
    change(NORMAL);
    highlight(named.id, true);
    $("#heat-map").scrollIntoView({ block: "nearest" });
  });
}
$("[data-brief-toggle]")?.addEventListener("click", (e) => {
  const open = e.currentTarget.parentElement.classList.toggle("is-open");
  e.currentTarget.setAttribute("aria-expanded", String(open));
  e.currentTarget.textContent = open ? "Show less" : "Read the whole analysis";
});

fitAll();
map?.invalidateSize({ animate: false });
refresh();
