// Live map (manager): a dark 3D map of Jordan with black buildings and 3D crew vans on real roads.
// Each municipality sees only its own crews and reports (municipality_id) inside its own boundary.
// The manager can send a crew, change a crew's stops and decide escalations. Heat, Replay and Coverage
// are switches. Positions are simulated from stored routes (shared/live-routes.js); ASP.NET will send GPS.
// Map data © OpenStreetMap contributors, tiles by OpenFreeMap, buildings © Microsoft (ODbL).
import * as THREE from '../../../shared/cityworld/three.js';

const $ = (s, root = document) => root.querySelector(s);
const esc = (s) => String(s ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const icon = (id, size = 18) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#i-${id}"/></svg>`;
const app = $('#live'), detail = $('#live-detail');
const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
const isPhone = () => window.innerWidth < 720;
const KIND_COLOR = { roads: '#e0862f', lighting: '#d6a72a', sanitation: '#3f9a6d', parks: '#5aa86f', drainage: '#4f86c0' };
const KIND_CODE = { roads: 'R', lighting: 'L', sanitation: 'S', parks: 'P', drainage: 'D' };
const VEHICLE = { patch: 'Asphalt patch truck', bucket: 'Bucket truck', compactor: 'Compactor truck', jetter: 'Jetter tanker' };
const BUILDINGS = ['irbid', 'amman', 'zarqa']; // municipalities with stored building footprints
const SPEED = 8; // simulated seconds per real second
const DAY_START = 6 * 60 + 30, NOW_MIN = 10 * 60 + 40; // the shift began 06:30; the map opens at 10:40
const toRad = Math.PI / 180;
const fmtClock = (m) => `${String(Math.floor(m / 60) % 24).padStart(2, '0')}:${String(Math.floor(m % 60)).padStart(2, '0')}`;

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
const ringHas = (ring, [x, y]) => { let inside = false; for (let i = 0, j = ring.length - 1; i < ring.length; j = i++) { const [xi, yi] = ring[i], [xj, yj] = ring[j]; if ((yi > y) !== (yj > y) && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inside = !inside; } return inside; };
const inBoundary = (mp, pt) => mp.coordinates.some((poly) => ringHas(poly[0], pt) && !poly.slice(1).some((h) => ringHas(h, pt)));
const bboxOf = (mp) => { const pts = mp.coordinates.flatMap((poly) => poly[0]); return [[Math.min(...pts.map((p) => p[0])), Math.min(...pts.map((p) => p[1]))], [Math.max(...pts.map((p) => p[0])), Math.max(...pts.map((p) => p[1]))]]; };
function rng(seed) { return () => { seed |= 0; seed = (seed + 0x6d2b79f5) | 0; let t = Math.imul(seed ^ (seed >>> 15), 1 | seed); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }

// --- Who is looking: a municipality sees its own data only ---------------------------------------------
function scopeFor(D) {
  const role = window.RoadNaAccess?.role || 'manager';
  const acting = (window.name || '').match(/(?:^|;)roadna-muni:([a-z]+)/)?.[1];
  if (role === 'admin') {
    const m = D.MUNICIPALITIES.find((x) => x.key === acting);
    return { role, all: !m, munis: m ? [m] : D.MUNICIPALITIES };
  }
  // Managers and other staff belong to one municipality. In the preview every staff account is Greater Irbid's.
  return { role, all: false, munis: [D.MUNICIPALITIES.find((x) => x.key === 'irbid')] };
}

// --- The dark style: grey ground, lighter roads, black extruded buildings ------------------------------
// English where OSM has it, Arabic otherwise (shaped by the right-to-left text plugin, stored locally).
const name = ['coalesce', ['get', 'name:en'], ['get', 'name']];
function style(scope) {
  const area = { type: 'MultiPolygon', coordinates: scope.munis.flatMap((m) => m.boundary.coordinates) };
  const world = [[-180, -85], [180, -85], [180, 85], [-180, 85], [-180, -85]];
  const mask = { type: 'Feature', properties: {}, geometry: { type: 'Polygon', coordinates: [world, ...area.coordinates.map((p) => p[0])] } };
  const withBuildings = scope.munis.filter((m) => BUILDINGS.includes(m.key));
  const sources = {
    omt: { type: 'vector', url: 'https://tiles.openfreemap.org/planet', attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors · <a href="https://openfreemap.org">OpenFreeMap</a>' },
    mask: { type: 'geojson', data: mask },
    bounds: { type: 'geojson', data: { type: 'FeatureCollection', features: scope.munis.map((m) => ({ type: 'Feature', properties: { name: m.short, id: m.id }, geometry: m.boundary })) } },
  };
  // OpenStreetMap has few buildings mapped in these cities, so footprints come from Microsoft's open dataset (ODbL),
  // stored per municipality: a municipality loads only its own.
  for (const m of withBuildings) sources[`b-${m.key}`] = { type: 'geojson', data: `../../../shared/buildings/${m.key}.geojson`, maxzoom: 15, tolerance: 0.5, buffer: 16, attribution: m.key === 'irbid' ? 'Buildings © <a href="https://overturemaps.org">Overture Maps</a> (OpenStreetMap, Microsoft; ODbL)' : 'Buildings © <a href="https://github.com/microsoft/GlobalMLBuildingFootprints">Microsoft</a> (ODbL)' };
  // OpenStreetMap's own buildings only where there is no footprint file, so no building is drawn twice.
  const others = scope.munis.filter((m) => !BUILDINGS.includes(m.key));
  const osmFilter = others.length ? ['within', { type: 'MultiPolygon', coordinates: others.flatMap((m) => m.boundary.coordinates) }] : ['==', ['zoom'], -1];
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
  const D = window.RoadNaLiveData, ROUTES = window.RoadNaLiveRoutes, ML = window.maplibregl;
  if (!D || !ROUTES || !ML) { fallback('The map files did not load. The 2D operations map shows the same crews.'); return; }
  if (!webglAvailable()) { fallback(); return; }

  const scope = scopeFor(D), ids = new Set(scope.munis.map((m) => m.id));
  const muniOf = (id) => D.MUNICIPALITIES.find((m) => m.id === id);
  // Only rows whose municipality_id is this municipality, and only points inside its boundary.
  const reports = D.REPORTS.filter((r) => ids.has(r.municipality_id) && inBoundary(muniOf(r.municipality_id).boundary, [r.lng, r.lat])).map((r, i) => ({ ...r, waitMin: r.status === 'waiting' || r.status === 'progress' ? (r.escalation ? r.escalation.minutes + 40 : 60 + ((i * 53) % 90)) : 0, decided: null }));
  const reportById = new Map(reports.map((r) => [r.id, r]));

  // --- Routing on the stored road network --------------------------------------------------------------
  const pointOf = (muni, id) => { if (id === 'depot') return muni.depot; const r = reportById.get(id) || D.REPORTS.find((x) => x.id === id); return [r.lng, r.lat]; };
  function route(muni, a, b) {
    if (!a || !b || a === b) return null;
    const R = ROUTES[muni.key] || {};
    const f = R[`${a}>${b}`]; if (f) return f;
    const r = R[`${b}>${a}`]; if (r) return { dist: r.dist, dur: r.dur, coords: [...r.coords].reverse() };
    const A = pointOf(muni, a), B = pointOf(muni, b), d = meters(A, B);
    return { dist: d, dur: d / 8, coords: [A, B] };
  }

  // --- Crews: plans the manager can change ------------------------------------------------------------
  const crews = D.CREWS.filter((c) => ids.has(c.municipality_id)).map((c) => {
    const muni = muniOf(c.municipality_id), n = c.name.match(/\d+/)?.[0] ?? '1';
    return { ...c, muni, code: `${KIND_CODE[c.kind]}-${n}`, color: KIND_COLOR[c.kind], at: 'depot', from: 'depot', to: null, leg: null, d: 0, phase: 'idle', wait: 0, pos: muni.depot, heading: 0, speedMs: 0, ping: 0, plan: [...c.plan], done: [], trail: [], legSpeed: 7, segI: 0 };
  });
  const crewById = new Map(crews.map((c) => [c.id, c]));
  function startLeg(c, to) {
    const r = route(c.muni, c.at, to);
    c.from = c.at; c.to = to; c.leg = path(r ? r.coords : [c.pos, c.pos]); c.d = 0; c.phase = 'drive'; c.legSpeed = r ? Math.max(5.5, r.dist / Math.max(1, r.dur)) : 7;
  }
  // Send a crew somewhere new from wherever it is: back to the last stop or on to the next, whichever is shorter.
  function divert(c, to) {
    if (c.phase !== 'drive') { if (c.phase === 'work' && c.at !== 'depot' && c.at !== to) c.plan.unshift(c.at); startLeg(c, to); return; }
    const viaFrom = route(c.muni, c.from, to), viaTo = route(c.muni, c.to, to);
    const costFrom = c.d + (viaFrom?.dist ?? 0), costTo = (c.leg.length - c.d) + (c.to === to ? 0 : viaTo?.dist ?? Infinity);
    const at = along(c.leg, c.d);
    const coords = costFrom <= costTo
      ? [c.pos, ...c.leg.coords.slice(0, at.i + 1).reverse(), ...(viaFrom?.coords.slice(1) ?? [])]
      : [c.pos, ...c.leg.coords.slice(at.i + 1), ...(c.to === to ? [] : viaTo?.coords.slice(1) ?? [])];
    if (c.to && c.to !== to && c.to !== 'depot') c.plan.unshift(c.to);
    c.to = to; c.leg = path(coords); c.d = 0; c.phase = 'drive';
  }
  const workTime = (c) => (c.to === 'depot' ? 90 : 240 + (c.id * 53 + c.done.length * 71) % 240); // 4 to 8 simulated minutes on site
  let simT = 0;
  function advance(c, sdt, live) {
    if (c.phase === 'drive') {
      const v = c.legSpeed * (0.85 + 0.15 * Math.sin(simT / 30 + c.id));
      c.speedMs = v; c.d += v * sdt;
      if (c.d >= c.leg.length) {
        c.d = c.leg.length; c.at = c.to; c.speedMs = 0;
        if (c.to === 'depot' && !c.plan.length) { c.phase = 'idle'; if (live) note(`${c.name} is back at the depot`, 'Free for the next job', 'good'); }
        else { c.phase = 'work'; c.wait = workTime(c); if (live && c.to !== 'depot') note(`${c.code} arrived`, `${reportById.get(c.to)?.title ?? 'On site'} · ${reportById.get(c.to)?.place ?? ''}`, ''); }
      }
    } else if (c.phase === 'work') {
      c.wait -= sdt;
      if (c.wait <= 0) {
        if (live && reportById.has(c.at)) { c.done.push(c.at); fixed.add(c.at); note(`${c.at} fixed`, `${c.name} · ${reportById.get(c.at).place}`, 'good'); }
        const next = c.plan.shift() ?? 'depot';
        if (next === c.at) c.phase = 'idle'; else startLeg(c, next);
      }
    } else if (c.phase === 'idle' && c.plan.length) startLeg(c, c.plan.shift());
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

  // The morning already happened: run it quickly so Replay and Coverage have today's tracks.
  const fixed = new Set(reports.filter((r) => r.status === 'fixed').map((r) => r.id));
  let clock = DAY_START;
  (function morning() {
    for (const c of crews) {
      const pool = reports.filter((r) => r.municipality_id === c.municipality_id && r.status !== 'fixed' && !c.plan.includes(r.id)).map((r) => r.id);
      c.livePlan = c.plan;
      c.plan = pool.length ? [pool[(c.id * 3) % pool.length], pool[(c.id * 5 + 1) % pool.length]].filter((v, i, a) => a.indexOf(v) === i) : [];
    }
    const stepS = 5, total = (NOW_MIN - DAY_START) * 60;
    for (let t = 0; t < total; t += stepS) {
      simT = t;
      for (const c of crews) { advance(c, stepS, false); if (t % 20 === 0) c.trail.push([DAY_START + t / 60, c.pos[0], c.pos[1]]); }
    }
    clock = NOW_MIN;
    for (const c of crews) {
      c.plan = c.livePlan; delete c.livePlan;
      if (c.phase === 'work') c.wait = Math.min(c.wait, 90);
      else if (c.phase === 'drive' && c.plan.length) divert(c, c.plan.shift());
      else if (c.phase === 'idle' && c.plan.length) startLeg(c, c.plan.shift());
      // Spread the crews out, as a real morning would have them: one already working, the others at different
      // points of their drive, so the map never shows every crew doing the same thing at once.
      if (c.phase === 'drive' && c.from === 'depot' && c.d < 1) {
        const slot = c.id % 3;
        if (slot === 0 && c.to !== 'depot') { c.d = c.leg.length; c.at = c.to; c.phase = 'work'; c.wait = 120 + (c.id * 37) % 180; }
        else c.d = c.leg.length * (slot === 1 ? 0.55 : 0.12 + (c.id % 4) * 0.05);
      }
      if (c.leg) { const at = along(c.leg, c.d); c.pos = at.p; c.segI = at.i; }
    }
  })();

  function step(dt) {
    const sdt = dt * SPEED;
    simT += sdt; clock = (clock + sdt / 60) % 1440;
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
    if (r.status === 'progress') return 'waiting';
    return r.status;
  }
  const STATE_TEXT = { review: 'To review', waiting: 'Waiting for a crew', queued: 'Next on a crew’s route', enroute: 'Crew on the way', working: 'Crew working on it', check: 'Done, waiting for the check', fixed: 'Fixed' };
  const TONE = { review: 'review', waiting: 'waiting', queued: 'queued', enroute: 'progress', working: 'progress', check: 'check', fixed: 'fixed' };
  const crewFor = (r) => crews.find((c) => c.to === r.id || (c.at === r.id && c.phase === 'work')) || crews.find((c) => c.plan.includes(r.id));
  const remaining = (c) => (c.phase === 'drive' && c.leg ? Math.max(0, c.leg.length - c.d) : 0);
  const etaMin = (c) => (c.phase === 'drive' ? Math.max(1, Math.round(remaining(c) / c.legSpeed / SPEED * SPEED / 60)) : 0);
  const statusText = (c) => c.phase === 'drive' ? (c.to === 'depot' ? 'Driving back to the depot' : 'On the way') : c.phase === 'work' ? (c.at === 'depot' ? 'At the depot, loading up' : 'On site, working') : 'Free at the depot';
  const placeOf = (id) => (id === 'depot' ? 'Depot' : reportById.get(id)?.place ?? id);

  // --- Map --------------------------------------------------------------------------------------------
  const own = scope.munis[0], fitBox = scope.all ? [[34.9, 29.2], [39.3, 33.4]] : bboxOf(own.boundary);
  const pad = 0.06, maxBounds = scope.all ? [[33.9, 28.6], [40.2, 33.9]] : [[fitBox[0][0] - pad, fitBox[0][1] - pad], [fitBox[1][0] + pad, fitBox[1][1] + pad]];
  const home = scope.all ? D.MUNICIPALITIES[0] : own;
  const STREETS = () => ({ center: home.center, zoom: isPhone() ? 13.6 : 14.4, pitch: 60, bearing: -24 });
  try { if (ML.getRTLTextPluginStatus?.() === 'unavailable') ML.setRTLTextPlugin(new URL('../../../shared/vendor/maplibre/mapbox-gl-rtl-text.min.js', import.meta.url).href, true)?.catch?.(() => {}); } catch { /* labels stay unshaped */ }
  let map;
  try {
    map = new ML.Map({ container: 'live-map', style: style(scope), bounds: fitBox, fitBoundsOptions: { padding: 40 }, maxPitch: 72, antialias: true, maxBounds, attributionControl: { compact: true } });
  } catch (error) { console.warn('Live map:', error); fallback(); return; }
  map.on('error', (e) => { if (/fetch|network|Failed/i.test(String(e?.error?.message))) $('#live-loading').textContent = 'Map tiles need an internet connection.'; });

  // --- 3D vans: each vehicle has its own shape; cones and a worker appear on site ------------------------
  const ORIGIN = ML.MercatorCoordinate.fromLngLat(home.center, 0), UNIT = ORIGIN.meterInMercatorCoordinateUnits();
  const local = (lng, lat) => { const m = ML.MercatorCoordinate.fromLngLat([lng, lat], 0); return [(m.x - ORIGIN.x) / UNIT, (m.y - ORIGIN.y) / UNIT]; };
  const mat = (c, o = {}) => new THREE.MeshStandardMaterial({ color: c, roughness: 0.55, metalness: 0.1, ...o });
  function makeVan(c) {
    const g = new THREE.Group(), body = new THREE.Group(); g.add(body);
    const box = (w, h, d, m, x, y, z, parent = body) => { const b = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), m); b.position.set(x, y, z); parent.add(b); return b; };
    const cyl = (r, len, m, x, y, z, axis = 'x', parent = body) => { const b = new THREE.Mesh(new THREE.CylinderGeometry(r, r, len, 18), m); if (axis === 'x') b.rotation.z = Math.PI / 2; if (axis === 'z') b.rotation.x = Math.PI / 2; b.position.set(x, y, z); parent.add(b); return b; };
    const white = mat('#eef1f0'), dark = mat('#1d2226'), tint = mat(c.color), glass = mat('#1f2f38', { metalness: 0.6, roughness: 0.2 });
    box(6.2, 0.45, 2.3, dark, -0.2, 0.7, 0);
    box(1.8, 1.8, 2.3, white, 2.0, 1.8, 0); box(0.08, 0.8, 1.9, glass, 2.92, 2.1, 0);
    let boom = null;
    if (c.vehicle === 'patch') {            // asphalt patch truck: a hopper on a dark bed
      box(3.9, 0.9, 2.3, dark, -1.2, 1.4, 0);
      const hop = new THREE.Mesh(new THREE.CylinderGeometry(1.25, 0.7, 1.4, 4, 1), tint); hop.rotation.y = Math.PI / 4; hop.position.set(-1.3, 2.55, 0); body.add(hop);
      box(3.95, 0.16, 2.35, mat('#f2a33a'), -1.2, 1.9, 0);
    } else if (c.vehicle === 'bucket') {    // bucket truck: a boom arm with a basket, raised on site
      box(3.9, 0.5, 2.3, tint, -1.2, 1.2, 0);
      boom = new THREE.Group(); boom.position.set(-2.4, 1.6, 0); body.add(boom);
      cyl(0.35, 0.6, dark, 0, 0.3, 0, 'y', boom);
      const arm = box(4.6, 0.28, 0.28, white, 2.2, 0.6, 0, boom); arm.rotation.z = 0.12;
      box(0.9, 0.8, 0.9, tint, 4.5, 1.1, 0, boom);
    } else if (c.vehicle === 'compactor') { // compactor: a rounded refuse body
      box(3.9, 2.2, 2.3, tint, -1.2, 2.0, 0);
      cyl(1.15, 3.9, tint, -1.2, 3.05, 0, 'x');
      box(0.6, 2.0, 2.2, mat('#2b3a33'), -3.25, 1.9, 0);
    } else {                                 // jetter: a tank and a hose reel
      cyl(1.05, 3.9, tint, -1.2, 2.05, 0, 'x');
      cyl(0.55, 0.5, mat('#cfd6d8'), 0.65, 2.2, 0, 'z');
      box(3.9, 0.3, 2.3, dark, -1.2, 1.05, 0);
    }
    box(2.0, 0.12, 2.32, mat(c.color), 2.0, 1.12, 0);
    const beacon = box(0.5, 0.22, 1.2, mat('#ffb020', { emissive: '#ff9a00', emissiveIntensity: 1.2 }), 2.0, 2.82, 0);
    for (const [x, z] of [[2.0, 1.12], [2.0, -1.12], [-1.6, 1.12], [-1.6, -1.12], [-2.7, 1.12], [-2.7, -1.12]]) cyl(0.48, 0.34, mat('#0b0c0d'), x, 0.48, z, 'z');
    const head = mat('#fff6d8', { emissive: '#ffe9a8', emissiveIntensity: 1.4 });
    box(0.06, 0.25, 0.5, head, 2.94, 1.1, 0.75); box(0.06, 0.25, 0.5, head, 2.94, 1.1, -0.75);
    const glow = new THREE.Mesh(new THREE.CircleGeometry(4.4, 28), new THREE.MeshBasicMaterial({ color: c.color, transparent: true, opacity: 0.2, depthWrite: false }));
    glow.rotation.x = -Math.PI / 2; glow.position.y = 0.05; g.add(glow);
    // The work site: cones around the van and a worker in a hi-vis vest
    const site = new THREE.Group(); g.add(site); site.visible = false;
    const coneM = mat('#ff7a1a'), band = mat('#f4f4f4');
    for (const [x, z] of [[4.2, 2.2], [4.2, -2.2], [-4.4, 2.2], [-4.4, -2.2], [0, 2.9]]) {
      const cone = new THREE.Mesh(new THREE.ConeGeometry(0.32, 0.95, 12), coneM); cone.position.set(x, 0.48, z); site.add(cone);
      const b = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.24, 0.14, 12), band); b.position.set(x, 0.55, z); site.add(b);
    }
    const worker = new THREE.Group(); worker.position.set(1.0, 0, 3.4); site.add(worker);
    const vest = new THREE.Mesh(new THREE.CylinderGeometry(0.32, 0.36, 1.0, 12), mat('#ff8a1f', { emissive: '#7a3300', emissiveIntensity: 0.25 })); vest.position.y = 1.2; worker.add(vest);
    const legs = new THREE.Mesh(new THREE.CylinderGeometry(0.28, 0.24, 0.8, 10), mat('#2c3e50')); legs.position.y = 0.4; worker.add(legs);
    const headM = new THREE.Mesh(new THREE.SphereGeometry(0.24, 14, 10), mat('#c68e62')); headM.position.y = 1.92; worker.add(headM);
    const hat = new THREE.Mesh(new THREE.SphereGeometry(0.27, 14, 8, 0, Math.PI * 2, 0, Math.PI / 2), mat('#ffd21f')); hat.position.y = 1.98; worker.add(hat);
    const arm = new THREE.Mesh(new THREE.BoxGeometry(0.14, 0.7, 0.14), mat('#ff8a1f')); arm.position.set(0.42, 1.25, 0); worker.add(arm);
    g.userData = { beacon, glow, site, worker, arm, boom };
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

  const state = { layers: { reports: true, crews: true, routes: true, buildings: true, heat: false, replay: false, coverage: false }, selected: null, report: null, follow: false };
  const vanLayer = {
    id: 'vans', type: 'custom', renderingMode: '3d',
    onAdd(m, gl) {
      this.camera = new THREE.Camera(); this.scene = new THREE.Scene();
      this.scene.add(new THREE.AmbientLight('#cfd8dc', 1.1));
      const sun = new THREE.DirectionalLight('#ffffff', 2.2); sun.position.set(60, 140, 80); this.scene.add(sun);
      for (const c of crews) { c.van = makeVan(c); this.scene.add(c.van); }
      this.renderer = new THREE.WebGLRenderer({ canvas: m.getCanvas(), context: gl, antialias: true });
      this.renderer.autoClear = false;
      this.base = new THREE.Matrix4().makeTranslation(ORIGIN.x, ORIGIN.y, ORIGIN.z).scale(new THREE.Vector3(UNIT, -UNIT, UNIT)).multiply(new THREE.Matrix4().makeRotationX(Math.PI / 2));
    },
    render(gl, matrix) {
      const t = performance.now() / 1000, k = Math.min(16, Math.max(1, 2 ** (17.6 - map.getZoom())));
      for (const c of crews) {
        const shown = replay.on ? replayAt(c, replay.t) : { pos: c.pos, heading: c.heading, working: c.phase === 'work' && c.at !== 'depot' };
        const [x, z] = local(shown.pos[0], shown.pos[1]);
        const v = c.van, u = v.userData;
        v.position.set(x, 0, z); v.rotation.y = shown.heading; v.scale.setScalar(2.6 * k); v.visible = state.layers.crews;
        u.beacon.material.emissiveIntensity = c.phase !== 'idle' ? (Math.sin(t * 7 + c.id) > 0 ? 1.8 : 0.15) : 0.1;
        u.glow.material.opacity = state.selected === c ? 0.45 : 0.18;
        u.site.visible = shown.working && k < 6;
        if (u.site.visible && !reduced) { u.worker.rotation.y = Math.sin(t * 0.8 + c.id) * 0.6; u.arm.rotation.z = Math.sin(t * 4 + c.id) * 0.7; }
        if (u.boom) u.boom.rotation.z = shown.working ? 0.55 : 0;
      }
      this.camera.projectionMatrix = new THREE.Matrix4().fromArray(matrix).multiply(this.base);
      this.renderer.resetState();
      this.renderer.render(this.scene, this.camera);
    },
  };

  // --- Markers and data layers ---------------------------------------------------------------------------
  const reportMarkers = reports.map((r) => {
    const el = document.createElement('button');
    el.type = 'button'; el.className = 'rep-pin';
    el.innerHTML = '<span class="rep-pin__dot"></span><span class="rep-pin__flag" aria-hidden="true">!</span>';
    el.addEventListener('click', (e) => { e.stopPropagation(); selectReport(r); });
    return { r, el, marker: new ML.Marker({ element: el, anchor: 'center' }).setLngLat([r.lng, r.lat]) };
  });
  const crewMarkers = crews.map((c) => {
    const el = document.createElement('button');
    el.type = 'button'; el.className = 'van-tag'; el.dataset.kind = c.kind;
    el.innerHTML = `<strong>${esc(c.code)}</strong><span></span>`;
    el.setAttribute('aria-label', `${c.name}. Show details`);
    el.addEventListener('click', (e) => { e.stopPropagation(); selectCrew(c); });
    return { c, el, marker: new ML.Marker({ element: el, anchor: 'bottom', offset: [0, -34] }).setLngLat(c.pos) };
  });
  const cityMarkers = scope.all ? D.MUNICIPALITIES.map((m) => {
    const n = crews.filter((c) => c.municipality_id === m.id).length;
    const el = document.createElement('button');
    el.type = 'button'; el.className = `city-dot${n ? ' city-dot--live' : ''}`;
    el.innerHTML = `<span class="city-dot__ring"></span><span class="city-dot__label"><strong>${esc(m.short)}</strong>${n ? `${n} crews live` : m.setup ? 'Setting up' : 'No crews live'} · ID ${m.id}</span>`;
    el.addEventListener('click', () => flyTo({ center: m.center, zoom: 13.4, pitch: 55, bearing: -15 }));
    return new ML.Marker({ element: el, anchor: 'center' }).setLngLat(m.center);
  }) : [];
  const FC = (features) => ({ type: 'FeatureCollection', features });
  const line = (coords, props = {}) => ({ type: 'Feature', properties: props, geometry: { type: 'LineString', coordinates: coords.length > 1 ? coords : [coords[0], coords[0]] } });
  function planCoords(c) {
    const out = []; let at = c.phase === 'idle' ? c.at : (c.to ?? c.at);
    for (const s of c.plan) { const r = route(c.muni, at, s); if (r) out.push(...r.coords); at = s; }
    if (at !== 'depot' && c.phase !== 'idle') { const r = route(c.muni, at, 'depot'); if (r) out.push(...r.coords); }
    return out.length ? out : [c.pos];
  }
  const nowCoords = (c) => (c.phase === 'drive' && c.leg ? [c.pos, ...c.leg.coords.slice((c.segI ?? 0) + 1)] : [c.pos]);
  const routesData = () => FC(crews.map((c) => line(nowCoords(c), { color: c.color })));
  const activeData = () => { const c = state.selected; return FC(c ? [line(nowCoords(c), { kind: 'now', color: c.color }), line(planCoords(c), { kind: 'later', color: c.color })] : []); };
  const trailUntil = (c, T) => c.trail.filter((p) => p[0] <= T).map((p) => [p[1], p[2]]);
  const coverageData = (T = clock) => FC(crews.map((c) => line(trailUntil(c, T), { color: c.color })));
  const coverageKm = (T = clock) => crews.reduce((s, c) => s + path(trailUntil(c, T)).length, 0) / 1000;
  // Fourteen days of reports for the heat layer: sample points around today's reports, inside the boundary.
  function heatData() {
    const R = rng(20261106), pts = [];
    for (const m of scope.munis) {
      const mine = reports.filter((r) => r.municipality_id === m.id); if (!mine.length) continue;
      for (let i = 0; i < 180; i++) {
        const base = mine[Math.floor(R() * mine.length)], spread = 0.003 + R() * 0.01, a = R() * Math.PI * 2, d = spread * Math.sqrt(R());
        const p = [base.lng + Math.cos(a) * d, base.lat + Math.sin(a) * d * 0.85];
        if (inBoundary(m.boundary, p)) pts.push({ type: 'Feature', properties: { w: 0.4 + R() * 0.6 }, geometry: { type: 'Point', coordinates: p } });
      }
    }
    return FC(pts);
  }

  map.on('load', () => {
    map.addSource('routes', { type: 'geojson', data: routesData() });
    map.addSource('active', { type: 'geojson', data: activeData() });
    map.addSource('coverage', { type: 'geojson', data: coverageData() });
    map.addSource('heat', { type: 'geojson', data: heatData() });
    const under = 'buildings-osm';
    map.addLayer({ id: 'heat', type: 'heatmap', source: 'heat', maxzoom: 17, layout: { visibility: 'none' },
      paint: { 'heatmap-weight': ['get', 'w'], 'heatmap-intensity': ['interpolate', ['linear'], ['zoom'], 10, 0.8, 16, 2], 'heatmap-radius': ['interpolate', ['linear'], ['zoom'], 10, 14, 16, 46],
        'heatmap-color': ['interpolate', ['linear'], ['heatmap-density'], 0, 'rgba(0,0,0,0)', 0.2, 'rgba(60,196,201,0.35)', 0.45, 'rgba(240,168,60,0.6)', 0.75, 'rgba(229,72,77,0.75)', 1, 'rgba(255,220,200,0.9)'], 'heatmap-opacity': 0.85 } }, under);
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
    if (!scope.all) { if (reduced) map.jumpTo(STREETS()); else setTimeout(() => fly('streets', 4200), 600); }
    requestAnimationFrame(loop);
  });

  // --- Top bar: whose map this is ---------------------------------------------------------------------
  $('#live-scope').textContent = scope.all ? 'All municipalities' : own.name;
  $('#live-scope-id').textContent = scope.all ? `${D.MUNICIPALITIES.length} municipalities` : `Municipality ID ${own.id}`;
  if (scope.role === 'admin') {
    $('#muni-pick').hidden = false;
    $('#muni-select').innerHTML = `<option value="">All of Jordan</option>${D.MUNICIPALITIES.map((m) => `<option value="${m.key}" ${!scope.all && m.key === own.key ? 'selected' : ''}>${esc(m.short)} · ID ${m.id}</option>`).join('')}`;
    $('#muni-select').addEventListener('change', (e) => {
      const parts = (window.name || '').split(';').filter((p) => p && !p.startsWith('roadna-muni:'));
      if (e.target.value) parts.push(`roadna-muni:${e.target.value}`);
      window.name = parts.join(';'); location.reload();
    });
  }
  $('[data-fly="area"]').textContent = scope.all ? 'Jordan' : 'Municipality';

  // --- Camera -------------------------------------------------------------------------------------------
  const padding = () => (isPhone() ? { top: 120, bottom: 220, left: 20, right: 20 } : { top: 90, bottom: 90, left: 360, right: detail.hidden ? 40 : 430 });
  function flyTo(o, duration = 2200) { if (reduced) map.jumpTo(o); else map.flyTo({ ...o, duration, essential: true, padding: padding() }); }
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
  $('#rot-l').addEventListener('click', () => map.easeTo({ bearing: map.getBearing() - 45, duration: reduced ? 0 : 600 }));
  $('#rot-r').addEventListener('click', () => map.easeTo({ bearing: map.getBearing() + 45, duration: reduced ? 0 : 600 }));
  $('#tilt').addEventListener('click', (e) => { const flat = map.getPitch() > 10; map.easeTo({ pitch: flat ? 0 : 60, duration: reduced ? 0 : 700 }); e.currentTarget.setAttribute('aria-pressed', String(!flat)); e.currentTarget.textContent = flat ? '2D' : '3D'; });
  map.on('dragstart', () => { state.follow = false; updateFollowBtn(); });

  // --- Layer and insight switches ----------------------------------------------------------------------------
  const vis = (id, v) => { if (map.getLayer(id)) map.setLayoutProperty(id, 'visibility', v ? 'visible' : 'none'); };
  function setLayer(layer, on) {
    state.layers[layer] = on;
    document.querySelectorAll(`[data-layer="${layer}"]`).forEach((b) => b.setAttribute('aria-checked', String(on)));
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
    updateInsight(); map.triggerRepaint();
  }
  document.querySelectorAll('[data-layer]').forEach((b) => b.addEventListener('click', () => setLayer(b.dataset.layer, !state.layers[b.dataset.layer])));
  function updateInsight() {
    const bits = [];
    if (state.layers.heat) bits.push('Heat: reports in the last 14 days');
    if (state.layers.coverage) bits.push(`Coverage: ${coverageKm(replay.on ? replay.t : clock).toFixed(1)} km of streets driven today`);
    $('#insight').textContent = bits.join(' · '); $('#insight').hidden = !bits.length;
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
    slider.setAttribute('aria-valuetext', fmtClock(replay.t));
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
  const late = () => reports.filter((r) => reportState(r) === 'waiting' && r.waitMin > 90);
  function updateHud() {
    const e = openEsc().length, l = late().length;
    $('#hud-esc strong').textContent = String(e); $('#hud-esc').classList.toggle('is-clear', !e);
    $('#hud-late strong').textContent = String(l); $('#hud-late').classList.toggle('is-clear', !l);
  }
  $('#hud-esc').addEventListener('click', () => { const r = openEsc()[0]; if (r) selectReport(r); else note('Nothing is escalated', 'Supervisors send work orders here when they need a decision.', 'good'); });
  $('#hud-late').addEventListener('click', () => { const r = late()[0]; if (r) selectReport(r); else note('Nothing is late', 'Every waiting report is inside its time.', 'good'); });

  // --- Crew list --------------------------------------------------------------------------------------------
  function renderList() {
    const onRoad = crews.filter((c) => c.phase === 'drive').length;
    $('#list-sum').textContent = `${crews.length} crews · ${onRoad} on the road`;
    const list = $('#crew-list');
    if (!crews.length) { list.innerHTML = `<li class="crew-empty">No crews are live for ${esc(own.short)} yet.</li>`; return; }
    if (!list.querySelector('.crew-row')) {
      list.replaceChildren(...crews.map((c) => {
        const li = document.createElement('li'), b = document.createElement('button');
        b.type = 'button'; b.className = 'crew-row'; b.dataset.crew = c.id;
        b.innerHTML = `<span class="crew-row__code" data-kind="${c.kind}">${esc(c.code)}</span><span class="crew-row__main"><strong>${esc(c.name)}</strong><span class="crew-row__status"></span></span><span class="crew-row__eta"></span>`;
        b.addEventListener('click', () => selectCrew(c));
        li.append(b); return li;
      }));
    }
    for (const c of crews) {
      const b = list.querySelector(`[data-crew="${c.id}"]`);
      b.querySelector('.crew-row__status').textContent = `${statusText(c)}${c.phase !== 'idle' && c.to && c.to !== 'depot' ? ` · ${placeOf(c.to)}` : ''}`;
      b.querySelector('.crew-row__eta').textContent = c.phase === 'drive' ? `${etaMin(c)} min` : c.phase === 'work' && c.at !== 'depot' ? 'On site' : c.phase === 'idle' ? 'Free' : 'Depot';
      b.classList.toggle('is-selected', state.selected === c); b.dataset.phase = c.phase;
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
    map.getSource('active')?.setData(activeData()); syncMarkers(); renderList();
    (lastFocus && document.contains(lastFocus) ? lastFocus : $('#crew-list button'))?.focus({ preventScroll: true });
  }
  $('#detail-close').addEventListener('click', closeDetail);

  function crewBody(c) {
    const dest = c.to && c.to !== 'depot' && c.phase !== 'idle' ? reportById.get(c.to) : null, km = (remaining(c) / 1000).toFixed(1);
    const ago = c.ping < 1.5 ? 'just now' : `${Math.round(c.ping)} s ago`;
    const cur = c.phase !== 'idle' && c.to ? `<li class="stop is-now"><span class="stop__dot"></span><span><strong>${c.to === 'depot' ? 'Back to the depot' : esc(dest?.title)}</strong><small>${c.to === 'depot' ? 'Depot' : `${esc(dest?.id)} · ${esc(dest?.place)}`} · ${c.phase === 'drive' ? `arriving in ${etaMin(c)} min` : 'here now'}</small></span></li>` : '';
    const planned = c.plan.map((s, i) => {
      const r = reportById.get(s);
      return `<li class="stop"><span class="stop__dot"></span><span><strong>${esc(r?.title ?? s)}</strong><small>${esc(r?.id ?? '')} · ${esc(r?.place ?? '')}</small></span><span class="stop__tools"><button class="tool-btn" type="button" data-move="${i}" data-dir="-1" aria-label="Move ${esc(s)} earlier" ${i === 0 ? 'disabled' : ''}>▲</button><button class="tool-btn" type="button" data-move="${i}" data-dir="1" aria-label="Move ${esc(s)} later" ${i === c.plan.length - 1 ? 'disabled' : ''}>▼</button><button class="tool-btn tool-btn--text" type="button" data-next="${i}" aria-label="Go to ${esc(s)} now">Now</button><button class="tool-btn" type="button" data-drop="${i}" aria-label="Remove ${esc(s)} from the route">✕</button></span></li>`;
    }).join('');
    const done = c.done.map((s) => `<li class="stop is-done"><span class="stop__dot"></span><span><strong>${esc(reportById.get(s)?.title ?? s)}</strong><small>Fixed today · ${esc(reportById.get(s)?.place ?? '')}</small></span></li>`).join('');
    const back = c.phase !== 'idle' && c.to !== 'depot' ? '<li class="stop"><span class="stop__dot"></span><span><strong>Back to the depot</strong><small>When the route is done</small></span></li>' : '';
    return `<p class="live-status" data-phase="${c.phase}"><span class="live-dot" aria-hidden="true"></span>${esc(statusText(c))} · GPS ${ago}</p>
      <div class="d-stats">${stat('Going to', c.phase === 'idle' ? 'Waiting at the depot' : placeOf(c.to), dest ? dest.id : '')}${stat(c.phase === 'drive' ? 'Arrives in' : c.phase === 'work' ? 'On site for' : 'Status', c.phase === 'drive' ? `${etaMin(c)} min` : c.phase === 'work' ? `${Math.max(1, Math.round(c.wait / 60))} more min` : 'Free')}${stat('Distance left', `${c.phase === 'drive' ? km : '0'} km`)}${stat('Speed', `${Math.round(c.speedMs * 3.6)} km/h`)}</div>
      ${dest ? `<section class="d-card"><p class="d-card__eyebrow">Destination</p><p class="d-card__title">${esc(dest.title)}</p><p class="d-muted">${esc(dest.id)} · ${esc(dest.place)} · ${esc(dest.dept)}</p><div class="d-actions"><button class="btn btn--outline btn--sm" type="button" data-show-report="${esc(dest.id)}">${icon('pin', 16)}Show the report</button></div></section>` : ''}
      <section class="d-section"><div class="d-section__head"><h3 class="d-h">Today’s route</h3><button class="btn btn--outline btn--sm" type="button" data-add-stop>+ Add a stop</button></div><ol class="stops">${done}${cur}${planned}${back}</ol></section>
      <section class="d-section"><h3 class="d-h">Team</h3><dl class="d-dl"><div><dt>Leader</dt><dd>${esc(c.leader)}</dd></div><div><dt>Members</dt><dd>${c.members.map(esc).join(', ')}</dd></div><div><dt>Supervisor</dt><dd>${esc(c.supervisor)}</dd></div><div><dt>Vehicle</dt><dd>${esc(VEHICLE[c.vehicle] ?? 'Crew van')} · ${esc(c.plate)}</dd></div><div><dt>Municipality</dt><dd>${esc(c.muni.short)} · ID ${c.municipality_id}</dd></div></dl></section>`;
  }
  const followBtn = () => `<button class="btn btn--primary btn--sm" type="button" id="follow-btn" aria-pressed="${state.follow}">${icon('follow', 16)}<span>${state.follow ? 'Following' : 'Follow'}</span></button><a class="btn btn--outline btn--sm" href="../ops-map/ops-map.html">Operations map ${icon('next', 16)}</a>`;
  function updateFollowBtn() { const b = $('#follow-btn'); if (b) { b.setAttribute('aria-pressed', String(state.follow)); b.querySelector('span').textContent = state.follow ? 'Following' : 'Follow'; } }
  function selectCrew(c, o = {}) {
    state.selected = c; state.report = null; state.follow = o.follow ?? true;
    showDetail({ eyebrow: `${c.code} · ${c.dept}`, title: c.name, iconHtml: `<span class="crew-badge" data-kind="${c.kind}">${icon('truck', 22)}</span>`, body: crewBody(c), foot: followBtn() });
    map.getSource('active')?.setData(activeData()); syncMarkers(); renderList();
    flyTo({ center: replay.on ? replayAt(c, replay.t).pos : c.pos, zoom: Math.max(map.getZoom(), 16), pitch: 62, bearing: map.getBearing() }, 1600);
    $('#detail-title').focus({ preventScroll: true });
  }
  function reportBody(r) {
    const st = reportState(r), c = crewFor(r);
    const crewLine = c ? (st === 'enroute' ? `${c.name} is on the way · ${etaMin(c)} min` : st === 'working' ? `${c.name} is working on it now` : `Next on ${c.name}’s route`) : fixed.has(r.id) ? 'Fixed' : 'No crew yet';
    const canSend = ['waiting', 'review', 'queued'].includes(st);
    const escCard = r.escalation && !r.decided ? `<section class="d-card d-card--alert"><p class="d-card__eyebrow">Escalated to you · ${esc(r.escalation.order)} · ${r.escalation.minutes} min ago</p><p class="d-card__title">“${esc(r.escalation.quote)}”</p><p class="d-muted">${esc(r.escalation.by)}</p><div class="d-actions"><button class="btn btn--primary btn--sm" type="button" data-decide="${esc(r.id)}">Decide</button></div></section>`
      : r.decided ? `<section class="d-card d-card--done"><p class="d-card__eyebrow">Decided</p><p class="d-card__title">${esc(r.decided.choice)}</p><p class="d-muted">“${esc(r.decided.note)}”</p></section>` : '';
    return `<p class="live-status" data-tone="${TONE[st]}"><span class="live-dot" aria-hidden="true"></span>${esc(STATE_TEXT[st])}${st === 'waiting' && r.waitMin ? ` · ${r.waitMin} min${r.waitMin > 90 ? ', late' : ''}` : ''}</p>
      ${escCard}
      <div class="d-stats">${stat('Place', r.place)}${stat('Department', r.dept)}</div>
      <section class="d-card"><p class="d-card__eyebrow">Crew</p><p class="d-card__title">${esc(crewLine)}</p><div class="d-actions">${canSend ? `<button class="btn btn--primary btn--sm" type="button" data-send="${esc(r.id)}">${icon('truck', 16)}Send a crew</button>` : ''}${c ? `<button class="btn btn--outline btn--sm" type="button" data-show-crew="${c.id}">Show ${esc(c.code)}</button>` : ''}</div></section>
      ${r.note ? `<p class="d-lede">${esc(r.note)}</p>` : ''}<p class="d-muted">${esc(muniOf(r.municipality_id).short)} · municipality ID ${r.municipality_id}</p>`;
  }
  function selectReport(r) {
    state.report = r; state.selected = null; state.follow = false;
    showDetail({ eyebrow: r.id, title: r.title, iconHtml: icon('pin', 22), body: reportBody(r), foot: `<a class="btn btn--outline btn--sm" href="../review-assign/review-assign.html">Review and assign ${icon('next', 16)}</a>` });
    map.getSource('active')?.setData(activeData()); syncMarkers(); renderList();
    flyTo({ center: [r.lng, r.lat], zoom: Math.max(map.getZoom(), 16), pitch: 58 }, 1400);
    $('#detail-title').focus({ preventScroll: true });
  }
  function redraw() {
    if (state.selected) { $('#detail-body').innerHTML = crewBody(state.selected); map.getSource('active')?.setData(activeData()); }
    else if (state.report) $('#detail-body').innerHTML = reportBody(state.report);
    map.getSource('routes')?.setData(routesData()); syncMarkers(); renderList(); updateHud();
  }
  detail.addEventListener('click', (e) => {
    const b = e.target.closest('button'); if (!b) return;
    const c = state.selected;
    if (b.id === 'follow-btn') { state.follow = !state.follow; updateFollowBtn(); if (state.follow && c) flyTo({ center: c.pos, zoom: Math.max(map.getZoom(), 16) }, 900); }
    else if (b.dataset.showReport) { const r = reportById.get(b.dataset.showReport); if (r) selectReport(r); }
    else if (b.dataset.showCrew) { const x = crewById.get(Number(b.dataset.showCrew)); if (x) selectCrew(x); }
    else if (b.dataset.send) sendCrew(reportById.get(b.dataset.send));
    else if (b.dataset.decide) decide(reportById.get(b.dataset.decide));
    else if (b.hasAttribute('data-add-stop') && c) addStop(c);
    else if (c && b.dataset.move) {
      const i = Number(b.dataset.move), j = i + Number(b.dataset.dir);
      [c.plan[i], c.plan[j]] = [c.plan[j], c.plan[i]];
      note(`${c.code} route changed`, `${c.plan[j]} moved ${Number(b.dataset.dir) < 0 ? 'earlier' : 'later'}`, '');
      redraw(); ($(`#detail-body [data-move="${j}"][data-dir="${b.dataset.dir}"]:not([disabled])`) || $('#detail-title')).focus();
    } else if (c && b.dataset.next) {
      const [s] = c.plan.splice(Number(b.dataset.next), 1); divert(c, s);
      note(`${c.code} is heading to ${s} now`, `${placeOf(s)} · the job it left goes next`, 'good'); redraw(); $('#detail-title').focus();
    } else if (c && b.dataset.drop) {
      const [s] = c.plan.splice(Number(b.dataset.drop), 1);
      note(`${s} removed from ${c.code}’s route`, 'It is back in the waiting list', 'warn'); redraw(); $('#detail-title').focus();
    }
  });

  // --- Glass popup: send a crew, add a stop, decide an escalation -----------------------------------------------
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
  mform.addEventListener('submit', (e) => {
    e.preventDefault(); if (!handler) { closeModal(); return; }
    const data = new FormData(mform);
    const fail = (msg, field) => { $('#modal-error').textContent = msg; if (field) { $(`#modal-body [name="${field}"]`)?.closest('.opts, .field')?.setAttribute('aria-invalid', 'true'); $(`#modal-body [name="${field}"]:not([disabled])`)?.focus(); } return 'fail'; };
    if (handler(data, fail) !== 'fail') closeModal();
  });
  const opt = (nm, value, label, sub, o = {}) => `<label class="opt"><input type="radio" name="${nm}" value="${esc(value)}" ${o.checked ? 'checked' : ''} ${o.disabled ? 'disabled' : ''}><span>${esc(label)}${sub ? `<small>${esc(sub)}</small>` : ''}</span>${o.badge ? `<em>${esc(o.badge)}</em>` : ''}</label>`;
  const opts = (nm, legend, items) => `<fieldset class="opts" aria-describedby="modal-error"><legend>${esc(legend)}</legend>${items}</fieldset>`;
  const sameDept = (r) => crews.filter((c) => c.municipality_id === r.municipality_id && c.dept === r.dept);
  // Minutes until a crew reaches the report: now (it turns around), or after its current job.
  function etaTo(c, r, when) {
    const v = c.legSpeed || 7;
    if (when === 'now' || c.phase === 'idle') {
      let m;
      if (c.phase === 'drive') { const a = route(c.muni, c.from, r.id), b = route(c.muni, c.to, r.id); m = Math.min(c.d + (a?.dist ?? 0), remaining(c) + (c.to === r.id ? 0 : b?.dist ?? Infinity)); }
      else m = route(c.muni, c.at, r.id)?.dist ?? 0;
      return Math.max(1, Math.round(m / v / 60));
    }
    const here = c.phase === 'drive' ? remaining(c) / v : 0, work = c.phase === 'work' ? Math.max(0, c.wait) : workTime(c);
    return Math.max(1, Math.round((here + work + (route(c.muni, c.to ?? c.at, r.id)?.dist ?? 0) / v) / 60));
  }
  function sendCrew(r) {
    const list = sameDept(r);
    if (!list.length) { openModal({ eyebrow: `Send a crew · ${r.id}`, title: `No ${r.dept} crew is live`, body: `<p class="m-note">${esc(muniOf(r.municipality_id).short)} has no crew from ${esc(r.dept)} on duty right now.</p>`, submit: 'Close', onSubmit: () => {} }); return; }
    const sorted = [...list].sort((a, b) => etaTo(a, r, 'now') - etaTo(b, r, 'now'));
    openModal({
      eyebrow: `Send a crew · ${r.id}`, title: r.title, submit: 'Send crew',
      body: `<p class="m-note">${esc(r.place)} · ${esc(r.dept)} · ${esc(STATE_TEXT[reportState(r)])}</p>`
        + opts('crew', 'Crew, nearest first', sorted.map((c, i) => opt('crew', c.id, `${c.code} · ${c.name}`, `${statusText(c)}${c.to && c.to !== 'depot' && c.phase !== 'idle' ? ` · ${placeOf(c.to)}` : ''}`, { checked: i === 0, badge: `${etaTo(c, r, 'now')} min` })).join(''))
        + opts('when', 'When', opt('when', 'now', 'Now', 'The crew turns around; the job it leaves goes next on its route', { checked: true }) + opt('when', 'after', 'After its current job', 'Added as its next stop')),
      onSubmit(data, fail) {
        const c = crewById.get(Number(data.get('crew'))), when = data.get('when');
        if (!c) return fail('Choose a crew.', 'crew');
        for (const x of crews) { const i = x.plan.indexOf(r.id); if (i >= 0) x.plan.splice(i, 1); }
        const eta = etaTo(c, r, when);
        if (when === 'after' && c.phase !== 'idle') c.plan.unshift(r.id); else divert(c, r.id);
        note(`${c.name} sent to ${r.id}`, `${r.place} · about ${eta} min`, 'good');
        selectCrew(c);
      },
    });
  }
  function addStop(c) {
    const pool = reports.filter((r) => r.municipality_id === c.municipality_id && r.dept === c.dept && ['waiting', 'review'].includes(reportState(r)));
    if (!pool.length) { openModal({ eyebrow: `${c.code} · add a stop`, title: 'Nothing waiting for this crew', body: `<p class="m-note">There are no waiting ${esc(c.dept)} reports in ${esc(c.muni.short)}.</p>`, submit: 'Close', onSubmit: () => {} }); return; }
    openModal({
      eyebrow: `${c.code} · add a stop`, title: `Add a stop for ${c.name}`, submit: 'Add to route',
      body: opts('report', `Waiting ${c.dept} reports`, pool.map((r, i) => opt('report', r.id, `${r.id} · ${r.title}`, `${r.place}${r.waitMin ? ` · waiting ${r.waitMin} min` : ''}`, { checked: i === 0, badge: r.escalation && !r.decided ? 'Escalated' : '' })).join(''))
        + opts('where', 'Where on the route', opt('where', 'next', 'Next stop', 'Right after the current job', { checked: true }) + opt('where', 'last', 'Last stop', 'Before driving back to the depot')),
      onSubmit(data, fail) {
        const id = data.get('report'); if (!id) return fail('Choose a report.', 'report');
        if (data.get('where') === 'last') c.plan.push(id); else c.plan.unshift(id);
        note(`${id} added to ${c.code}’s route`, reportById.get(id).place, 'good'); redraw();
      },
    });
  }
  function decide(r) {
    const e = r.escalation;
    openModal({
      eyebrow: `Escalation · ${e.order}`, title: r.title, submit: 'Send decision',
      body: `<p class="m-note">“${esc(e.quote)}”<br><strong>${esc(e.by)}</strong></p>`
        + opts('choice', 'Your decision', opt('choice', 'send', 'Send the nearest crew now', 'Opens the crew list next') + opt('choice', 'overtime', 'Approve overtime', 'The crew on site stays until it is done') + opt('choice', 'help', 'Call in the water authority', 'They send a jetter tanker today') + opt('choice', 'extend', 'Extend the deadline', '24 more hours'))
        + '<div class="field"><label class="field__label" for="m-note">Message to the supervisor</label><textarea class="textarea" id="m-note" name="note" rows="3" placeholder="Send Crew 3 straight after lunch and keep me posted."></textarea></div>',
      onSubmit(data, fail) {
        const ch = data.get('choice'), msg = String(data.get('note') || '').trim();
        if (!ch) return fail('Choose what happens next.', 'choice');
        if (msg.length < 8) return fail('Write a short message for the supervisor.', 'note');
        const LABEL = { send: 'Send the nearest crew now', overtime: 'Approve overtime', help: 'Call in the water authority', extend: 'Extend the deadline by 24 hours' };
        r.decided = { choice: LABEL[ch], note: msg }; note('Decision sent', `${e.by.split(',')[0]} · ${LABEL[ch]}`, 'good');
        if (ch === 'send') { redraw(); sendCrew(r); return 'fail'; }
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
    for (const m of reportMarkers) {
      const st = reportState(m.r), escalated = !!m.r.escalation && !m.r.decided && st !== 'fixed';
      m.el.dataset.tone = TONE[st];
      m.el.classList.toggle('is-escalated', escalated);
      m.el.classList.toggle('is-late', st === 'waiting' && m.r.waitMin > 90);
      m.el.classList.toggle('is-target', !!state.selected && state.selected.to === m.r.id);
      m.el.classList.toggle('is-selected', state.report === m.r);
      m.el.setAttribute('aria-label', `${m.r.id}, ${m.r.title}, ${m.r.place}. ${STATE_TEXT[st]}${escalated ? '. Escalated to you' : ''}`);
    }
    for (const m of crewMarkers) {
      m.el.classList.toggle('is-selected', state.selected === m.c);
      m.el.querySelector('span').textContent = replay.on ? fmtClock(replay.t) : m.c.phase === 'drive' ? `${etaMin(m.c)} min` : m.c.phase === 'work' && m.c.at !== 'depot' ? 'On site' : m.c.phase === 'idle' ? 'Free' : 'Depot';
    }
  }
  document.addEventListener('keydown', (e) => {
    if (e.key !== 'Escape' || modal.open) return;
    if (replay.on) { setLayer('replay', false); return; }
    if (!detail.hidden) closeDetail();
  });

  // --- Loop ----------------------------------------------------------------------------------------------------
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
      renderList(); syncMarkers(); updateHud();
      map.getSource('routes')?.setData(routesData());
      if (state.layers.coverage && !replay.on) { map.getSource('coverage')?.setData(coverageData()); updateInsight(); }
      if (replay.on) slider.max = String(Math.floor(clock));
      if (state.selected) {
        map.getSource('active')?.setData(activeData());
        if (!modal.open && (!detail.contains(document.activeElement) || document.activeElement === $('#detail-title') || document.activeElement?.id === 'follow-btn')) $('#detail-body').innerHTML = crewBody(state.selected);
        state.selected.ping = 0;
      } else if (state.report && !modal.open && !detail.contains(document.activeElement)) $('#detail-body').innerHTML = reportBody(state.report);
    }
    map.triggerRepaint();
    requestAnimationFrame(loop);
  }

  window.RoadNaLive = { map, crews, reports, scope, selectCrew, selectReport, closeDetail, fly, setLayer, sendCrew, addStop, decide, step, replay, reportState };
}

if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
