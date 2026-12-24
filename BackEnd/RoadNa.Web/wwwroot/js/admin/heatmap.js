"use strict";

// The heat map. The server hands this page the last 90 days of reports (as points), the areas and the crews
// in #heat-data. The script groups the points by area for the chosen period, category and district, and draws
// them on the real map (Leaflet + OpenStreetMap through map.js). Nothing is stored here.
const M = window.RoadNaMap;
const data = JSON.parse(document.querySelector("#heat-data").textContent);
const Pins = window.RoadNaPins;
const category = document.querySelector("#category");
const district = document.querySelector("#district");
const period = document.querySelector("#period");
const sub = document.querySelector("#map-sub");
const older = document.querySelector("#map-older");
const ranking = document.querySelector("#ranking");
const rankEmpty = document.querySelector("#rank-empty");

const now = new Date(data.now).getTime();
const DAY = 86400000;
const categoryName = new Map(data.categories.map((c) => [c.id, c.name]));
const areaById = new Map(data.areas.map((a) => [a.id, a]));
const points = data.points.map((p) => ({ ...p, at: new Date(p.createdAt).getTime() }));
const plural = (n, word) => `${n} ${word}${n === 1 ? "" : "s"}`;

const map = M?.create(document.querySelector("#heat-map"), { zoom: 13, wheel: true, label: "Map of the city with report density hotspots. Use the arrow keys to pan and plus or minus to zoom." });
const groups = window.L ? { heat: L.layerGroup(), pins: L.layerGroup(), names: L.layerGroup(), crews: L.layerGroup() } : {};
let days = 30;
let kind = "all";
let activeId = null;
let spots = [];

// Reports that pass the category and period filters (the district filter is applied to the spots).
const matching = () => points.filter((p) =>
  now - p.at <= days * DAY && (kind === "all" || String(p.categoryId) === kind));

const buildSpots = () => {
  const byArea = new Map();
  matching().forEach((p) => { if (p.areaId != null) (byArea.get(p.areaId) ?? byArea.set(p.areaId, []).get(p.areaId)).push(p); });
  const list = [...byArea.entries()].map(([id, reports]) => {
    const area = areaById.get(id);
    const top = [...reports.reduce((m, r) => m.set(r.categoryId, (m.get(r.categoryId) ?? 0) + 1), new Map())].sort((a, b) => b[1] - a[1])[0];
    return { id, name: area.name, lat: area.lat, lng: area.lng, reports, count: reports.length, topCategory: categoryName.get(top[0]) ?? "" };
  }).sort((a, b) => b.count - a.count);
  const max = list[0]?.count || 1;
  list.forEach((s, i) => {
    s.radius = 350 + 550 * (s.count / max);
    s.level = i < Math.ceil(list.length / 3) ? "hot" : i < Math.ceil((2 * list.length) / 3) ? "warm" : "mild";
  });
  return list;
};

const visibleSpots = () => spots.filter((s) => district.value === "all" || String(s.id) === district.value);

const clearMap = () => Object.values(groups).forEach((g) => g.clearLayers());

// A report this browser has not shown yet lands once.
const fresh = window.matchMedia("(prefers-reduced-motion: reduce)").matches ? new Set() : Pins.fresh(`heat-${M.CITY}`, points.map((p) => p.id));
const esc = (text) => Object.assign(document.createElement("i"), { textContent: text }).innerHTML;

const draw = () => {
  clearMap();
  if (!map) return;
  visibleSpots().forEach((spot) => {
    const layer = M.heat(map, { lat: spot.lat, lng: spot.lng, radius: spot.radius, level: spot.level, opacity: 0.8 });
    layer.on("click", () => highlight(spot.id));
    groups.heat.addLayer(layer);
    spot.reports.forEach((r) => {
      const isNew = fresh.delete(r.id);
      groups.pins.addLayer(L.marker([r.lat, r.lng], { icon: L.divIcon({ className: "rn-marker", html: `<span class="heat-dot${isNew ? " is-landing" : ""}"></span>`, iconSize: [11, 11], iconAnchor: [5.5, 5.5] }), title: `${r.reference}: ${r.title}`, keyboard: false }));
    });
    const label = L.marker([spot.lat, spot.lng], {
      icon: L.divIcon({ className: "rn-marker area-marker", html: `<span class="area-label">${esc(spot.name)} <strong>${spot.count}</strong><small>mostly ${esc(spot.topCategory)}</small></span>`, iconSize: [0, 0], iconAnchor: [0, 0] }),
      zIndexOffset: 1000, riseOnHover: true,
    });
    label.on("click", () => highlight(spot.id));
    label.on("add", () => { const node = label.getElement(); node.setAttribute("role", "button"); node.setAttribute("aria-label", `${spot.name}, ${plural(spot.count, "report")}, mostly ${spot.topCategory}`); });
    spot.label = label;
    groups.names.addLayer(label);
  });
  data.crews.forEach((c) => groups.crews.addLayer(L.marker([c.lat, c.lng], {
    icon: L.divIcon({ className: "rn-marker rn-marker--crew", html: Pins.crewHtml(c.name), iconSize: [44, 44], iconAnchor: [22, 22] }), title: c.name, zIndexOffset: 500,
  })));
};

