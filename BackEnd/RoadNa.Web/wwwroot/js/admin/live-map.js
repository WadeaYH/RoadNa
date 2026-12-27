// Live map (manager): a dark 3D map of Jordan with black buildings and 3D crew vans on real roads.
// The crews, their jobs, the reports and the escalations are real (the server puts them in #live-db, already
// limited to the viewer's city). Only the crew positions are drawn on the page: a crew on the way drives to its job,
// a crew on site stays there, the others wait at the depot. No vehicle sends GPS yet.
// The reviewer can give a report to a free crew; the manager decides escalations. Both post to the server, and the
// page asks the server again every few seconds, so a job moves only when its team leader moves it.
// City borders, centres and depots come from the server too (the saved ones), stored routes from /js/data/live-routes.js.
// Map data © OpenStreetMap contributors, tiles by OpenFreeMap, buildings © Microsoft (ODbL).
import * as THREE from '/js/cityworld/three.js';
import { vehicleGroup, carMaterials } from '/js/cityworld/cars.js';
import { figureGroup, makeLook, poseOf } from '/js/cityworld/figure.js';
import { rng } from '/js/cityworld/kit.js';
import { smallMap } from '/js/admin/live-mini.js';

const $ = (s, root = document) => root.querySelector(s);
const esc = (s) => String(s ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const icon = (id, size = 18) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#i-${id}"/></svg>`;
const Pins = window.RoadNaPins;
const app = $('#live'), detail = $('#live-detail');
const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
const isPhone = () => window.innerWidth < 720;
const KIND_COLOR = { roads: '#e0862f', lighting: '#d6a72a', sanitation: '#3f9a6d', parks: '#5aa86f', drainage: '#4f86c0' };
const VEHICLE = { patch: 'Asphalt patch truck', bucket: 'Bucket truck', compactor: 'Compactor truck', jetter: 'Jetter tanker' };
const FILE_KEYS = { IR: 'irbid', AM: 'amman', ZA: 'zarqa' }; // the name a city has in the stored files, by its code
const BUILDINGS = ['irbid', 'amman', 'zarqa']; // municipalities with stored building footprints
const Pixels = window.RoadNaGroups.pixels;
const drives = (c) => Boolean(c.vehicle && !c.vehicleNote);
const SPEED = 8; // a van on the way is drawn eight times faster than real time
const nowMin = () => { const d = new Date(); return d.getHours() * 60 + d.getMinutes() + d.getSeconds() / 60; };
const NOW_MIN = nowMin(), DAY_START = NOW_MIN; // Replay and Coverage cover the time since the map was opened
const toRad = Math.PI / 180;
const fmtClock = (m) => { const h = Math.floor(m / 60) % 24; return `${h % 12 || 12}:${String(Math.floor(m % 60)).padStart(2, '0')} ${h < 12 ? 'am' : 'pm'}`; };
// Minutes in words: 40 min, 5 h, 3 days.
const span = (min) => (min < 90 ? `${min} min` : min < 2880 ? `${Math.round(min / 60)} h` : `${Math.round(min / 1440)} days`);

function fallback(text) { app.dataset.state = 'fallback'; if (text) $('#fallback-text').textContent = text; $('#live-fallback').hidden = false; }
function webglAvailable() { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch { return false; } }

// --- Geometry helpers -------------------------------------------------------------------------------
const meters = (a, b) => { const dLat = (b[1] - a[1]) * toRad, dLng = (b[0] - a[0]) * toRad, m = Math.cos(((a[1] + b[1]) / 2) * toRad); return 6371000 * Math.hypot(dLat, dLng * m); };
function path(coords) { const cum = [0]; for (let i = 1; i < coords.length; i++) cum.push(cum[i - 1] + meters(coords[i - 1], coords[i])); return { coords, cum, length: cum[cum.length - 1] || 0 }; }
function along(p, d) {
  const c = p.coords, cum = p.cum;
  if (d <= 0 || c.length < 2) return { p: c[0], i: 0 };
  if (d >= p.length) return { p: c[c.length - 1], i: c.length - 2 };
  let i = 1; while (cum[i] < d) i++;
  const k = (d - cum[i - 1]) / (cum[i] - cum[i - 1] || 1), a = c[i - 1], b = c[i];
  return { p: [a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k], i: i - 1 };
}
const bboxOf = (mp) => { const pts = mp.coordinates.flatMap((poly) => poly[0]); return [[Math.min(...pts.map((p) => p[0])), Math.min(...pts.map((p) => p[1]))], [Math.max(...pts.map((p) => p[0])), Math.max(...pts.map((p) => p[1]))]]; };

// --- Who is looking: a municipality sees its own data only ---------------------------------------------
// The server says whose city it is (null = the super admin, who may look at all cities or pick one).
function scopeFor(D, DB) {
  const role = DB.role;
  if (DB.municipalityId == null) {
    const acting = (window.name || '').match(/(?:^|;)roadna-muni:([a-z]+)/)?.[1];
    const m = D.MUNICIPALITIES.find((x) => x.key === acting);
    return { role, all: !m, munis: m ? [m] : D.MUNICIPALITIES };
  }
  return { role, all: false, munis: [D.MUNICIPALITIES.find((x) => x.id === DB.municipalityId)] };
}

// The server's rows in the shapes the map code uses (report numbers are the ids on the map).
function fromServer(MUNICIPALITIES, DB) {
  const REPORTS = DB.reports.map((r) => ({
    id: r.ref, dbId: r.id, municipality_id: r.municipalityId, title: r.title, place: r.place || r.category, dept: r.dept,
    lng: Number(r.lng), lat: Number(r.lat), status: r.status, priority: r.priority, icon: r.icon, late: r.late, createdAt: r.createdAt, closedAt: r.closedAt,
    jobId: r.jobId, dueAt: r.dueAt, photo: r.photoAsk,
    escalation: r.escalation ? { id: r.escalation.id, order: r.escalation.order, by: r.escalation.by, quote: r.escalation.quote, minutes: r.escalation.minutes, dueAt: r.escalation.dueAt } : null,
  }));
  const known = new Set(REPORTS.map((r) => r.id));
  const CREWS = DB.crews.map((c) => ({
    id: c.id, municipality_id: c.municipalityId, name: c.name, kind: c.kind, vehicle: c.vehicle, plate: !c.plate ? '' : c.vehicleNote ? `${c.plate}, out of work` : c.plate, vehicleNote: c.vehicleNote,
    leader: c.leader, members: c.members, supervisor: c.supervisor, dept: c.dept, doing: c.doing, emergency: c.emergency, plan: c.plan.filter((ref) => known.has(ref)),
  }));
  return { MUNICIPALITIES, CREWS, REPORTS };
}

// --- The dark style: grey ground, lighter roads, black extruded buildings ------------------------------
// English where OSM has it, Arabic otherwise (shaped by the right-to-left text plugin, stored locally).
const name = ['coalesce', ['get', 'name:en'], ['get', 'name']];
function style(scope) {
  const bordered = scope.munis.filter((m) => m.boundary); // a city without a saved border has no line and no shade around it
  const area = { type: 'MultiPolygon', coordinates: bordered.flatMap((m) => m.boundary.coordinates) };
  const world = [[-180, -85], [180, -85], [180, 85], [-180, 85], [-180, -85]];
  const mask = { type: 'Feature', properties: {}, geometry: { type: 'Polygon', coordinates: [world, ...area.coordinates.map((p) => p[0])] } };
  const withBuildings = scope.munis.filter((m) => BUILDINGS.includes(m.key));
  const sources = {
    omt: { type: 'vector', url: 'https://tiles.openfreemap.org/planet', attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors · <a href="https://openfreemap.org">OpenFreeMap</a>' },
    mask: { type: 'geojson', data: bordered.length ? mask : { type: 'FeatureCollection', features: [] } },
    bounds: { type: 'geojson', data: { type: 'FeatureCollection', features: bordered.map((m) => ({ type: 'Feature', properties: { name: m.short, id: m.id }, geometry: m.boundary })) } },
  };
  // OpenStreetMap has few buildings mapped in these cities, so footprints come from Microsoft's open dataset (ODbL),
  // stored per municipality: a municipality loads only its own.
  for (const m of withBuildings) sources[`b-${m.key}`] = { type: 'geojson', data: `/data/buildings/${m.key}.geojson`, maxzoom: 15, tolerance: 0.5, buffer: 16, attribution: m.key === 'irbid' ? 'Buildings © <a href="https://overturemaps.org">Overture Maps</a> (OpenStreetMap, Microsoft; ODbL)' : 'Buildings © <a href="https://github.com/microsoft/GlobalMLBuildingFootprints">Microsoft</a> (ODbL)' };
  // OpenStreetMap's own buildings only where there is no footprint file, so no building is drawn twice.
  const others = bordered.filter((m) => !BUILDINGS.includes(m.key));
  const osmFilter = others.length ? ['within', { type: 'MultiPolygon', coordinates: others.flatMap((m) => m.boundary.coordinates) }] : withBuildings.length ? ['==', ['zoom'], -1] : ['>', ['zoom'], -1];
  const ext = (id, source, sourceLayer, height, extra = {}) => ({ id, type: 'fill-extrusion', source, ...(sourceLayer ? { 'source-layer': sourceLayer } : {}), minzoom: 12.5, ...extra,
    paint: { 'fill-extrusion-color': ['interpolate', ['linear'], height, 4, '#050606', 20, '#0d0f10'], 'fill-extrusion-height': ['interpolate', ['linear'], ['zoom'], 12.5, 0, 14.2, height], 'fill-extrusion-opacity': 0.97, 'fill-extrusion-vertical-gradient': true } });
  return {
    version: 8,
    glyphs: 'https://tiles.openfreemap.org/fonts/{fontstack}/{range}.pbf',
    sources,
    light: { anchor: 'viewport', color: '#ffffff', intensity: 0.5, position: [1.3, 200, 35] },
    layers: [
      { id: 'bg', type: 'background', paint: { 'background-color': '#262b2f' } },
      { id: 'landcover', type: 'fill', source: 'omt', 'source-layer': 'landcover', paint: { 'fill-color': '#273029', 'fill-opacity': 0.8 } },
      { id: 'park', type: 'fill', source: 'omt', 'source-layer': 'park', paint: { 'fill-color': '#24342a' } },
      { id: 'landuse', type: 'fill', source: 'omt', 'source-layer': 'landuse', filter: ['in', ['get', 'class'], ['literal', ['residential', 'commercial', 'industrial', 'retail']]], paint: { 'fill-color': '#2b3135' } },
      { id: 'water', type: 'fill', source: 'omt', 'source-layer': 'water', paint: { 'fill-color': '#0d1a24' } },
      { id: 'waterway', type: 'line', source: 'omt', 'source-layer': 'waterway', paint: { 'line-color': '#11263a', 'line-width': 1.2 } },
      { id: 'road-minor', type: 'line', source: 'omt', 'source-layer': 'transportation', minzoom: 12, filter: ['in', ['get', 'class'], ['literal', ['minor', 'service', 'track']]],
        layout: { 'line-cap': 'round', 'line-join': 'round' }, paint: { 'line-color': '#3f474d', 'line-width': ['interpolate', ['exponential', 1.6], ['zoom'], 12, 0.5, 16, 6, 19, 22] } },
      { id: 'road-major', type: 'line', source: 'omt', 'source-layer': 'transportation', filter: ['in', ['get', 'class'], ['literal', ['motorway', 'trunk', 'primary', 'secondary', 'tertiary']]],
        layout: { 'line-cap': 'round', 'line-join': 'round' }, paint: { 'line-color': ['match', ['get', 'class'], ['motorway', 'trunk'], '#6f6650', '#58626a'], 'line-width': ['interpolate', ['exponential', 1.6], ['zoom'], 6, 0.6, 12, 2, 16, 12, 19, 40] } },
      { id: 'country', type: 'line', source: 'omt', 'source-layer': 'boundary', filter: ['==', ['get', 'admin_level'], 2], paint: { 'line-color': '#6b7a80', 'line-width': 1.2, 'line-dasharray': [3, 2] } },
      ext('buildings-osm', 'omt', 'building', ['coalesce', ['get', 'render_height'], 8], { minzoom: 13, filter: osmFilter }),
      ...withBuildings.map((m) => ext(`buildings-${m.key}`, `b-${m.key}`, null, ['get', 'h'])),
      { id: 'street-names', type: 'symbol', source: 'omt', 'source-layer': 'transportation_name', minzoom: 14.5,
        layout: { 'symbol-placement': 'line', 'text-field': name, 'text-font': ['Noto Sans Regular'], 'text-size': 11, 'text-letter-spacing': 0.04 }, paint: { 'text-color': '#8f9aa0', 'text-halo-color': '#111416', 'text-halo-width': 1.4 } },
      { id: 'places', type: 'symbol', source: 'omt', 'source-layer': 'place', filter: ['in', ['get', 'class'], ['literal', ['city', 'town', 'suburb', 'neighbourhood', 'quarter']]],
        layout: { 'text-field': name, 'text-font': ['Noto Sans Regular'], 'text-size': ['match', ['get', 'class'], 'city', 15, 'town', 13, 11.5], 'text-max-width': 8 },
        paint: { 'text-color': ['match', ['get', 'class'], ['city', 'town'], '#c9d2d6', '#7f8a90'], 'text-halo-color': '#0f1214', 'text-halo-width': 1.5 } },
      // Everything outside the municipality's boundary is dimmed: it is not this municipality's to see.
      { id: 'mask', type: 'fill', source: 'mask', paint: { 'fill-color': '#07090a', 'fill-opacity': scope.all ? 0.35 : 0.72 } },
      { id: 'bounds-glow', type: 'line', source: 'bounds', paint: { 'line-color': '#3cc4c9', 'line-width': 8, 'line-opacity': 0.16, 'line-blur': 6 } },
      { id: 'bounds', type: 'line', source: 'bounds', paint: { 'line-color': '#3cc4c9', 'line-width': 1.6, 'line-opacity': 0.85, 'line-dasharray': [2, 1.5] } },
    ],
  };
}

function start() {
  let DB = null;
  try { DB = JSON.parse($('#live-db')?.textContent || 'null'); } catch { DB = null; }
  const ROUTES = window.RoadNaLiveRoutes, ML = window.maplibregl;
  if (!DB?.cities?.length || !ROUTES || !ML) { fallback('The map files did not load. The 2D operations map shows the same crews.'); return; }
  if (!webglAvailable()) { fallback(); return; }

  const CITIES = DB.cities.map((c) => ({ ...c, key: FILE_KEYS[c.code] ?? c.code.toLowerCase() }));
  const D = fromServer(CITIES, DB);
  // The reviewer gives reports to crews; the manager decides escalations. Each only watches the other's work.
  const canAssign = DB.canAssign === true, canDecide = DB.canDecide === true;
  const scope = scopeFor(D, DB), ids = new Set(scope.munis.map((m) => m.id));
  const muniOf = (id) => D.MUNICIPALITIES.find((m) => m.id === id);
  const serverNow = new Date(DB.now + (String(DB.now).endsWith('Z') ? '' : 'Z')).getTime();
  const minutesSince = (iso) => Math.max(0, Math.round((serverNow - new Date(iso + (String(iso).endsWith('Z') ? '' : 'Z')).getTime()) / 60000));
  // Only rows whose municipality_id is this municipality. A report outside the city's outline is drawn too: the outline
  // is the governorate's, and every map shows the same reports.
  // A report not yet given to a crew counts its wait from the moment it was sent.
  const reports = D.REPORTS.filter((r) => ids.has(r.municipality_id))
    .map((r) => ({ ...r, waitMin: r.status === 'waiting' || r.status === 'review' ? minutesSince(r.createdAt) : 0, decided: null }));
  const reportById = new Map(reports.map((r) => [r.id, r]));

  // --- Routing on the stored road network --------------------------------------------------------------
  const pointOf = (muni, id) => { if (id === 'depot') return muni.depot; const r = reportById.get(id) || D.REPORTS.find((x) => x.id === id); return r ? [r.lng, r.lat] : null; };
  // `here` is the crew's own place: it stands in for a report that has left the list since the crew went there.
  function route(muni, a, b, here) {
    if (!a || !b || a === b) return null;
    const R = ROUTES[muni.key] || {};
    const f = R[`${a}>${b}`]; if (f) return f;
    const r = R[`${b}>${a}`]; if (r) return { dist: r.dist, dur: r.dur, coords: [...r.coords].reverse() };
    const A = pointOf(muni, a) ?? here, B = pointOf(muni, b) ?? here;
    if (!A || !B) return null;
    const d = meters(A, B);
    return { dist: d, dur: d / 8, coords: [A, B] };
  }

  // --- Crews: their open jobs in order, and where the van is drawn ----------------------------------------
  const crews = D.CREWS.filter((c) => ids.has(c.municipality_id)).map((c) => {
    const muni = muniOf(c.municipality_id), short = Pins.shortName(c.name);
    const depot = muni.depot ?? muni.center;
    return { ...c, muni: { ...muni, depot }, short, color: KIND_COLOR[c.kind], at: 'depot', from: 'depot', to: null, leg: null, d: 0, phase: 'idle', hold: true, wait: 0, pos: depot, heading: 0, speedMs: 0, ping: 0, plan: [...c.plan], serverPlan: String(c.plan), done: [], trail: [], legSpeed: 7, segI: 0 };
  });
  const crewById = new Map(crews.map((c) => [c.id, c]));
  function startLeg(c, to) {
    const r = route(c.muni, c.at, to, c.pos);
    c.from = c.at; c.to = to; c.leg = path(r ? r.coords : [c.pos, c.pos]); c.d = 0; c.phase = 'drive'; c.legSpeed = r ? Math.max(5.5, r.dist / Math.max(1, r.dur)) : 7;
  }
  let simT = 0;
  function advance(c, sdt, live) {
    if (c.phase === 'drive') {
      const v = (drives(c) ? c.legSpeed : 1.6) * (0.85 + 0.15 * Math.sin(simT / 30 + c.id));
      c.speedMs = v; c.d += v * sdt;
      // A crew "on the way" has not arrived until its leader says so: the drawn van stops short and waits.
      if (c.doing === 'on_way' && c.to !== 'depot') { const stop = c.leg.length * 0.9; if (c.d >= stop) { c.d = stop; c.speedMs = 0; } }
      if (c.d >= c.leg.length) {
        c.d = c.leg.length; c.at = c.to; c.speedMs = 0;
        if (c.to === 'depot' && !c.plan.length) { c.phase = 'idle'; if (live) note(`${c.name} is back at the depot`, 'Free for the next job', 'good'); }
        else if (c.to === 'depot') { c.phase = 'idle'; c.hold = true; } // the next job waits for "On my way"
        else c.phase = 'work';
      }
    } else if (c.phase === 'idle' && c.plan.length && !c.hold) startLeg(c, c.plan.shift());
    if (c.leg) { const at = along(c.leg, c.d); c.pos = at.p; c.segI = at.i; }
  }
  function aim(c, dt) {
    if (c.phase !== 'drive' || !c.leg) return;
    const k = c.segI ?? 0, a = c.leg.coords[k], b = c.leg.coords[Math.min(c.leg.coords.length - 1, k + 1)];
    if (!a || !b || (a[0] === b[0] && a[1] === b[1])) return;
    const target = Math.atan2((b[1] - a[1]), (b[0] - a[0]) * Math.cos(c.pos[1] * toRad));
    let delta = target - c.heading; while (delta > Math.PI) delta -= Math.PI * 2; while (delta < -Math.PI) delta += Math.PI * 2;
    c.heading += delta * Math.min(1, dt * 6);
  }

  // Where each crew is now, from the status of its current job: on the way (driving, part of the way there),
  // arrived or working (on site), or only assigned (waiting at the depot until the crew presses "On my way").
  const fixed = new Set(reports.filter((r) => r.status === 'fixed').map((r) => r.id));
  let clock = NOW_MIN;
  function place(c) {
    const first = c.plan[0];
    if (!first) return;
    if (c.doing === 'on_way') { c.plan.shift(); c.hold = false; startLeg(c, first); c.d = c.leg.length * 0.35; }
    else if (c.doing === 'arrived' || c.doing === 'in_progress') {
      c.plan.shift(); c.hold = false; startLeg(c, first);
      c.d = c.leg.length; c.at = first; c.phase = 'work';
    }
    if (c.leg) { const at = along(c.leg, c.d); c.pos = at.p; c.segI = at.i; }
  }
  crews.forEach(place);

  function step(dt) {
    const sdt = dt * SPEED;
    simT += sdt; clock = nowMin(); // the clock is the real time; only the drive is drawn faster
    for (const c of crews) {
      advance(c, sdt, true); aim(c, dt); c.ping += dt;
      const last = c.trail[c.trail.length - 1];
      if (!last || clock - last[0] > 0.33) c.trail.push([clock, c.pos[0], c.pos[1]]);
    }
  }

  // Report status, live: what the crews are doing decides it.
  function reportState(r) {
    if (fixed.has(r.id)) return 'fixed';
    for (const c of crews) {
      if (c.to === r.id && c.phase === 'drive') return 'enroute';
      if (c.at === r.id && c.phase === 'work') return 'working';
    }
    if (crews.some((c) => c.plan.includes(r.id))) return 'queued';
    if (r.status === 'check') return 'check';
    return r.status;
  }
  const STATE_TEXT = { review: 'To review', waiting: 'Waiting for a crew', queued: 'Crew assigned, not left yet', enroute: 'Crew on the way', working: 'Crew working on it', progress: 'Being fixed', check: 'Fixed, waiting for the check', fixed: 'Fixed' };
  // The pin says the same on every map: the state the server gave.
  const pinOf = (r) => ({ ...r, status: fixed.has(r.id) ? 'fixed' : r.status, late: r.late && !fixed.has(r.id) });
  // Fixed reports are on the map only when the Fixed switch is on, for the days chosen beside it.
  const onMap = (r) => !fixed.has(r.id) || (state.layers.fixed && Pins.fixedWithin(r.closedAt, DB.now, state.days));
  const crewFor = (r) => crews.find((c) => c.to === r.id || (c.at === r.id && c.phase === 'work')) || crews.find((c) => c.plan.includes(r.id));
  const statusText = (c) => c.emergency && !['on_way', 'arrived', 'in_progress'].includes(c.doing) ? 'Going to an emergency' : c.phase === 'drive' ? (c.to === 'depot' ? 'Driving back to the depot' : 'On the way') : c.phase === 'work' ? (c.doing === 'arrived' ? 'Arrived at the site' : 'On site, working') : c.plan.length ? `At the depot, ${c.plan.length} job${c.plan.length > 1 ? 's' : ''} assigned` : 'Free at the depot';
  // What a crew is doing, as one word for its colour. "Free" is the server's rule: not out on a job and no emergency ahead.
  const goOf = (c) => (c.phase === 'work' && c.at !== 'depot' ? 'job' : c.phase === 'drive' ? 'way' : c.emergency ? 'emergency' : 'free');
  const placeOf = (id) => (id === 'depot' ? 'Depot' : reportById.get(id)?.place ?? id);

  // --- Map --------------------------------------------------------------------------------------------
  const own = scope.munis[0], fitBox = scope.all ? [[34.9, 29.2], [39.3, 33.4]] : own.boundary ? bboxOf(own.boundary) : [[own.center[0] - 0.08, own.center[1] - 0.06], [own.center[0] + 0.08, own.center[1] + 0.06]];
  // How far the camera may go: the city and every report, also one outside the city's outline.
  const pad = 0.06, reach = [fitBox[0], fitBox[1], ...reports.map((r) => [r.lng, r.lat])], lngs = reach.map((p) => p[0]), lats = reach.map((p) => p[1]);
  const maxBounds = scope.all ? [[33.9, 28.6], [40.2, 33.9]] : [[Math.min(...lngs) - pad, Math.min(...lats) - pad], [Math.max(...lngs) + pad, Math.max(...lats) + pad]];
  const home = scope.all ? D.MUNICIPALITIES[0] : own;
  const STREETS = () => ({ center: home.center, zoom: isPhone() ? 13.6 : 14.4, pitch: 60, bearing: -24 });
  try { if (ML.getRTLTextPluginStatus?.() === 'unavailable') ML.setRTLTextPlugin(new URL('/lib/maplibre/mapbox-gl-rtl-text.min.js', import.meta.url).href, true)?.catch?.(() => {}); } catch { /* labels stay unshaped */ }
  let map;
  try {
    map = new ML.Map({ container: 'live-map', style: style(scope), bounds: fitBox, fitBoundsOptions: { padding: 40 }, maxPitch: 72, antialias: true, maxBounds, attributionControl: { compact: true } });
  } catch (error) { console.warn('Live map:', error); fallback(); return; }
  map.on('error', (e) => { if (/fetch|network|Failed/i.test(String(e?.error?.message))) $('#live-loading').textContent = 'Map tiles need an internet connection.'; });

  // --- 3D trucks: the vehicles and people of the 3D city; cones and a worker appear on site ---------------
  const ORIGIN = ML.MercatorCoordinate.fromLngLat(home.center, 0), UNIT = ORIGIN.meterInMercatorCoordinateUnits();
  const local = (lng, lat) => { const m = ML.MercatorCoordinate.fromLngLat([lng, lat], 0); return [(m.x - ORIGIN.x) / UNIT, (m.y - ORIGIN.y) / UNIT]; };
  const mat = (c, o = {}) => new THREE.MeshStandardMaterial({ color: c, roughness: 0.55, metalness: 0.1, ...o });
  const METRES = 3; // one city unit is three metres
  const mats = carMaterials({ plain: true, light: true });
  function makeVan(c) {
    // Only a real vehicle that works is drawn. A crew without one is two people on foot.
    const g = new THREE.Group(), truck = drives(c) ? vehicleGroup(VEHICLE[c.vehicle] ? c.vehicle : 'patch', c.color, mats, 2) : null;
    let foot = null;
    if (truck) { truck.scale.setScalar(METRES); g.add(truck); }
    else {
      const vest = (i) => ({ look: makeLook(rng(c.id * 7 + i), { female: false, vest: true, hat: true, shirt: '#46698f', pants: '#39454d', shoe: '#6d5140', backpack: false }), z: i ? 0.32 : -0.32, x: i ? -0.2 : 0.15, h: i ? 0.25 : -0.1 });
      const pair = [vest(0), vest(1)]; foot = figureGroup(pair, { detail: 2 }); foot.scale.setScalar(METRES * 1.5); g.add(foot);
      foot.userData.walk = (far) => { pair.forEach((p, i) => { p.phase = (p.phase ?? i * 2) + far * 5; p.pose = poseOf({ mode: 'idle', id: i, stride: far > 0 ? 0.8 : 0, phase: p.phase }, 0); }); foot.userData.update(); };
      foot.userData.walk(0);
    }
    const glow = new THREE.Mesh(new THREE.CircleGeometry(4.4, 28), new THREE.MeshBasicMaterial({ color: c.color, transparent: true, opacity: 0.2, depthWrite: false }));
    glow.rotation.x = -Math.PI / 2; glow.position.y = 0.05; g.add(glow);
    // The work site: cones around the van and a worker in a hi-vis vest
    const site = new THREE.Group(); g.add(site); site.visible = false;
    const coneM = mat('#ff7a1a'), band = mat('#f4f4f4');
    for (const [x, z] of [[4.2, 2.2], [4.2, -2.2], [-4.4, 2.2], [-4.4, -2.2], [0, 2.9]]) {
      const cone = new THREE.Mesh(new THREE.ConeGeometry(0.32, 0.95, 12), coneM); cone.position.set(x, 0.48, z); site.add(cone);
      const b = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.24, 0.14, 12), band); b.position.set(x, 0.55, z); site.add(b);
    }
    const person = { look: makeLook(rng(c.id + 3), { female: false, vest: true, hat: true, shirt: '#46698f', pants: '#39454d', shoe: '#6d5140', backpack: false }) }, worker = figureGroup([person], { detail: 2 });
    worker.scale.setScalar(METRES); worker.position.set(0.6, 0, 3.9); worker.rotation.y = 0.5; site.add(worker);
    const work = (t) => { person.pose = poseOf({ mode: 'worker', id: c.id }, t); worker.userData.update(); }; work(0);
    g.userData = { truck: truck?.userData, foot: foot?.userData, glow, site, work };
    return g;
  }

  // --- Replay: where each crew was at a moment today ---------------------------------------------------
  const replay = { on: false, t: NOW_MIN };
  function replayAt(c, T) {
    const tr = c.trail; if (!tr.length) return { pos: c.pos, heading: 0, working: false };
    let i = tr.findIndex((p) => p[0] >= T); if (i < 0) i = tr.length - 1;
    const p = tr[i], q = tr[Math.max(0, i - 1)];
    const moving = Math.abs(p[1] - q[1]) + Math.abs(p[2] - q[2]) > 1e-6;
    if (moving) c.replayHeading = Math.atan2(p[2] - q[2], (p[1] - q[1]) * Math.cos(p[2] * toRad));
    return { pos: [p[1], p[2]], heading: c.replayHeading ?? 0, working: !moving };
  }

  const state = { layers: { reports: true, crews: true, routes: true, buildings: true, fixed: false, heat: false, replay: false, coverage: false }, days: Pins.FIXED_FIRST, selected: null, report: null, follow: false };
  const vanLayer = {
    id: 'vans', type: 'custom', renderingMode: '3d',
    onAdd(m, gl) {
      this.camera = new THREE.Camera(); this.scene = new THREE.Scene();
      this.scene.add(new THREE.AmbientLight('#cfd8dc', 1.1));
      const sun = new THREE.DirectionalLight('#ffffff', 2.2); sun.position.set(60, 140, 80); this.scene.add(sun);
      for (const c of crews) { c.van = makeVan(c); this.scene.add(c.van); }
      this.swap = (c) => { this.scene.remove(c.van); c.van = makeVan(c); this.scene.add(c.van); };
      this.renderer = new THREE.WebGLRenderer({ canvas: m.getCanvas(), context: gl, antialias: true });
      this.renderer.autoClear = false;
      this.base = new THREE.Matrix4().makeTranslation(ORIGIN.x, ORIGIN.y, ORIGIN.z).scale(new THREE.Vector3(UNIT, -UNIT, UNIT)).multiply(new THREE.Matrix4().makeRotationX(Math.PI / 2));
    },
    render(gl, matrix) {
      const t = performance.now() / 1000, k = Math.min(16, Math.max(1, 2 ** (17.6 - map.getZoom())));
      for (const c of crews) {
        const shown = replay.on ? replayAt(c, replay.t) : { pos: c.pos, heading: c.heading, working: c.phase === 'work' && c.at !== 'depot' && c.doing === 'in_progress' };
        const [x, z] = local(shown.pos[0], shown.pos[1]);
        const v = c.van, u = v.userData;
        v.position.set(x, 0, z); v.rotation.y = shown.heading; v.scale.setScalar(2.6 * k); v.visible = state.layers.crews;
        u.truck?.lights.beacon.color.set(c.phase !== 'idle' ? '#ffb23a' : '#7a5620'); // steady: on while the crew is out
        if (u.x !== undefined && !reduced) { const d = Math.hypot(x - u.x, z - u.z); if (d < 40) { u.truck?.roll(d / v.scale.x / METRES); u.foot?.walk(d / v.scale.x / METRES); } }
        u.x = x; u.z = z;
        u.glow.material.opacity = state.selected === c ? 0.45 : 0.18;
        u.site.visible = shown.working && k < 6;
        if (u.site.visible && !reduced) u.work(t);
        u.truck?.lift?.(shown.working ? 1 : 0);
      }
      this.camera.projectionMatrix = new THREE.Matrix4().fromArray(matrix).multiply(this.base);
      this.renderer.resetState();
      this.renderer.render(this.scene, this.camera);
    },
  };

  // --- Markers and data layers ---------------------------------------------------------------------------
  function reportMarker(r) {
    const el = document.createElement('button');
    el.type = 'button'; el.className = 'rep-pin'; el.hidden = true;     // js/map-group-view.js shows it, or the mark it is under
    el.addEventListener('click', (e) => { e.stopPropagation(); selectReport(r); });
    return { r, el, look: '', marker: new ML.Marker({ element: el, anchor: 'bottom', offset: [0, 4] }).setLngLat([r.lng, r.lat]) };
  }
  // A report this browser has not shown yet lands once, on whichever map shows it first.
  const seenKey = DB.municipalityId ?? 'all';
  const landing = Pins.fresh(seenKey, reports.filter((r) => r.status !== 'fixed').map((r) => r.dbId));
  const reportMarkers = reports.map(reportMarker);
  // Reports in the same place share one mark (js/map-groups.js). Its zoom goes in half steps, so a group does not change on every frame;
  // turning or leaning the map changes nothing. Crews are never in a group.
  const byDbId = () => new Map(reportMarkers.map((m) => [m.r.dbId, m]));
  let markerOf = byDbId(), level = null;
  const levelNow = () => Math.round(map.getZoom() * 2) / 2;
  const together = window.RoadNaGroupView.create({
    host: app, states: Object.keys(Pins.STATES), near: 80,   // the map leans, so what stands behind comes closer together
    where: (p) => Pixels(p.lat, p.lng, levelNow(), 512),
    closest: () => levelNow() >= 18.5,
    openId: () => (state.report ?? reportById.get(state.selected?.to))?.dbId ?? null,
    put(el, id, dx, dy) {
      const spot = document.createElement('div'), r = (key) => markerOf.get(key).r;
      spot.className = 'mgroup-spot'; spot.append(el);
      const up = el.classList.contains('mfan') ? 0 : -36;      // a mark stands as high as the head of a pin
      const marker = new ML.Marker({ element: spot, anchor: 'center', offset: [dx, dy + up] }).setLngLat([r(id).lng, r(id).lat]).addTo(map);
      return { move: (to, x, y) => marker.setLngLat([r(to).lng, r(to).lat]).setOffset([x, y + up]), remove: () => marker.remove() };
    },
    pin(id, shown, dx, dy) { const m = markerOf.get(id); if (!m) return; m.el.hidden = !shown; m.marker.setOffset([dx, 4 + dy]); },
    row: (p) => ({ pin: Pins.html(p), title: p.title, state: Pins.stateText(p), time: Pins.dayTime(p.status === 'fixed' && p.closedAt ? p.closedAt : p.createdAt) }),
    pick: (p) => selectReport(markerOf.get(p.dbId).r),
    zoomIn(list) {
      const box = list.reduce((b, p) => b.extend([p.lng, p.lat]), new ML.LngLatBounds([list[0].lng, list[0].lat], [list[0].lng, list[0].lat]));
      flyTo({ center: box.getCenter(), zoom: Math.min(19, Math.max(map.cameraForBounds(box, { padding: 90 })?.zoom ?? 0, map.getZoom() + 1.5)) }, 1200);
    },
  });
  const showPins = (options) => { markerOf = byDbId(); together.show(state.layers.reports ? reports.filter(onMap).map((r) => ({ ...pinOf(r), id: r.dbId })) : [], options); };
  map.on('zoom', () => { const now = levelNow(); if (now === level) return; level = now; together.again({ zoomed: true }); });
  const crewMarkers = crews.map((c) => {
    const el = document.createElement('button');
    el.type = 'button'; el.className = 'van-tag';
    el.innerHTML = Pins.crewHtml(c.name, drives(c));
    el.addEventListener('click', (e) => { e.stopPropagation(); selectCrew(c); });
    return { c, el, marker: new ML.Marker({ element: el, anchor: 'bottom', offset: [0, -34] }).setLngLat(c.pos) };
  });
  const cityMarkers = scope.all ? D.MUNICIPALITIES.map((m) => {
    const n = crews.filter((c) => c.municipality_id === m.id).length;
    const el = document.createElement('button');
    el.type = 'button'; el.className = `city-dot${n ? ' city-dot--live' : ''}`;
    el.innerHTML = `<span class="city-dot__ring"></span><span class="city-dot__label"><strong>${esc(m.short)}</strong>${n ? `${n} crews` : m.setup ? 'Setting up' : 'No crews'}</span>`;
    el.addEventListener('click', () => flyTo({ center: m.center, zoom: 13.4, pitch: 55, bearing: -15 }));
    return new ML.Marker({ element: el, anchor: 'center' }).setLngLat(m.center);
  }) : [];
  const FC = (features) => ({ type: 'FeatureCollection', features });
  const line = (coords, props = {}) => ({ type: 'Feature', properties: props, geometry: { type: 'LineString', coordinates: coords.length > 1 ? coords : [coords[0], coords[0]] } });
  function planCoords(c) {
    const out = []; let at = c.phase === 'idle' ? c.at : (c.to ?? c.at);
    for (const s of c.plan) { const r = route(c.muni, at, s, c.pos); if (r) out.push(...r.coords); at = s; }
    if (at !== 'depot' && c.phase !== 'idle') { const r = route(c.muni, at, 'depot', c.pos); if (r) out.push(...r.coords); }
    return out.length ? out : [c.pos];
  }
  const nowCoords = (c) => (c.phase === 'drive' && c.leg ? [c.pos, ...c.leg.coords.slice((c.segI ?? 0) + 1)] : [c.pos]);
  const routesData = () => FC(crews.map((c) => line(nowCoords(c), { color: c.color })));
  const activeData = () => { const c = state.selected; return FC(c ? [line(nowCoords(c), { kind: 'now', color: c.color }), line(planCoords(c), { kind: 'later', color: c.color })] : []); };
  const trailUntil = (c, T) => c.trail.filter((p) => p[0] <= T).map((p) => [p[1], p[2]]);
  const coverageData = (T = clock) => FC(crews.map((c) => line(trailUntil(c, T), { color: c.color })));
  const coverageKm = (T = clock) => crews.reduce((s, c) => s + path(trailUntil(c, T)).length, 0) / 1000;
  // The heat layer: every report the map shows; open and urgent ones weigh more.
  const WEIGHT = { critical: 1, high: 0.8, medium: 0.6, low: 0.45 };
  const heatData = () => FC(reports.filter(onMap).map((r) => ({ type: 'Feature', properties: { w: (WEIGHT[r.priority] ?? 0.5) * (r.status === 'fixed' ? 0.5 : 1) }, geometry: { type: 'Point', coordinates: [r.lng, r.lat] } })));

  // The small map in the corner: the same reports, and a press moves this map there (live-mini.js).
  let mini = null;
  map.on('load', () => {
    map.addSource('routes', { type: 'geojson', data: routesData() });
    map.addSource('active', { type: 'geojson', data: activeData() });
    map.addSource('coverage', { type: 'geojson', data: coverageData() });
    map.addSource('heat', { type: 'geojson', data: heatData() });
    const under = 'buildings-osm';
    map.addLayer({ id: 'heat', type: 'heatmap', source: 'heat', maxzoom: 17, layout: { visibility: 'none' },
      paint: { 'heatmap-weight': ['get', 'w'], 'heatmap-intensity': ['interpolate', ['linear'], ['zoom'], 10, 0.8, 16, 2], 'heatmap-radius': ['interpolate', ['linear'], ['zoom'], 10, 24, 16, 96],
        'heatmap-color': ['interpolate', ['linear'], ['heatmap-density'], 0, 'rgba(0,0,0,0)', 0.2, 'rgba(79,212,203,0.4)', 0.5, 'rgba(242,165,65,0.62)', 0.8, 'rgba(255,111,100,0.78)', 1, 'rgba(255,111,100,0.92)'], 'heatmap-opacity': 0.85 } }, 'street-names'); // over the buildings, so it can be seen
    map.addLayer({ id: 'coverage-glow', type: 'line', source: 'coverage', layout: { visibility: 'none', 'line-cap': 'round', 'line-join': 'round' }, paint: { 'line-color': '#9ff3f5', 'line-width': ['interpolate', ['linear'], ['zoom'], 12, 6, 16, 20], 'line-opacity': 0.35, 'line-blur': 6 } }, under);
    map.addLayer({ id: 'coverage', type: 'line', source: 'coverage', layout: { visibility: 'none', 'line-cap': 'round', 'line-join': 'round' }, paint: { 'line-color': ['get', 'color'], 'line-width': ['interpolate', ['linear'], ['zoom'], 12, 1.6, 16, 5], 'line-opacity': 0.95 } }, under);
    map.addLayer({ id: 'routes', type: 'line', source: 'routes', minzoom: 11, layout: { 'line-cap': 'round', 'line-join': 'round' }, paint: { 'line-color': ['get', 'color'], 'line-width': ['interpolate', ['linear'], ['zoom'], 12, 1, 16, 3], 'line-opacity': 0.45 } }, under);
    map.addLayer({ id: 'active-later', type: 'line', source: 'active', filter: ['==', ['get', 'kind'], 'later'], layout: { 'line-cap': 'round', 'line-join': 'round' }, paint: { 'line-color': ['get', 'color'], 'line-width': ['interpolate', ['linear'], ['zoom'], 12, 1.5, 16, 4], 'line-opacity': 0.65, 'line-dasharray': [1, 1.6] } }, under);
    map.addLayer({ id: 'active-glow', type: 'line', source: 'active', filter: ['==', ['get', 'kind'], 'now'], layout: { 'line-cap': 'round', 'line-join': 'round' }, paint: { 'line-color': ['get', 'color'], 'line-width': ['interpolate', ['linear'], ['zoom'], 12, 6, 16, 18], 'line-opacity': 0.3, 'line-blur': 4 } }, under);
    map.addLayer({ id: 'active-now', type: 'line', source: 'active', filter: ['==', ['get', 'kind'], 'now'], layout: { 'line-cap': 'round', 'line-join': 'round' }, paint: { 'line-color': '#ffffff', 'line-width': ['interpolate', ['linear'], ['zoom'], 12, 1.5, 16, 4.5] } }, under);
    map.addLayer(vanLayer);
    reportMarkers.forEach((m) => m.marker.addTo(map));
    crewMarkers.forEach((m) => m.marker.addTo(map));
    cityMarkers.forEach((m) => m.addTo(map));
    app.dataset.state = 'ready'; $('#live-loading').hidden = true;
    renderList(); syncMarkers(); updateHud();
    // After the camera has come down: a new report lands on its own pin, or on the mark it is under.
    if (!reduced && landing.size) setTimeout(() => landing.forEach((id) => { if (!together.land(id)) Pins.land(markerOf.get(id)?.el); }), scope.all ? 400 : 4800);
    if (!scope.all) { if (reduced) map.jumpTo(STREETS()); else setTimeout(() => fly('streets', 4200), 600); }
    requestAnimationFrame(loop);
    mini = smallMap({ map, scope, fitBox, reports: () => (state.layers.reports ? reports.filter(onMap).map(pinOf) : []), follow: () => { state.follow = false; updateFollowBtn(); }, home: () => fly('streets'), reduced });
  });

  // --- Top bar: whose map this is ---------------------------------------------------------------------
  $('#live-scope').textContent = scope.all ? 'all cities' : own.short;
  if (scope.role === 'admin') {
    $('#muni-pick').hidden = false;
    $('#muni-select').innerHTML = `<option value="">All of Jordan</option>${D.MUNICIPALITIES.map((m) => `<option value="${m.key}" ${!scope.all && m.key === own.key ? 'selected' : ''}>${esc(m.short)}</option>`).join('')}`;
    $('#muni-select').addEventListener('change', (e) => {
      const parts = (window.name || '').split(';').filter((p) => p && !p.startsWith('roadna-muni:'));
      if (e.target.value) parts.push(`roadna-muni:${e.target.value}`);
      window.name = parts.join(';'); location.reload();
    });
  }
  $('[data-fly="area"]').textContent = scope.all ? 'Jordan' : 'Municipality';

  // --- Camera -------------------------------------------------------------------------------------------
  const padding = () => (isPhone() ? { top: 170, bottom: 260, left: 20, right: 20 } : { top: 140, bottom: 90, left: 360, right: detail.hidden ? 40 : 430 });
  function flyTo(o, duration = 2200) { const at = { padding: padding(), ...o }; if (reduced) map.jumpTo(at); else map.flyTo({ ...at, duration, essential: true }); }
  function fly(where, duration) {
    document.querySelectorAll('[data-fly]').forEach((b) => b.setAttribute('aria-pressed', String(b.dataset.fly === where)));
    state.follow = false;
    if (where === 'area') map.fitBounds(fitBox, { padding: padding(), pitch: 20, bearing: 0, duration: reduced ? 0 : 1800 });
    else flyTo(STREETS(), duration);
  }
  document.querySelectorAll('[data-fly]').forEach((b) => b.addEventListener('click', () => fly(b.dataset.fly)));
  const farCheck = () => app.classList.toggle('is-far', map.getZoom() < 11);
  map.on('zoom', farCheck); map.on('load', farCheck);
  $('#reset-view').addEventListener('click', () => fly('streets'));
  document.querySelectorAll('[data-zoom]').forEach((b) => b.addEventListener('click', () => map.easeTo({ zoom: map.getZoom() + (b.dataset.zoom === 'in' ? 1 : -1), duration: reduced ? 0 : 400 })));
  $('#rot-l').addEventListener('click', () => map.easeTo({ bearing: map.getBearing() - 45, duration: reduced ? 0 : 600 }));
  $('#rot-r').addEventListener('click', () => map.easeTo({ bearing: map.getBearing() + 45, duration: reduced ? 0 : 600 }));
  $('#tilt').addEventListener('click', (e) => { const flat = map.getPitch() > 10; map.easeTo({ pitch: flat ? 0 : 60, duration: reduced ? 0 : 700 }); e.currentTarget.setAttribute('aria-pressed', String(!flat)); e.currentTarget.textContent = flat ? '2D' : '3D'; });
  map.on('dragstart', () => { state.follow = false; updateFollowBtn(); });

  // --- Layer and insight switches ----------------------------------------------------------------------------
  const vis = (id, v) => { if (map.getLayer(id)) map.setLayoutProperty(id, 'visibility', v ? 'visible' : 'none'); };
  function setLayer(layer, on) {
    state.layers[layer] = on;
    document.querySelectorAll(`[data-layer="${layer}"]`).forEach((b) => b.setAttribute('aria-checked', String(on)));
    if (layer === 'fixed') daysSwitch.box.hidden = !on;
    if (layer === 'fixed') showFixed();
    if (layer === 'buildings') { vis('buildings-osm', on); BUILDINGS.forEach((k) => vis(`buildings-${k}`, on)); }
    if (layer === 'routes') vis('routes', on);
    if (layer === 'heat') vis('heat', on);
    if (layer === 'coverage') {
      for (const id of ['road-minor', 'road-major']) map.setPaintProperty(id, 'line-opacity', on ? 0.28 : 1);
      if (on) map.getSource('coverage').setData(coverageData(replay.on ? replay.t : clock));
    }
    if (layer === 'replay') setReplay(on);
    vis('coverage', state.layers.coverage || replay.on); vis('coverage-glow', state.layers.coverage || replay.on);
    app.classList.toggle(`no-${layer}`, !on); app.classList.toggle(`is-${layer}`, on);
    if (layer === 'reports') { mini?.draw(); showPins(); }
    updateInsight(); map.triggerRepaint();
  }
  document.querySelectorAll('[data-layer]').forEach((b) => b.addEventListener('click', () => setLayer(b.dataset.layer, !state.layers[b.dataset.layer])));
  const daysSwitch = Pins.fixedDays((days) => { state.days = days; showFixed(); updateInsight(); });
  daysSwitch.box.hidden = true;
  daysSwitch.box.classList.add('fixed-days--float');
  document.querySelector('.live-dock').after(daysSwitch.box);
  // The days switch stands above the map credits, however tall they are at this width.
  const credits = app.querySelector('.maplibregl-ctrl-bottom-right');
  if (credits) new ResizeObserver(() => app.style.setProperty('--credit-h', `${credits.offsetHeight}px`)).observe(credits);
  function showFixed() { syncMarkers(); map.getSource('heat')?.setData(heatData()); }
  function updateInsight() {
    const bits = [];
    if (state.layers.heat) bits.push(state.layers.fixed ? `Heat: open reports and the ones fixed in the last ${state.days} days` : 'Heat: open reports');
    if (state.layers.coverage) bits.push(`Coverage: ${coverageKm(replay.on ? replay.t : clock).toFixed(1)} km driven since you opened the map`);
    $('#insight').textContent = bits.join('. '); $('#insight').hidden = !bits.length;
  }

  // Replay: a time slider from the start of the shift to now
  const slider = $('#replay-range');
  let playing = null;
  function setReplay(on) {
    replay.on = on; $('#replay-bar').hidden = !on;
    if (playing) { clearInterval(playing); playing = null; $('#replay-play').textContent = 'Play'; }
    if (on) { slider.min = String(DAY_START); slider.max = String(Math.floor(clock)); replay.t = Math.floor(DAY_START + (clock - DAY_START) * 0.4); slider.value = String(replay.t); paintReplay(); slider.focus(); }
    else if (state.layers.coverage) map.getSource('coverage').setData(coverageData());
  }
  function paintReplay() {
    $('#replay-time').textContent = fmtClock(replay.t);
    slider.setAttribute('aria-valuetext', fmtClock(replay.t)); $('#replay-from').textContent = fmtClock(DAY_START);
    map.getSource('coverage')?.setData(coverageData(replay.t));
    for (const m of crewMarkers) m.marker.setLngLat(replayAt(m.c, replay.t).pos);
    updateInsight();
  }
  slider.addEventListener('input', () => { replay.t = Number(slider.value); paintReplay(); });
  $('#replay-live').addEventListener('click', () => setLayer('replay', false));
  $('#replay-play').addEventListener('click', (e) => {
    if (playing) { clearInterval(playing); playing = null; e.currentTarget.textContent = 'Play'; return; }
    if (replay.t >= Number(slider.max) - 1) replay.t = DAY_START;
    e.currentTarget.textContent = 'Pause';
    playing = setInterval(() => { replay.t = Math.min(Number(slider.max), replay.t + 1.5); slider.value = String(Math.round(replay.t)); paintReplay(); if (replay.t >= Number(slider.max)) { clearInterval(playing); playing = null; $('#replay-play').textContent = 'Play'; } }, 50);
  });

  // --- HUD: escalations and late reports --------------------------------------------------------------------
  const openEsc = () => reports.filter((r) => r.escalation && !r.decided && !fixed.has(r.id));
  // What each button at the top counts, and what it says when there is nothing.
  const NEXT = {
    esc: [openEsc, 'Nothing is escalated', 'Supervisors send jobs here when they need a decision.'],
    late: [() => reports.filter((r) => pinOf(r).late && !Pins.noCrew(r.status)), 'No job is late', 'Every job a crew has is inside its deadline.'],
    long: [() => reports.filter((r) => pinOf(r).late && Pins.noCrew(r.status)), 'No report waits too long', 'Every report without a crew is inside its response time.'],
    check: [() => reports.filter((r) => pinOf(r).status === 'check'), 'Nothing to check', 'No crew has sent work to be checked.'],
    way: [() => crews.filter((c) => goOf(c) === 'way'), 'No crew is on the way', ''],
    job: [() => crews.filter((c) => goOf(c) === 'job'), 'No crew is on a job', ''],
    free: [() => crews.filter((c) => goOf(c) === 'free'), 'No crew is free', ''],
  };
  const nextButtons = [...document.querySelectorAll('[data-next]')];
  function updateHud() {
    for (const b of nextButtons) {
      const n = NEXT[b.dataset.next][0]().length;
      window.RoadNa.roll($('strong', b), n); b.classList.toggle('is-clear', !n);
    }
  }
  // Each press goes to the next one of that kind.
  nextButtons.forEach((b) => b.addEventListener('click', () => {
    const [find, title, text] = NEXT[b.dataset.next], list = find();
    const next = list[(list.indexOf(state.report ?? state.selected) + 1) % list.length];
    if (!next) note(title, text, 'good'); else if (crews.includes(next)) selectCrew(next); else selectReport(next);
  }));

  // --- Crew list --------------------------------------------------------------------------------------------
  function renderList() {
    const onRoad = crews.filter((c) => c.phase === 'drive').length;
    $('#list-sum').textContent = `${crews.length} ${crews.length === 1 ? 'crew' : 'crews'}, ${onRoad} on the road`;
    const list = $('#crew-list');
    if (!crews.length) { list.innerHTML = `<li class="crew-empty">No crews are live for ${esc(own.short)} yet.</li>`; return; }
    if (!list.querySelector('.crew-row')) {
      list.replaceChildren(...crews.map((c) => {
        const li = document.createElement('li'), b = document.createElement('button');
        b.type = 'button'; b.className = 'crew-row'; b.dataset.crew = c.id;
        b.innerHTML = `<span class="crew-row__mark">${icon(drives(c) ? 'pin-truck' : 'groups', 20)}</span><span class="crew-row__main"><strong>${esc(c.name)}</strong><span class="crew-row__status"></span></span>`;
        b.addEventListener('click', () => selectCrew(c));
        li.append(b); return li;
      }));
    }
    for (const c of crews) {
      const b = list.querySelector(`[data-crew="${c.id}"]`);
      b.querySelector('.crew-row__status').textContent = `${statusText(c)}${c.phase !== 'idle' && c.to && c.to !== 'depot' ? `, ${placeOf(c.to)}` : ''}`;
      b.classList.toggle('is-selected', state.selected === c); b.dataset.go = goOf(c);
    }
  }

  // --- Details ---------------------------------------------------------------------------------------------------
  const stat = (label, value, noteText = '') => `<div class="d-stat"><span>${esc(label)}</span><strong>${esc(value)}</strong>${noteText ? `<small>${esc(noteText)}</small>` : ''}</div>`;
  let lastFocus = null;
  function showDetail({ eyebrow, title, iconHtml, body, foot }) {
    if (detail.hidden) lastFocus = document.activeElement;
    $('#detail-eyebrow').textContent = eyebrow; $('#detail-title').textContent = title;
    $('#detail-icon').innerHTML = iconHtml; $('#detail-body').innerHTML = body; $('#detail-foot').innerHTML = foot;
    detail.hidden = false; app.classList.add('has-detail');
  }
  function closeDetail() {
    detail.hidden = true; app.classList.remove('has-detail');
    state.selected = null; state.report = null; state.follow = false;
    pinMenu.show(null);
    map.getSource('active')?.setData(activeData()); syncMarkers(); renderList();
    (lastFocus && document.contains(lastFocus) ? lastFocus : $('#crew-list button'))?.focus({ preventScroll: true });
  }
  $('#detail-close').addEventListener('click', closeDetail);

  const busy = (c) => Boolean(c.emergency) || ['on_way', 'arrived', 'in_progress'].includes(c.doing);
  function crewBody(c) {
    const dest = c.to && c.to !== 'depot' && c.phase !== 'idle' ? reportById.get(c.to) : null;
    const cur = c.phase !== 'idle' && c.to ? `<li class="stop is-now"><span class="stop__dot"></span><span><strong>${c.to === 'depot' ? 'Back to the depot' : esc(dest?.title)}</strong><small>${c.to === 'depot' ? 'Depot' : `${esc(dest?.id)}, ${esc(dest?.place)}`}, ${c.phase === 'drive' ? 'on the way' : 'here now'}</small></span></li>` : '';
    // The order of the jobs is the crew's queue on its task list; the map shows it, the crew works through it.
    const planned = c.plan.map((s) => {
      const r = reportById.get(s);
      return `<li class="stop"><span class="stop__dot"></span><span><strong>${esc(r?.title ?? s)}</strong><small>${esc(r?.id ?? '')}, ${esc(r?.place ?? '')}</small></span></li>`;
    }).join('');
    const done = c.done.map((s) => `<li class="stop is-done"><span class="stop__dot"></span><span><strong>${esc(reportById.get(s)?.title ?? s)}</strong><small>Fixed today, ${esc(reportById.get(s)?.place ?? '')}</small></span></li>`).join('');
    const back = c.phase !== 'idle' && c.to !== 'depot' ? '<li class="stop"><span class="stop__dot"></span><span><strong>Back to the depot</strong><small>When the route is done</small></span></li>' : '';
    return `<div><p class="live-status" data-go="${goOf(c)}">${esc(statusText(c))}</p><p class="d-muted">${drives(c) ? 'The place of the vehicle is drawn.' : 'This crew has no working vehicle, so it is shown on foot. Its place is drawn.'} There is no GPS yet.</p></div>
      <div class="d-stats">${stat('Going to', c.phase === 'idle' ? 'Waiting at the depot' : placeOf(c.to), dest ? dest.id : '')}${stat('Status', c.phase === 'drive' ? 'On the way' : c.phase === 'work' ? (c.doing === 'arrived' ? 'Arrived' : 'Working') : c.plan.length ? 'Not left yet' : 'Free')}${stat('Jobs waiting', String(c.plan.length))}</div>
      ${dest ? `<section class="d-card"><p class="d-card__eyebrow">Destination</p><p class="d-card__title">${esc(dest.title)}</p><p class="d-muted">${esc(dest.id)}, ${esc(dest.place)}</p><div class="d-actions"><button class="btn btn--outline btn--sm" type="button" data-show-report="${esc(dest.id)}">${icon('pin', 16)}Show the report</button></div></section>` : ''}
      <section class="d-section"><div class="d-section__head"><h3 class="d-h">Jobs in order</h3>${canAssign && !busy(c) ? '<button class="btn btn--outline btn--sm" type="button" data-add-stop>+ Give a job</button>' : ''}</div><ol class="stops">${done}${cur}${planned}${back}</ol></section>
      <section class="d-section"><h3 class="d-h">Team</h3><dl class="d-dl"><div><dt>Leader</dt><dd>${esc(c.leader)}</dd></div><div><dt>Members</dt><dd>${c.members.map(esc).join(', ') || 'None yet'}</dd></div><div><dt>Supervisor</dt><dd>${esc(c.supervisor)}</dd></div><div><dt>Vehicle</dt><dd>${c.plate ? `${esc(VEHICLE[c.vehicle] ?? 'Crew van')}, ${esc(c.plate)}` : 'No vehicle yet'}</dd></div><div><dt>City</dt><dd>${esc(c.muni.short)}</dd></div></dl></section>`;
  }
  const followBtn = () => `<button class="btn btn--primary btn--sm" type="button" id="follow-btn" aria-pressed="${state.follow}">${icon('follow', 16)}<span>${state.follow ? 'Following' : 'Follow'}</span></button><a class="btn btn--outline btn--sm" href="/admin/ops-map">Operations map ${icon('next', 16)}</a>`;
  function updateFollowBtn() { const b = $('#follow-btn'); if (b) { b.setAttribute('aria-pressed', String(state.follow)); b.querySelector('span').textContent = state.follow ? 'Following' : 'Follow'; } }
  function selectCrew(c, o = {}) {
    state.selected = c; state.report = null; state.follow = o.follow ?? true;
    pinMenu.show(null);
    showDetail({ eyebrow: c.dept, title: c.name, iconHtml: `<span class="crew-badge">${icon(drives(c) ? 'pin-truck' : 'groups', 22)}</span>`, body: crewBody(c), foot: followBtn() });
    map.getSource('active')?.setData(activeData()); syncMarkers(); renderList();
    flyTo({ center: replay.on ? replayAt(c, replay.t).pos : c.pos, zoom: Math.max(map.getZoom(), 16), pitch: 62, bearing: map.getBearing() }, 1600);
    $('#detail-title').focus({ preventScroll: true });
  }
  // Only a report no crew has yet can be sent; moving a job between crews is not part of the flow.
  const canSend = (r) => canAssign && ['waiting', 'review'].includes(r.status) && !crews.some((x) => x.plan.includes(r.id) || x.to === r.id);
  // The crews of the report's department, free ones first: the server gives a job only to a free one.
  const whoCanGo = (r) => crews.filter((c) => c.municipality_id === r.municipality_id && c.dept === r.dept).sort((a, b) => busy(a) - busy(b));
  const pickedFor = (r) => { const free = whoCanGo(r).filter((c) => !busy(c)); return free.find((c) => c.id === state.pick) ?? free[0] ?? null; };
  function whoBody(r) {
    const list = whoCanGo(r), picked = pickedFor(r);
    if (!list.length) return `<section class="d-section"><h3 class="d-h">Who can go</h3><p class="d-lede">${esc(muniOf(r.municipality_id).short)} has no crew for ${esc(r.dept)} yet.</p></section>`;
    return `<section class="d-section"><h3 class="d-h">Who can go</h3>${list.map((c) => `<button type="button" class="who" data-pick="${c.id}" data-go="${goOf(c)}" aria-pressed="${c === picked}" ${busy(c) ? 'disabled' : ''}><span class="crew-row__mark">${icon(drives(c) ? 'pin-truck' : 'groups', 20)}</span><span><strong>${esc(c.name)}</strong><small>${esc(statusText(c))}</small>${c.vehicleNote ? `<small class="who__note">${esc(c.vehicleNote)}</small>` : ''}</span></button>`).join('')}${picked ? '' : '<p class="d-muted">Every crew of this department is busy now.</p>'}</section>`;
  }
  function reportBody(r) {
    const st = reportState(r), c = crewFor(r), pin = pinOf(r);
    const crewLine = c ? (st === 'enroute' ? `${c.name} is on the way` : st === 'working' ? `${c.name} is on the job now` : `${c.name} has this job and has not left yet`) : st === 'fixed' ? 'The work is done' : st === 'check' ? 'The crew sent its work to be checked' : 'No crew yet';
    const escCard = r.escalation && !r.decided ? `<section class="d-card d-card--alert"><p class="d-card__eyebrow">Escalated to the manager ${span(r.escalation.minutes)} ago, ${esc(r.escalation.order)}</p><p class="d-card__title">“${esc(r.escalation.quote)}”</p><p class="d-muted">${esc(r.escalation.by)}</p>${canDecide ? `<div class="d-actions"><button class="btn btn--primary btn--sm" type="button" data-decide="${esc(r.id)}">Decide</button></div>` : ''}</section>`
      : r.decided ? `<section class="d-card d-card--done"><p class="d-card__eyebrow">Decided</p><p class="d-card__title">${esc(r.decided.choice)}</p><p class="d-muted">“${esc(r.decided.note)}”</p></section>` : '';
    return `<p class="d-tags"><span class="d-tag" data-state="${pin.status}">${esc(STATE_TEXT[st])}${Pins.lateText(pin)}</span><span class="d-tag">${esc(r.priority[0].toUpperCase() + r.priority.slice(1))} priority</span></p>
      ${escCard}
      ${r.photo && r.status === 'review' ? `<p class="d-lede">${esc([r.photo.asked, r.photo.new].filter(Boolean).join('. '))}</p>` : ''}
      <div class="d-stats">${stat('Place', r.place)}${stat('Department', r.dept)}${r.waitMin ? stat('Waiting', span(r.waitMin)) : ''}</div>
      ${canSend(r) ? whoBody(r) : `<section class="d-card"><p class="d-card__eyebrow">Crew</p><p class="d-card__title">${esc(crewLine)}</p>${c ? `<div class="d-actions"><button class="btn btn--outline btn--sm" type="button" data-show-crew="${c.id}">Show ${esc(c.short)}</button></div>` : ''}</section>`}`;
  }
  // Where a report opens for this person; the reviewer has no page for work that is on the road.
  function reportLink(r) {
    const status = pinOf(r).status;
    if (status === 'review' || status === 'waiting') return ['Open the report', `/admin/review-assign?q=${encodeURIComponent(r.id)}`];
    if (status === 'fixed') return ['Open the archive', '/admin/archive'];
    if (canAssign) return null;
    return status === 'check' ? ['Open check work', '/admin/check-work'] : ['Open deadlines', '/admin/sla-orders'];
  }
  function reportFoot(r) {
    const link = reportLink(r), picked = canSend(r) ? pickedFor(r) : null;
    return `${link ? `<a class="btn btn--outline btn--sm" href="${link[1]}">${link[0]}</a>` : ''}${picked ? `<button class="btn btn--primary btn--sm" type="button" data-send-to="${picked.id}">Send ${esc(picked.short)}</button>` : ''}`;
  }
  function selectReport(r) {
    // A fixed report opened from a list comes onto the map.
    if (!onMap(r)) { state.days = 30; daysSwitch.show(30); setLayer('fixed', true); }
    state.report = r; state.selected = null; state.follow = false;
    state.pick = null;
    showDetail({ eyebrow: r.id, title: r.title, iconHtml: `<svg class="icon ri${r.status === "fixed" ? " is-fixed" : ""}" width="28" height="28" aria-hidden="true" focusable="false"><use href="#${esc(r.icon)}"/></svg>`, body: reportBody(r), foot: reportFoot(r) });
    pinMenu.show(r);
    map.getSource('active')?.setData(activeData()); syncMarkers(); renderList();
    // On a phone the pin stands to the right, so the menu beside it has room.
    flyTo({ center: [r.lng, r.lat], zoom: Math.max(map.getZoom(), 16), pitch: 58, ...(isPhone() && pinMenu.open ? { padding: { top: 200, bottom: Math.round(innerHeight * .42) + 64, left: 212, right: 12 } } : {}) }, 1400);
    $('#detail-title').focus({ preventScroll: true });
  }
  // --- The menu around the open report's pin: what this person may do with it -------------------------------
  // The server decides again on every press; the menu only offers what it would accept.
  const WORDS = JSON.parse($('#live-words').textContent);
  function actionsFor(r) {
    const status = pinOf(r).status, list = [];
    if (canSend(r)) list.push(pickedFor(r) ? { key: 'send', name: 'Send a crew', icon: 'truck', now: true } : { key: 'send', name: 'No crew is free', icon: 'truck', off: true });
    if (canAssign && status === 'review') list.push(r.photo && !r.photo.canAsk ? { key: 'photo', name: r.photo.asked, icon: 'photo-camera', off: true } : { key: 'photo', name: 'Ask for a photo', icon: 'photo-camera' });
    if (canAssign && ['review', 'waiting'].includes(status)) list.push({ key: 'same', name: 'Same as another', icon: 'copy' });
    if (canDecide && status === 'progress' && r.jobId && r.dueAt) list.push({ key: 'more', name: 'More time', icon: 'schedule' });
    return list;
  }
  const pinMenu = (() => {
    const box = document.createElement('div'), GAP = 54;
    box.className = 'pin-menu'; box.setAttribute('role', 'group');
    let marker = null, drawn = '';
    // The pills stand in a shallow arc left of the pin; each has a thin line to it.
    const draw = (r, list) => {
      const top = -((list.length - 1) * GAP) / 2, half = Math.max(1, (list.length - 1) / 2);
      const spots = list.map((_, i) => ({ y: top + i * GAP, x: list.length === 1 ? 56 : 58 - 14 * Math.abs((i - (list.length - 1) / 2) / half) }));
      box.setAttribute('aria-label', `What you can do with ${r.id}`);
      box.innerHTML = `<svg class="pin-menu__lines" width="70" height="${list.length * GAP}" viewBox="-70 ${-(list.length * GAP) / 2} 70 ${list.length * GAP}" aria-hidden="true" focusable="false">${spots.map((s) => `<path d="M${-s.x} ${s.y}C${-s.x + 16} ${s.y} ${-36} ${s.y * .25} -22 ${s.y * .12}"/>`).join('')}</svg>${list.map((a, i) => `<button type="button" class="pin-menu__act${a.now ? ' is-now' : ''}" data-act="${a.key}"${a.off ? ' disabled' : ''}>${icon(a.icon, 19)}<span>${esc(a.name)}</span></button>`).join('')}`;
      box.querySelectorAll('.pin-menu__act').forEach((b, i) => { b.style.setProperty('--x', `${spots[i].x}px`); b.style.setProperty('--y', `${spots[i].y}px`); b.style.setProperty('--i', i); });
    };
    box.addEventListener('click', (e) => {
      e.stopPropagation();
      const act = e.target.closest('[data-act]')?.dataset.act, r = state.report;
      if (act && r) ({ send: chooseCrew, photo: askPhoto, same: sameAs, more: moreTime })[act](r);
    });
    return {
      get open() { return Boolean(marker); },
      show(r) {
        const list = r ? actionsFor(r) : [];
        app.classList.toggle('has-pin-menu', list.length > 0);
        if (!list.length) { marker?.remove(); marker = null; drawn = ''; return; }
        const key = `${r.id}|${list.map((a) => a.key + a.name)}`;
        if (key === drawn) return;                          // nothing new: the refresh does not touch it
        const same = drawn.startsWith(`${r.id}|`), held = same && box.contains(document.activeElement) ? document.activeElement.dataset.act : null;
        box.classList.toggle('is-new', !same);              // it opens once, a later change is not an entrance
        drawn = key;
        draw(r, list);
        if (!marker) marker = new ML.Marker({ element: box, anchor: 'center', offset: [0, -36] }).setLngLat([r.lng, r.lat]).addTo(map);
        else marker.setLngLat([r.lng, r.lat]);
        if (held) (box.querySelector(`[data-act="${held}"]:not(:disabled)`) ?? $('#detail-title')).focus({ preventScroll: true });
      },
    };
  })();
  // "Send a crew" leads to the crews in the panel, where one is picked and sent.
  function chooseCrew() {
    const first = $('#detail-body .who[aria-pressed="true"]') ?? $('#detail-body .who:not(:disabled)') ?? $('#detail-title');
    first.scrollIntoView({ block: 'center', behavior: reduced ? 'instant' : 'smooth' });
    first.focus({ preventScroll: true });
  }
  function askPhoto(r) {
    openModal({
      eyebrow: r.id, title: 'Ask for a photo', submit: 'Send to the resident',
      body: opts('reason', 'What is wrong with the photo?', WORDS.photo.map((x) => opt('reason', x.key, x.name)).join('') + opt('reason', '', 'No reason', '', { checked: true })) + '<p class="m-note">The resident reads the reason in the message. The report stays in the queue.</p>',
      async onSubmit(data, fail) {
        const result = await window.RoadNa.post('/admin/review-assign/ask-photo', { id: r.dbId, reason: data.get('reason') ?? '' }, { quiet: true });
        if (!result.ok) return fail(result.error || 'The question was not sent. Try again.');
        r.photo = { asked: result.message, canAsk: false, new: null };
        note('Photo asked', `${r.id}, ${r.place}`, 'good');
        redraw();
      },
    });
  }
  // The same problem, reported twice: the open reports near it, the nearest first.
  const NEAR_M = 300;
  function sameAs(r) {
    const near = reports.filter((x) => x !== r && x.municipality_id === r.municipality_id && pinOf(x).status !== 'fixed')
      .map((x) => ({ x, far: meters([r.lng, r.lat], [x.lng, x.lat]) })).filter((n) => n.far <= NEAR_M).sort((a, b) => a.far - b.far).slice(0, 8);
    if (!near.length) { openModal({ eyebrow: r.id, title: 'Same as another', body: `<p class="m-note">There is no other open report within ${NEAR_M} m.</p>`, submit: 'Close', onSubmit: () => {} }); return; }
    openModal({
      eyebrow: r.id, title: 'Same as another', submit: 'Merge into it',
      body: opts('into', 'Which report is the same problem?', near.map(({ x, far }) => opt('into', x.id, x.title, `${x.id}, ${far < 5 ? 'same place' : `${Math.round(far / 5) * 5} m away`}, ${STATE_TEXT[reportState(x)].toLowerCase()}`)).join(''))
        + '<p class="m-note">This report closes, and its resident follows the other one from now on.</p>',
      async onSubmit(data, fail) {
        const into = reportById.get(data.get('into')); if (!into) return fail('Choose a report.', 'into');
        const result = await window.RoadNa.post('/admin/review-assign/merge', { id: r.dbId, intoId: into.dbId }, { quiet: true });
        if (!result.ok) return fail(result.error || 'The reports were not merged. Try again.');
        note(`${r.id} merged`, `It is the same as ${into.id}.`, 'good');
        await refreshLive();                                // the merged report leaves the map
        if (reportById.has(into.id)) { returnTo = null; selectReport(into); }
      },
    });
  }
  function moreTime(r) {
    const base = Math.max(Date.parse(`${String(r.dueAt).replace(/Z$/, '')}Z`), Date.now()), at = (h) => new Date(base + h * 3600e3);
    const said = (d) => new Intl.DateTimeFormat('en-GB', { timeZone: 'Asia/Amman', day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit', hour12: true }).format(d);
    openModal({
      eyebrow: r.id, title: 'More time', submit: 'Give more time',
      body: `<p class="m-note">${r.late ? 'Was due' : 'Due'} <strong>${said(Date.parse(`${String(r.dueAt).replace(/Z$/, '')}Z`))}</strong></p>`
        + opts('hours', 'How much?', [[4, '4 more hours'], [24, '1 more day'], [48, '2 more days']].map(([h, label], i) => opt('hours', h, label, `until ${said(at(h))}`, { checked: i === 0 })).join(''))
        + `<div class="field"><label class="field__label" for="m-why">Why?</label><select class="select" id="m-why" name="why">${WORDS.more.map((x) => `<option value="${esc(x.key)}">${esc(x.name)}</option>`).join('')}</select></div>`
        + '<label class="opt"><input type="checkbox" name="tell" checked><span>Tell the residents who follow this report</span></label>',
      async onSubmit(data, fail) {
        const due = at(Number(data.get('hours')));
        const result = await window.RoadNa.post('/admin/sla-orders/extend', { orderId: r.jobId, newDueAt: due.toISOString().slice(0, 19), reason: data.get('why'), residentsTold: data.get('tell') === 'on' }, { quiet: true });
        if (!result.ok) return fail(result.error || 'The deadline was not moved. Try again.');
        r.dueAt = due.toISOString().slice(0, 19); r.late = false;
        note('More time given', `${r.id}, until ${said(due)}`, 'good');
        redraw();
      },
    });
  }
  function redraw() {
    if (state.selected) { $('#detail-body').innerHTML = crewBody(state.selected); map.getSource('active')?.setData(activeData()); }
    else if (state.report) { $('#detail-body').innerHTML = reportBody(state.report); $('#detail-foot').innerHTML = reportFoot(state.report); pinMenu.show(state.report); }
    map.getSource('routes')?.setData(routesData()); syncMarkers(); renderList(); updateHud();
  }
  detail.addEventListener('click', async (e) => {
    const b = e.target.closest('button'); if (!b) return;
    const c = state.selected;
    if (b.id === 'follow-btn') { state.follow = !state.follow; updateFollowBtn(); if (state.follow && c) flyTo({ center: c.pos, zoom: Math.max(map.getZoom(), 16) }, 900); }
    else if (b.dataset.showReport) { const r = reportById.get(b.dataset.showReport); if (r) selectReport(r); }
    else if (b.dataset.showCrew) { const x = crewById.get(Number(b.dataset.showCrew)); if (x) selectCrew(x); }
    else if (b.dataset.pick) { state.pick = Number(b.dataset.pick); redraw(); $(`[data-pick="${state.pick}"]`)?.focus(); }
    else if (b.dataset.sendTo) { const r = state.report, x = crewById.get(Number(b.dataset.sendTo)); if (r && x && (await assign(r, x)).ok) selectCrew(x); }
    else if (b.dataset.decide) decide(reportById.get(b.dataset.decide));
    else if (b.hasAttribute('data-add-stop') && c) addStop(c);
  });

  // Gives a report to a crew on the server (the same call as Review and assign). The crew sees it on its task list;
  // its van leaves only when the crew presses "On my way".
  // The popup says what went wrong itself (quiet); the list of crews has no place for it, so there the bottom message does.
  async function assign(r, c, quiet = false) {
    const result = await window.RoadNa.post('/admin/review-assign/assign', { id: r.dbId, teamId: c.id }, { quiet });
    if (!result.ok) return result;
    r.status = 'progress'; r.late = false; c.plan.push(r.id);   // its deadline starts now
    note(`${r.id} given to ${c.name}`, `${r.place}. It is on the crew’s task list now.`, 'good');
    return result;
  }

  // --- Glass popup: give a crew a job, decide an escalation -----------------------------------------------
  const modal = $('#live-modal'), mform = $('#modal-form');
  let handler = null, returnTo = null;
  function openModal({ eyebrow, title, body, submit, onSubmit }) {
    if (!modal.open) returnTo = document.activeElement;
    $('#modal-eyebrow').textContent = eyebrow; $('#modal-title').textContent = title; $('#modal-body').innerHTML = body;
    $('#modal-error').textContent = ''; $('#modal-submit').textContent = submit; handler = onSubmit;
    if (!modal.open) modal.showModal();
    ($('#modal-body').querySelector('input:checked:not([disabled])') || $('#modal-body').querySelector('input:not([disabled]), textarea') || $('#modal-submit')).focus();
  }
  const closeModal = () => { if (modal.open) modal.close(); };
  modal.addEventListener('close', () => { handler = null; if (returnTo && document.contains(returnTo)) returnTo.focus({ preventScroll: true }); });
  modal.querySelectorAll('[data-modal-close]').forEach((b) => b.addEventListener('click', closeModal));
  modal.addEventListener('click', (e) => { if (e.target === modal) closeModal(); });
  const clearErr = () => { $('#modal-error').textContent = ''; mform.querySelectorAll('[aria-invalid]').forEach((x) => x.removeAttribute('aria-invalid')); };
  mform.addEventListener('change', clearErr); mform.addEventListener('input', clearErr);
  mform.addEventListener('submit', async (e) => {
    e.preventDefault(); if (!handler) { closeModal(); return; }
    const data = new FormData(mform), submit = $('#modal-submit');
    const fail = (msg, field) => { $('#modal-error').textContent = msg; if (field) { $(`#modal-body [name="${field}"]`)?.closest('.opts, .field')?.setAttribute('aria-invalid', 'true'); $(`#modal-body [name="${field}"]:not([disabled])`)?.focus(); } return 'fail'; };
    submit.disabled = true; // one press sends once
    try { if (await handler(data, fail) !== 'fail') closeModal(); } finally { submit.disabled = false; }
  });
  const opt = (nm, value, label, sub, o = {}) => `<label class="opt"><input type="radio" name="${nm}" value="${esc(value)}" ${o.checked ? 'checked' : ''} ${o.disabled ? 'disabled' : ''}><span>${esc(label)}${sub ? `<small>${esc(sub)}</small>` : ''}</span>${o.badge ? `<em>${esc(o.badge)}</em>` : ''}</label>`;
  const opts = (nm, legend, items) => `<fieldset class="opts" aria-describedby="modal-error"><legend>${esc(legend)}</legend>${items}</fieldset>`;
  function addStop(c) {
    const pool = reports.filter((r) => r.municipality_id === c.municipality_id && r.dept === c.dept && ['waiting', 'review'].includes(r.status) && !crews.some((x) => x.plan.includes(r.id)));
    if (!pool.length) { openModal({ eyebrow: 'Give a job', title: 'Nothing waiting for this crew', body: `<p class="m-note">There are no waiting ${esc(c.dept)} reports in ${esc(c.muni.short)}.</p>`, submit: 'Close', onSubmit: () => {} }); return; }
    openModal({
      eyebrow: 'Give a job', title: `Give ${c.name} a job`, submit: 'Give the job',
      body: opts('report', `Waiting ${c.dept} reports`, pool.map((r, i) => opt('report', r.id, r.title, `${r.id}, ${r.place}${r.waitMin ? `, waiting ${span(r.waitMin)}` : ''}`, { checked: i === 0, badge: r.escalation && !r.decided ? 'Escalated' : '' })).join(''))
        + `${c.vehicleNote ? `<p class="m-note m-note--short">${esc(c.vehicleNote)}</p>` : ''}<p class="m-note">The crew sees it on its task list.</p>`,
      async onSubmit(data, fail) {
        const r = reportById.get(data.get('report')); if (!r) return fail('Choose a report.', 'report');
        const result = await assign(r, c, true);
        if (!result.ok) return fail(result.error || 'The job was not given. Try again.');
        redraw();
      },
    });
  }
  function decide(r) {
    const e = r.escalation;
    openModal({
      eyebrow: `Escalation, ${e.order}`, title: r.title, submit: 'Send decision',
      body: `<p class="m-note">“${esc(e.quote)}”<br><strong>${esc(e.by)}</strong></p>`
        + opts('choice', 'Your decision', opt('choice', 'send_crew', 'Send another crew', 'A second crew joins the job') + opt('choice', 'move_crew', 'Move a crew here', 'The supervisor moves one of their crews') + opt('choice', 'overtime', 'Approve overtime', 'The crew on site stays until it is done') + opt('choice', 'call_help', 'Call in outside help', 'For example the water authority with a jetter tanker') + opt('choice', 'extend', 'Extend the deadline', '24 more hours'))
        + '<div class="field"><label class="field__label" for="m-note">Message to the supervisor</label><textarea class="textarea" id="m-note" name="note" rows="3" placeholder="Send Crew 3 straight after lunch and keep me posted."></textarea></div>',
      async onSubmit(data, fail) {
        const ch = data.get('choice'), msg = String(data.get('note') || '').trim();
        if (!ch) return fail('Choose what happens next.', 'choice');
        if (msg.length < 5) return fail('Write a short message for the supervisor.', 'note');
        // "Extend" moves the job's deadline 24 hours on (sent as UTC without a zone, as the server stores it).
        const newDueAt = ch === 'extend' ? new Date(Math.max(Date.parse(`${String(e.dueAt).replace(/Z$/, '')}Z`), Date.now()) + 24 * 3600e3).toISOString().slice(0, 19) : undefined;
        const result = await window.RoadNa.post('/admin/dashboard/decide', { id: e.id, choice: ch, message: msg, newDueAt }, { quiet: true });
        if (!result.ok) return fail(result.error || 'The decision was not saved.');
        const LABEL = { send_crew: 'Send another crew', move_crew: 'Move a crew here', overtime: 'Approve overtime', call_help: 'Call in outside help', extend: 'Extend the deadline by 24 hours' };
        r.decided = { choice: LABEL[ch], note: msg }; note('Decision sent', `${e.by}: ${LABEL[ch]}`, 'good');
        redraw();
      },
    });
  }

  // --- Feed ------------------------------------------------------------------------------------------------------
  function note(title, detailText, tone) {
    const feed = $('#live-feed'), li = document.createElement('li');
    li.className = `feed-item${tone ? ` feed-item--${tone}` : ''}`;
    li.innerHTML = `<strong>${esc(title)}</strong>${detailText ? `<span>${esc(detailText)}</span>` : ''}`;
    feed.prepend(li);
    while (feed.children.length > 3) feed.lastElementChild.remove();
    setTimeout(() => li.classList.add('is-old'), 7000);
  }

  function syncMarkers() {
    mini?.draw();
    for (const m of reportMarkers) {
      const pin = pinOf(m.r), look = `${pin.status}${pin.late}`;
      if (look !== m.look) { m.look = look; m.el.innerHTML = Pins.html(pin, { stem: true }); }
      m.el.classList.toggle('is-selected', state.report === m.r || (!!state.selected && state.selected.to === m.r.id));
      m.el.setAttribute('aria-label', `${m.r.id}, ${m.r.title}, ${m.r.place}. ${STATE_TEXT[reportState(m.r)]}${Pins.lateText(pin)}${m.r.escalation && !m.r.decided ? '. Escalated to the manager' : ''}`);
    }
    showPins();
    for (const m of crewMarkers) {
      m.el.classList.toggle('is-selected', state.selected === m.c);
      m.el.dataset.go = goOf(m.c);
      m.el.setAttribute('aria-label', `${m.c.name}. ${statusText(m.c)}`);
    }
  }
  // A crew's label keeps clear of the other labels and of the report pins, so both can be read: over its job's pin,
  // not under it. Where the pins are too close together for a free place, the label is drawn over them.
  function stackLabels() {
    const placed = [], pins = state.layers.reports ? [...reportMarkers.filter((m) => !m.el.hidden).map((m) => m.r), ...together.groups.map((g) => markerOf.get(g.at)?.r).filter(Boolean)].map((r) => map.project([r.lng, r.lat])) : [];
    for (const m of crewMarkers) {
      const at = map.project(m.marker.getLngLat()), half = (m.el.offsetWidth || 90) / 2;
      const nearby = pins.filter((p) => Math.abs(p.x - at.x) < half + 26 && Math.abs(p.y - at.y) < 230);
      const place = (blocks) => {
        for (let up = 34; up <= 190; up += 4) {
          const y = at.y - up;
          // A pin's head and its mark stand 62 px above the street; the label is 34 px high.
          if (!blocks.some((p) => y + 21 > p.y - 64 && y - 21 < p.y) && !placed.some((p) => Math.abs(p.x - at.x) < p.half + half + 4 && Math.abs(p.y - y) < 38)) return up;
        }
        return 0;
      };
      const up = place(nearby) || place(nearby.filter((p) => Math.hypot(p.x - at.x, p.y - at.y) < 30)) || 34;
      m.el.classList.toggle('is-over', !nearby.every((p) => at.y - up + 21 <= p.y - 64 || at.y - up - 21 >= p.y));
      if (up !== m.up) { m.up = up; m.marker.setOffset([0, -up]); }
      placed.push({ x: at.x, y: at.y - up, half });
    }
  }
  document.addEventListener('keydown', (e) => {
    if (e.key !== 'Escape' || modal.open) return;
    if (replay.on) { setLayer('replay', false); return; }
    if (!detail.hidden) closeDetail();
  });

  // --- Keeping up with the teams: ask the server again and redraw what changed -------------------------
  async function refreshLive() {
    let data;
    try {
      const res = await fetch(`/admin/city/live${location.search}`, { headers: { Accept: 'application/json' } });
      if (!res.ok) return;
      data = fromServer(CITIES, await res.json());
    } catch { return; } // the next poll tries again
    let changed = false;
    for (const row of data.REPORTS) {
      if (!ids.has(row.municipality_id)) continue;
      const r = reportById.get(row.id);
      if (r) { changed ||= r.status !== row.status || r.late !== row.late || !!r.escalation !== !!row.escalation || r.photo?.asked !== row.photo?.asked || r.photo?.new !== row.photo?.new || r.dueAt !== row.dueAt; Object.assign(r, { photo: row.photo, jobId: row.jobId, dueAt: row.dueAt, status: row.status, priority: row.priority, late: row.late, escalation: row.escalation, closedAt: row.closedAt }); }
      else {
        changed = true;
        const fresh = { ...row, waitMin: 0, decided: null };
        reports.push(fresh); reportById.set(fresh.id, fresh);
        const m = reportMarker(fresh); reportMarkers.push(m); m.marker.addTo(map); syncMarkers();
        if (!reduced && !together.land(fresh.dbId)) Pins.land(m.el);
        Pins.fresh(seenKey, [fresh.dbId]);
        note(`New report: ${fresh.title}`, `${fresh.id}, ${fresh.place}`, 'warn');
      }
      if (row.status === 'fixed') fixed.add(row.id); else fixed.delete(row.id);
    }
    // A report the server no longer lists (rejected, merged, withdrawn) leaves the map.
    const listed = new Set(data.REPORTS.map((row) => row.id));
    for (const m of [...reportMarkers]) {
      if (listed.has(m.r.id)) continue;
      changed = true;
      m.marker.remove(); reportMarkers.splice(reportMarkers.indexOf(m), 1);
      reports.splice(reports.indexOf(m.r), 1); reportById.delete(m.r.id); fixed.delete(m.r.id);
      if (state.report === m.r) closeDetail();
    }
    for (const row of data.CREWS) {
      const c = crewById.get(row.id); if (!c) continue;
      if (c.plate !== row.plate || c.vehicleNote !== row.vehicleNote) { changed = true; c.plate = row.plate; c.vehicle = row.vehicle; c.vehicleNote = row.vehicleNote; if (c.van) vanLayer.swap(c); const tag = crewMarkers.find((m) => m.c === c); if (tag) tag.el.innerHTML = Pins.crewHtml(c.name, drives(c)); }
      const before = `${c.doing}:${c.serverPlan}`, now = `${row.doing}:${row.plan}`;
      if (before === now) continue;
      changed = true;
      c.doing = row.doing; c.emergency = row.emergency; c.serverPlan = String(row.plan); c.plan = [...row.plan]; c.hold = true;
      if (row.plan.length) { c.phase = 'idle'; c.leg = null; place(c); }
      else if (c.at !== 'depot') startLeg(c, 'depot');
      else { c.phase = 'idle'; c.leg = null; c.pos = c.muni.depot; }
      note(`${c.name}: ${statusText(c)}`, row.plan[0] ?? '', '');
    }
    if (!changed) return;
    map.getSource('heat')?.setData(heatData());
    redraw();
  }
  setInterval(() => { if (!document.hidden && !modal.open && app.dataset.state === 'ready') refreshLive(); }, 10000);

  // --- Loop ----------------------------------------------------------------------------------------------------
  // The panels are redrawn on a timer: only touch the page when something really changed, or a click that lands
  // between two redraws is lost.
  const repaint = (el, html) => { const next = document.createElement('template'); next.innerHTML = html; if (next.innerHTML !== el.innerHTML) el.innerHTML = html; };
  let last = performance.now(), slow = 0;
  function loop(now) {
    const dt = Math.min(0.1, (now - last) / 1000); last = now;
    step(dt);
    if (!replay.on) for (const m of crewMarkers) m.marker.setLngLat(m.c.pos);
    if (state.follow && state.selected && !replay.on) map.jumpTo({ center: state.selected.pos });
    slow += dt;
    if (slow > 0.5) {
      slow = 0;
      $('#live-clock').textContent = fmtClock(clock);
      renderList(); syncMarkers(); stackLabels(); updateHud();
      map.getSource('routes')?.setData(routesData());
      if (state.layers.coverage && !replay.on) { map.getSource('coverage')?.setData(coverageData()); updateInsight(); }
      if (replay.on) slider.max = String(Math.floor(clock));
      if (state.selected) {
        map.getSource('active')?.setData(activeData());
        if (!modal.open && (!detail.contains(document.activeElement) || document.activeElement === $('#detail-title') || document.activeElement?.id === 'follow-btn')) repaint($('#detail-body'), crewBody(state.selected));
        state.selected.ping = 0;
      } else if (state.report && !modal.open && (!detail.contains(document.activeElement) || document.activeElement === $('#detail-title'))) { repaint($('#detail-body'), reportBody(state.report)); repaint($('#detail-foot'), reportFoot(state.report)); }
      if (state.report && !modal.open) pinMenu.show(state.report);
    }
    map.triggerRepaint();
    requestAnimationFrame(loop);
  }

  // A crew found by the top-bar search arrives as ?crew=. After the map's own load work, so the crew is drawn first.
  const wanted = crewById.get(Number(new URLSearchParams(location.search).get('crew')));
  if (wanted) map.once('load', () => selectCrew(wanted));

  window.RoadNaLive = { map, crews, reports, scope, selectCrew, selectReport, closeDetail, fly, setLayer, addStop, decide, step, replay, reportState };
}

if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
