"use strict";

// The heatmap. The server hands this page the last 90 days of reports (as points), the areas and the crews
// in #heat-data. The script groups the points by area for the chosen period, category and district, and draws
// them on the real map (Leaflet + OpenStreetMap through map.js). Nothing is stored here.
const M = window.RoadNaMap;
const data = JSON.parse(document.querySelector("#heat-data").textContent);
const container = document.querySelector("#heatmap");
const tip = document.querySelector("#map-tip");
const tipName = document.querySelector("#tip-name");
const tipMeta = document.querySelector("#tip-meta");
const category = document.querySelector("#category");
const district = document.querySelector("#district");
const period = document.querySelector("#period");
const sub = document.querySelector("#map-sub");
const ranking = document.querySelector("#ranking");
const rankEmpty = document.querySelector("#rank-empty");
const bars = document.querySelector("#district-bars");

const now = new Date(data.now).getTime();
const DAY = 86400000;
const categoryName = new Map(data.categories.map((c) => [c.id, c.name]));
const areaById = new Map(data.areas.map((a) => [a.id, a]));
const points = data.points.map((p) => ({ ...p, at: new Date(p.createdAt).getTime() }));
const plural = (n, word) => `${n} ${word}${n === 1 ? "" : "s"}`;

const map = M?.create(document.querySelector("#heat-map"), { zoom: 13, wheel: true, label: "Map of the city with report density hotspots. Use the arrow keys to pan and plus or minus to zoom." });
const groups = window.L ? { heat: L.layerGroup(), pins: L.layerGroup(), crews: L.layerGroup() } : {};
let days = 30;
let activeId = null;
let spots = [];

// Reports that pass the category and period filters (the district filter is applied to the spots).
const matching = () => points.filter((p) =>
  now - p.at <= days * DAY && (category.value === "all" || String(p.categoryId) === category.value));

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

const draw = () => {
  clearMap();
  if (!map) return;
  visibleSpots().forEach((spot) => {
    const layer = M.heat(map, { lat: spot.lat, lng: spot.lng, radius: spot.radius, level: spot.level, opacity: 0.8 });
    layer.on("click", () => highlight(spot.id));
    spot.layer = layer;
    groups.heat.addLayer(layer);
    spot.reports.forEach((r) => {
      const marker = L.marker([r.lat, r.lng], { icon: L.divIcon({ className: "rn-marker", html: '<span class="rn-dot rn-dot--ink"></span>', iconSize: [18, 18], iconAnchor: [9, 9] }), title: `${r.reference}: ${r.title}` });
      groups.pins.addLayer(marker);
    });
  });
  data.crews.forEach((c) => {
    const marker = L.marker([c.lat, c.lng], { icon: L.divIcon({ className: "rn-marker", html: '<span class="rn-pin rn-pin--teal rn-pin--crew"></span>', iconSize: [28, 28], iconAnchor: [14, 14] }), title: c.name });
    groups.crews.addLayer(marker);
  });
};

const positionTip = () => {
  const spot = spots.find((s) => s.id === activeId);
  if (tip.hidden || !spot || !map) return;
  const point = map.latLngToContainerPoint([spot.lat, spot.lng]);
  const width = container.clientWidth;
  const height = container.clientHeight;
  const controls = container.querySelector(".map-zoom");
  const above = point.y - tip.offsetHeight - 18;
  const top = Math.max(12, Math.min(height - tip.offsetHeight - 12, above >= 12 ? above : point.y + 18));
  let rightInset = 12;
  if (top < controls.offsetTop + controls.offsetHeight) rightInset += controls.offsetWidth + 12;
  const edge = tip.offsetWidth / 2;
  tip.style.left = Math.max(12 + edge, Math.min(width - rightInset - edge, point.x)) + "px";
  tip.style.top = top + "px";
};

function highlight(id, pan = false) {
  activeId = id;
  const spot = visibleSpots().find((s) => s.id === id);
  ranking.querySelectorAll(".rank").forEach((rank) => {
    const active = Boolean(spot) && Number(rank.dataset.id) === id;
    rank.classList.toggle("is-active", active);
    rank.setAttribute("aria-pressed", String(active));
  });
  spots.forEach((s) => s.layer?.getElement()?.classList.toggle("is-active", s === spot));
  if (!spot) { tip.hidden = true; return; }
  tipName.textContent = spot.name;
  tipMeta.textContent = `${plural(spot.count, "report")} · mostly ${spot.topCategory}`;
  tip.hidden = false;
  if (pan && map) map.panTo([spot.lat, spot.lng], { animate: !window.matchMedia("(prefers-reduced-motion: reduce)").matches });
  positionTip();
}