// Two names never cover each other: the picked area keeps its place, then the busiest ones; the next one moves up or down.
function placeNames() {
  if (!map) return;
  const box = map.getContainer().getBoundingClientRect();
  // The title, the filters, the key and the zoom buttons count as taken, so no name moves behind them.
  const placed = [...covers("top"), ...covers("foot")].map((r) => ({ x: r.left - box.left + r.width / 2, y: r.top - box.top + r.height / 2, w: r.width / 2, h: r.height / 2 }));
  [...visibleSpots()].sort((a, b) => (b.id === activeId) - (a.id === activeId) || b.count - a.count).forEach((spot) => {
    const label = spot.label?.getElement()?.firstElementChild;
    if (!label) return;
    const at = map.latLngToContainerPoint([spot.lat, spot.lng]), w = label.offsetWidth / 2 + 4, h = label.offsetHeight / 2 + 3;
    const hits = (y) => placed.some((p) => Math.abs(p.x - at.x) < p.w + w && Math.abs(p.y - y) < p.h + h);
    const dy = [0, -34, 34, -58, 58, -84, 84, -112, 112].find((d) => !hits(at.y + d)) ?? 0;
    label.style.setProperty("--dy", `${dy}px`);
    placed.push({ x: at.x, y: at.y + dy, w, h });
  });
}

function highlight(id, pan = false) {
  activeId = id;
  const spot = visibleSpots().find((s) => s.id === id);
  ranking.querySelectorAll(".rank").forEach((rank) => {
    const active = Boolean(spot) && Number(rank.dataset.id) === id;
    rank.classList.toggle("is-active", active);
    rank.setAttribute("aria-pressed", String(active));
  });
  spots.forEach((s) => s.label?.getElement()?.classList.toggle("is-active", s === spot));
  placeNames();
  if (pan && spot) M.lookAt(map, spot, Math.max(map.getZoom(), 13), sidePad());
}

// The busiest areas (text only, no markup from data)
const drawLists = () => {
  const shown = visibleSpots(), top = shown[0]?.count || 1;
  const make = (tag, className, text = "") => Object.assign(document.createElement(tag), { className, textContent: text });
  ranking.replaceChildren(...shown.map((spot) => {
    const li = document.createElement("li"), button = make("button", "rank"), bar = make("span", "rank__bar"), fill = document.createElement("i");
    button.type = "button";
    button.dataset.id = String(spot.id);
    button.dataset.level = spot.level;
    fill.style.transform = `scaleX(${spot.count / top})`;
    bar.setAttribute("aria-hidden", "true");
    bar.append(fill);
    button.append(make("strong", "", spot.name), make("span", "rank__count", String(spot.count)), bar, make("small", "", `Mostly ${spot.topCategory}`));
    button.addEventListener("click", () => highlight(spot.id, true));
    li.append(button);
    return li;
  }));
  rankEmpty.hidden = shown.length > 0;
};

