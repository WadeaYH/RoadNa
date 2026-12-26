// The small map in the corner of the Live map: the whole city, the reports as dots in the colours of the other maps (map-pins.js),
// and a frame round the part the big map shows. A press, or the arrow keys, moves the big map. Crews are not on it: their places are drawn, not real.
// It can be closed; the browser remembers that.
const KEEP = 'roadna-small-map';
const $ = (s) => document.querySelector(s);
const metres = (a, b) => { const k = Math.PI / 180, m = Math.cos(((a[1] + b[1]) / 2) * k); return 6371000 * Math.hypot((b[1] - a[1]) * k, (b[0] - a[0]) * k * m); };

// The ground: the city's streets, flat and quiet. No names and no buildings at this size.
const ground = (dim) => ({
  version: 8,
  sources: { omt: { type: 'vector', url: 'https://tiles.openfreemap.org/planet' } },
  layers: [
    { id: 'bg', type: 'background', paint: { 'background-color': '#1b2023' } },
    { id: 'green', type: 'fill', source: 'omt', 'source-layer': 'landcover', paint: { 'fill-color': '#1f2822', 'fill-opacity': 0.8 } },
    { id: 'homes', type: 'fill', source: 'omt', 'source-layer': 'landuse', filter: ['in', ['get', 'class'], ['literal', ['residential', 'commercial', 'industrial', 'retail']]], paint: { 'fill-color': '#22282c' } },
    { id: 'water', type: 'fill', source: 'omt', 'source-layer': 'water', paint: { 'fill-color': '#0d1a24' } },
    { id: 'roads', type: 'line', source: 'omt', 'source-layer': 'transportation', filter: ['in', ['get', 'class'], ['literal', ['motorway', 'trunk', 'primary', 'secondary', 'tertiary']]],
      layout: { 'line-cap': 'round', 'line-join': 'round' }, paint: { 'line-color': dim, 'line-width': ['match', ['get', 'class'], ['motorway', 'trunk', 'primary'], 1.4, 0.8] } },
  ],
});

