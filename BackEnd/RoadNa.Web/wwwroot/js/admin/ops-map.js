"use strict";

// Operations map. Report pins and the newest position of each crew vehicle come from the server (#ops-data) and are drawn on
// the real map (Leaflet + OpenStreetMap, wwwroot/js/map.js). Pick a status to show or hide those pins; pick a pin for its details.
const M = window.RoadNaMap;
const L = window.L;
const data = JSON.parse(document.getElementById("ops-data").textContent);
const STATUS = {
  review: { label: "To review", tone: "slate", chip: "chip--submitted" },
  waiting: { label: "Waiting for a team", tone: "red", chip: "chip--critical" },
  progress: { label: "In progress", tone: "amber", chip: "chip--progress" },
  check: { label: "To check", tone: "teal", chip: "chip--assigned" },
  fixed: { label: "Fixed this week", tone: "green", chip: "chip--resolved" },
};
const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
const map = M.create(document.querySelector("#ops-map"), { zoom: 14, wheel: true, center: M.IRBID, label: "Operations map. Pins are reports and teams." });
const statsList = document.querySelector("#ops-stats");
const cardBody = document.querySelector("#card-body");
const attention = document.querySelector("#attention");
const teamsToggle = document.querySelector("#layer-teams");
const visible = new Set(data.startStatuses);
teamsToggle.checked = data.startWithTeams;

const decorate = (marker, label) => marker.on("add", () => {
  const node = marker.getElement();
  if (!node) return;
  node.setAttribute("role", "button");
  node.setAttribute("aria-label", label);
  node.title = label;
});
const layers = Object.fromEntries(Object.keys(STATUS).map((key) => [key, L.layerGroup()]));
const markers = new Map();
const teamLayer = L.layerGroup();
const teamMarkers = new Map();

data.reports.forEach((r) => {
  const marker = M.pin(map, { lat: r.lat, lng: r.lng, tone: STATUS[r.status].tone, size: "sm", label: r.title, className: r.status === "waiting" ? "ops-waiting" : "" });
  marker.remove();
  decorate(marker, `${r.reference} ${r.title}, ${STATUS[r.status].label}`);
  marker.on("click", () => showReport(r));
  layers[r.status].addLayer(marker);
  markers.set(`r${r.id}`, marker);
});
data.teams.forEach((t) => {
  const marker = M.pin(map, { lat: t.lat, lng: t.lng, tone: "ink", icon: "i-truck", label: t.name, className: "ops-team" });
  marker.remove();
  decorate(marker, t.name);
  marker.on("click", () => showTeam(t));
  teamLayer.addLayer(marker);
  teamMarkers.set(`t${t.id}`, marker);
});

// ----- Cards -----
const text = (tag, value, className) => { const el = document.createElement(tag); if (className) el.className = className; el.textContent = value; return el; };
function showCard(title, lines, key, extra) {
  cardBody.textContent = "";
  cardBody.append(text("h2", title, "panel__title"));
  lines.forEach((line) => cardBody.append(text("p", line, "ops-card__hint")));
  if (extra) cardBody.append(extra);
  document.querySelectorAll(".rn-marker.is-active").forEach((n) => n.classList.remove("is-active"));
  (markers.get(key) || teamMarkers.get(key))?.getElement()?.classList.add("is-active");
}
function showReport(r) {
  const chip = text("span", STATUS[r.status].label, `chip ${STATUS[r.status].chip}`);
  const link = Object.assign(document.createElement("a"), { className: "btn btn--outline btn--sm", href: `/admin/review-assign`, textContent: "Open review and assign" });
  showCard(r.title, [`${r.reference} · ${r.place || "Place not named"}`, `${r.priority} priority · reported ${r.reported}`], `r${r.id}`, r.status === "review" || r.status === "waiting" ? link : chip);
  if (r.status !== "review" && r.status !== "waiting") cardBody.prepend(chip);
}
function showTeam(t) { showCard(t.name, [`${t.plate} · ${t.kind}`, `Last position ${t.seen}`], `t${t.id}`); }

// ----- Stats and the needs-attention list -----
const statButtons = new Map();
function renderStats() {
  const counts = Object.fromEntries(Object.keys(STATUS).map((k) => [k, 0]));
  data.reports.forEach((r) => { counts[r.status] += 1; });
  Object.entries(STATUS).forEach(([key, info]) => {
    if (!statButtons.has(key)) {
      const li = document.createElement("li");
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = `ops-stat ops-stat--${info.tone}`;
      const num = document.createElement("strong");
      btn.append(Object.assign(document.createElement("span"), { className: "ops-stat__dot" }), num, text("span", info.label));
      btn.addEventListener("click", () => { visible.has(key) ? visible.delete(key) : visible.add(key); applyLayers(); });
      li.append(btn);
      statsList.append(li);
      statButtons.set(key, { btn, num });
    }
    const { btn, num } = statButtons.get(key);
    btn.setAttribute("aria-pressed", String(visible.has(key)));
    num.textContent = String(counts[key]);
  });
}
function renderAttention() {
  attention.textContent = "";
  const order = ["waiting", "check", "review"];
  const items = data.reports.filter((r) => order.includes(r.status) && visible.has(r.status)).sort((a, b) => order.indexOf(a.status) - order.indexOf(b.status)).slice(0, 7);
  if (!items.length) { attention.append(text("li", "Nothing needs attention in the layers you are showing.", "attn__empty")); return; }
  items.forEach((r) => {
    const li = document.createElement("li");
    const btn = document.createElement("button");
    btn.type = "button";
    btn.className = "attn__item";
    btn.append(text("span", STATUS[r.status].label, `chip ${STATUS[r.status].chip}`), text("strong", r.title), text("span", `${r.place} · reported ${r.reported}`, "attn__meta"));
    btn.addEventListener("click", () => { reduceMotion ? map.setView([r.lat, r.lng], 15) : map.flyTo([r.lat, r.lng], 15, { duration: 0.6 }); showReport(r); });
    li.append(btn);
    attention.append(li);
  });
}
function applyLayers() {
  Object.entries(layers).forEach(([key, group]) => (visible.has(key) ? group.addTo(map) : group.remove()));
  teamsToggle.checked ? teamLayer.addTo(map) : teamLayer.remove();
  renderStats();
  renderAttention();
}
teamsToggle.addEventListener("change", applyLayers);

applyLayers();
const fit = () => {
  const points = data.reports.map((r) => [r.lat, r.lng]).concat(data.teams.map((t) => [t.lat, t.lng]));
  map.invalidateSize({ animate: false });
  if (points.length) M.fit(map, points, 40, 15);
};
fit();
window.setTimeout(fit, 300);