// Trend: reports in this period against the same length of time before it
const drawTrend = () => {
  const inPeriod = points.filter((p) => now - p.at <= days * DAY && (kind === "all" || String(p.categoryId) === kind)).length;
  const before = points.filter((p) => now - p.at > days * DAY && now - p.at <= 2 * days * DAY && (kind === "all" || String(p.categoryId) === kind)).length;
  const change = document.querySelector("#fc-change");
  document.querySelector("#fc-period").textContent = `last ${days} days`;
  const canCompare = 2 * days <= 90 && before > 0;
  change.textContent = canCompare ? `${inPeriod >= before ? "+" : ""}${Math.round(((inPeriod - before) / before) * 100)}%` : String(inPeriod);
  document.querySelector("#fc-text").textContent = canCompare ? "reports compared with the period before" : "reports in this period";
  const lines = [];
  if (spots[0]) lines.push(`${spots[0].name} has the most reports (${spots[0].count}).`);
  const mix = [...matching().reduce((m, r) => m.set(r.categoryId, (m.get(r.categoryId) ?? 0) + 1), new Map())].sort((a, b) => b[1] - a[1])[0];
  if (mix) lines.push(`${categoryName.get(mix[0])} is the most reported kind of problem (${mix[1]}).`);
  document.querySelector("#fc-lines").replaceChildren(...lines.map((text) => Object.assign(document.createElement("li"), { textContent: text })));
};

const refresh = () => {
  spots = buildSpots();
  draw();
  drawLists();
  drawTrend();
  const shown = visibleSpots();
  const total = shown.reduce((n, s) => n + s.count, 0);
  sub.textContent = `Problems reported in the last ${days} days, fixed ones too: ${total} in ${plural(shown.length, "area")}`;
  // Reports that are still open but older than the chosen days are not on this map.
  const open = data.openOlder.filter((r) => now - new Date(r.createdAt).getTime() > days * DAY
    && (kind === "all" || String(r.categoryId) === kind) && (district.value === "all" || String(r.areaId) === district.value)).length;
  older.hidden = !open;
  older.firstElementChild.textContent = `${open} older ${open === 1 ? "report is" : "reports are"} still open.`;
  if (!shown.some((s) => s.id === activeId)) activeId = shown[0]?.id ?? null;
  // The layer buttons decide what is on the map; the names of the areas are always there.
  document.querySelectorAll("[data-layer]").forEach((button) => showLayer(button.dataset.layer, button.getAttribute("aria-pressed") === "true"));
  if (map) groups.names.addTo(map);
  highlight(activeId);
};

const showLayer = (name, on) => { if (map) on ? groups[name].addTo(map) : groups[name].remove(); };
document.querySelectorAll("[data-layer]").forEach((button) => button.addEventListener("click", () => {
  const on = button.getAttribute("aria-pressed") !== "true";
  button.setAttribute("aria-pressed", String(on));
  showLayer(button.dataset.layer, on);
}));

// One choice out of a row of buttons
const choose = (box, pick) => box.addEventListener("click", (e) => {
  const button = e.target.closest("button");
  if (!button) return;
  box.querySelectorAll("button").forEach((item) => item.setAttribute("aria-pressed", String(item === button)));
  pick(button.dataset);
  refresh();
});
choose(period, (d) => { days = Number(d.days); });
choose(category, (d) => { kind = d.category; });
district.addEventListener("change", refresh);

// The room the panels take on a wide screen: no area is hidden behind them. What lies over the top and the
// bottom wraps to more rows on a narrower window, so its height is measured.
function covers(part) {
  return [...document.querySelectorAll(`.mapwin__${part} > *`)].map((el) => el.getBoundingClientRect()).filter((r) => r.width);
}
const sidePad = () => {
  if (!map || window.matchMedia("(max-width: 980px)").matches) return null;
  const box = map.getContainer().getBoundingClientRect();
  const top = Math.max(0, ...covers("top").map((r) => r.bottom - box.top));
  const foot = Math.max(0, ...covers("foot").map((r) => box.bottom - r.top));
  return { paddingTopLeft: [90, top + 32], paddingBottomRight: [460, foot + 32] };
};
const fitAll = () => {
  M?.fit(map, data.areas.filter((a) => points.some((p) => p.areaId === a.id)).map((a) => [a.lat, a.lng]), sidePad() ?? 46, 14);
  placeNames();
};
M?.zoom(map, document.querySelector("#map-zoom"), fitAll);
map?.on("zoomend", placeNames);
refresh();
map?.invalidateSize({ animate: false });

// The AI card shows its one sentence until asked for the rest
document.querySelector("[data-brief-toggle]")?.addEventListener("click", (e) => {
  const open = e.currentTarget.parentElement.classList.toggle("is-open");
  e.currentTarget.setAttribute("aria-expanded", String(open));
  e.currentTarget.textContent = open ? "Show less" : "Read the whole analysis";
});
fitAll();