/** Draws the small map and keeps its frame. `reports()` gives the reports on the big map now, as pins. */
export function smallMap({ map, scope, fitBox, reports, follow, home, reduced }) {
  const box = $('#live-mini'), open = $('#mini-open'), app = $('#live');
  if (!box || !open) return null;
  const face = $('#mini-map'), dots = $('#mini-dots'), frame = $('#mini-frame'), where = $('#mini-where');
  const ML = window.maplibregl, Pins = window.RoadNaPins;
  const city = scope.all ? null : scope.munis[0], places = (city?.areas ?? []).map((a) => ({ name: a.name, at: a.at }));
  const cityName = city?.short ?? 'Jordan';
  let ground2 = null, drawn = '';

  // The city itself: its areas, its depot and every report, with room around them. (The saved outline of a city can be its whole governorate.)
  function cityBox() {
    if (!city) return fitBox;
    const at = [city.center, city.depot, ...places.map((p) => p.at), ...reports().map((r) => [r.lng, r.lat])].filter(Boolean);
    const span = (i, least) => {
      const low = Math.min(...at.map((p) => p[i])), high = Math.max(...at.map((p) => p[i])), room = Math.max((least - (high - low)) / 2, (high - low) * 0.12);
      return [low - room, high + room];
    };
    const x = span(0, 0.09), y = span(1, 0.05);
    return [[x[0], y[0]], [x[1], y[1]]];
  }

  // ---------- What is drawn on it ----------
  const spot = (at) => { const p = ground2.project(at); return [Math.round(p.x * 10) / 10, Math.round(p.y * 10) / 10]; };
  function draw() {
    if (!ground2 || box.hidden) return;
    // The late ones last, so their mark is never under another dot.
    const html = reports().sort((a, b) => Number(a.late) - Number(b.late)).map((r) => { const [x, y] = spot([r.lng, r.lat]); return [x, y, Pins.dotHtml(r)]; });
    const now = JSON.stringify(html);
    if (now === drawn) return;
    drawn = now;
    dots.replaceChildren(...html.map(([x, y, dot]) => { const i = document.createElement('i'); i.innerHTML = dot; i.style.translate = `${x}px ${y}px`; return i; }));
  }

  // The four corners of the big map on the ground. A leaning camera sees far, up to the sky: the frame stops where the ground still means something.
  function drawFrame() {
    if (!ground2 || box.hidden) return;
    const { clientWidth: w, clientHeight: h } = map.getContainer(), middle = map.getCenter().toArray(), near = metres(middle, map.unproject([w / 2, h]).toArray());
    const reach = (x) => {
      for (let y = 0; y < h / 2; y += h / 40) { const p = map.unproject([x, y]); const far = metres(middle, p.toArray()); if (far > 0 && far < near * 9 && p.lat < 85) return p; }
      return map.unproject([x, h / 2]);
    };
    frame.setAttribute('points', [reach(0), reach(w), map.unproject([w, h]), map.unproject([0, h])].map((p) => spot([p.lng, p.lat]).join(',')).join(' '));
  }
  function drawWhere() {
    const at = map.getCenter().toArray();
    const next = places.map((p) => ({ name: p.name, far: metres(at, p.at) })).sort((a, b) => a.far - b.far)[0];
    const text = next && map.getZoom() >= 13 && next.far < 2500 ? next.name : cityName;
    if (where.textContent !== text) where.textContent = text;
    face.setAttribute('aria-label', `Small map of ${city ? 'the whole city' : 'Jordan'}. You are looking at ${text}`);
  }
  // Someone who goes far out of the city still finds the frame.
  function keepInSight() {
    if (!ground2 || !city || box.hidden) return;
    const whole = new ML.LngLatBounds(cityBox()), at = map.getCenter();
    if (!whole.contains(at)) whole.extend(at);
    if (String(ground2.wanted) === String(whole)) return;
    ground2.wanted = whole;
    ground2.fitBounds(whole, { padding: 10, duration: 0 });
  }

  // ---------- Moving the big map ----------
  const go = (center) => { follow(); if (reduced) map.jumpTo({ center }); else map.easeTo({ center, duration: 700, essential: true }); };
  face.addEventListener('click', (e) => {
    if (!ground2) return;
    const r = face.getBoundingClientRect(); go(ground2.unproject([e.clientX - r.left, e.clientY - r.top]));
  });
  const STEP = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };
  face.addEventListener('keydown', (e) => {
    if (e.key === 'Home') { e.preventDefault(); home(); return; }
    const step = STEP[e.key]; if (!step || !ground2 || e.altKey || e.ctrlKey || e.metaKey) return;
    e.preventDefault();
    const p = ground2.project(map.getCenter()); go(ground2.unproject([p.x + step[0] * 14, p.y + step[1] * 14]));
  });

  // ---------- Its place: over the map credits, the days switch and the replay bar when they reach this corner ----------
  function seat() {
    const mine = (box.hidden ? open : box).getBoundingClientRect(), dock = $('.live-dock').getBoundingClientRect();
    if (!mine.width) return;
    let lift = 0;
    for (const el of app.querySelectorAll('.maplibregl-ctrl-bottom-right .maplibregl-ctrl-attrib, .fixed-days--float, .replay-bar, .live-insight')) {
      const r = el.getBoundingClientRect();
      if (r.width && r.left < mine.right + 8 && r.right > mine.left - 8) lift = Math.max(lift, dock.top - r.top);
    }
    app.style.setProperty('--mini-lift', `${Math.round(lift)}px`);
  }

  function start() {
    if (ground2) return;
    try {
      ground2 = new ML.Map({ container: 'mini-ground', style: ground('#59646b'), bounds: cityBox(), fitBoundsOptions: { padding: 10 }, interactive: false, attributionControl: false, renderWorldCopies: false });
    } catch (error) { console.warn('Small map:', error); box.hidden = open.hidden = true; return; }
    ground2.on('move', () => { drawn = ''; draw(); drawFrame(); });
    ground2.on('resize', () => { ground2.wanted = null; keepInSight(); });
    ground2.on('error', () => { /* no internet: the big map says so; the dots and the frame still show */ });
  }
  function show(on, byHand) {
    box.hidden = !on; open.hidden = on;
    app.classList.toggle('has-mini', on);
    if (on) { start(); ground2?.resize(); drawn = ''; draw(); drawFrame(); drawWhere(); }
    seat();
    if (!byHand) return;
    try { localStorage.setItem(KEEP, on ? 'on' : 'off'); } catch { /* private window: it is only not remembered */ }
    (on ? face : open).focus({ preventScroll: true });
  }
  $('#mini-close').addEventListener('click', () => show(false, true));
  open.addEventListener('click', () => show(true, true));

  map.on('move', drawFrame); map.on('resize', drawFrame);
  map.on('moveend', () => { keepInSight(); drawFrame(); drawWhere(); });
  const watch = new ResizeObserver(seat);
  [app, $('.live-dock'), $('#replay-bar'), $('#insight'), ...app.querySelectorAll('.fixed-days--float, .maplibregl-ctrl-bottom-right .maplibregl-ctrl-attrib')].forEach((el) => el && watch.observe(el));
  new MutationObserver(seat).observe(app, { attributes: true, attributeFilter: ['class'] });

  let kept = null; try { kept = localStorage.getItem(KEEP); } catch { /* first time */ }
  show(kept !== 'off', false);
  return { draw };
}