// Hotspot ranking and the "by district" bars, built from the spots (text only, no markup from data)
const drawLists = () => {
  const shown = visibleSpots();
  ranking.replaceChildren(...shown.map((spot, i) => {
    const li = document.createElement("li");
    const button = document.createElement("button");
    button.type = "button";
    button.className = "rank";
    button.dataset.id = String(spot.id);
    const n = Object.assign(document.createElement("span"), { className: "rank__n", textContent: String(i + 1) });
    const main = document.createElement("span");
    main.className = "rank__main";
    const name = Object.assign(document.createElement("strong"), { textContent: spot.name });
    const meta = Object.assign(document.createElement("span"), { textContent: `${plural(spot.count, "report")} · mostly ${spot.topCategory}` });
    main.append(name, meta);
    const count = Object.assign(document.createElement("span"), { className: "rank__count", textContent: String(spot.count) });
    button.append(n, main, count);
    button.addEventListener("click", () => highlight(spot.id, true));
    li.append(button);
    return li;
  }));
  rankEmpty.hidden = shown.length > 0;

  const top = shown[0]?.count || 1;
  bars.replaceChildren(...shown.map((spot) => {
    const li = document.createElement("li");
    const label = Object.assign(document.createElement("span"), { textContent: spot.name });
    const track = document.createElement("div");
    track.className = "progress";
    const fill = document.createElement("span");
    fill.style.transform = `scaleX(${spot.count / top})`;
    track.append(fill);
    const value = Object.assign(document.createElement("strong"), { className: "num", textContent: String(spot.count) });
    li.append(label, track, value);
    return li;
  }));
};

// Trend: reports in this period against the same length of time before it
const drawTrend = () => {
  const inPeriod = points.filter((p) => now - p.at <= days * DAY && (category.value === "all" || String(p.categoryId) === category.value)).length;
  const before = points.filter((p) => now - p.at > days * DAY && now - p.at <= 2 * days * DAY && (category.value === "all" || String(p.categoryId) === category.value)).length;
  const change = document.querySelector("#fc-change");
  document.querySelector("#fc-period").textContent = `Last ${days} days`;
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
  sub.textContent = `Last ${days} days · ${plural(total, "report")} mapped in ${plural(shown.length, "area")}`;
  if (!shown.some((s) => s.id === activeId)) activeId = shown[0]?.id ?? null;
  highlight(activeId);
  // The layer checkboxes decide what is on the map
  document.querySelectorAll("[data-layer]").forEach((input) => { if (map && groups[input.dataset.layer]) (input.checked ? groups[input.dataset.layer].addTo(map) : groups[input.dataset.layer].remove()); });
};

document.querySelectorAll("[data-layer]").forEach((input) => {
  input.addEventListener("change", () => {
    container.toggleAttribute("data-show-" + input.dataset.layer, input.checked);
    const group = groups[input.dataset.layer];
    if (map && group) (input.checked ? group.addTo(map) : group.remove());
  });
  container.toggleAttribute("data-show-" + input.dataset.layer, input.checked);
});

period.querySelectorAll("button").forEach((button) => {
  button.addEventListener("click", () => {
    period.querySelectorAll("button").forEach((item) => item.setAttribute("aria-pressed", String(item === button)));
    days = Number(button.dataset.days);
    refresh();
  });
});
category.addEventListener("change", refresh);
district.addEventListener("change", refresh);
map?.on("move zoom", positionTip);
window.addEventListener("resize", positionTip);

const fitAll = () => { const all = data.areas.filter((a) => points.some((p) => p.areaId === a.id)).map((a) => [a.lat, a.lng]); if (all.length) M?.fit(map, all, 30, 14); };
document.querySelectorAll("[data-zoom]").forEach((button) => {
  button.addEventListener("click", () => {
    const action = button.dataset.zoom;
    if (action === "in") map?.zoomIn();
    else if (action === "out") map?.zoomOut();
    else fitAll();
  });
});
refresh();
fitAll();
