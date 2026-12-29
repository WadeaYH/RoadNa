// City mode: the 3D city is the dashboard and the navigation. Each municipal building opens a short version of a
// classic screen in a side drawer, with the city's real figures (the server puts them in #city-db); their actions post
// to the same addresses as the classic screens. The reports and crews on the streets are real too (js/cityworld/live.js):
// a job changes only when its team leader changes it. The manager watches them; the reviewer gives reports to crews.
import * as THREE from '/js/cityworld/three.js';
import { SIGN_TEXT } from '/js/cityworld/textures.js';

const Pins = window.RoadNaPins;   // js/map-pins.js: the same pins as on every map
const lateText = (issue) => Pins.lateText({ status: issue.live, late: issue.late });
const $ = (s, root = document) => root.querySelector(s);
const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const icon = (id, size = 18) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#i-${id}"/></svg>`;
const app = $('#city'), canvas = $('#city-canvas'), layer = $('#city-layer');
const drawer = $('#city-drawer'), feed = $('#city-feed');
const motionQuery = matchMedia('(prefers-reduced-motion: reduce)');
const isPhone = () => window.innerWidth < 720;
const flat = () => motionQuery.matches || isPhone();

// The buildings the manager uses, and the classic screen each one stands for.
const PLACES = {
  hall: { name: 'City Hall', page: 'Overview and escalations', icon: 'hall', href: '/admin/dashboard' },
  triage: { name: 'Dispatch', page: 'Review and assign', icon: 'dispatch', href: '/admin/review-assign' },
  depot: { name: 'Crew Depot', page: 'Crews and operations map', icon: 'truck', href: '/admin/ops-map' },
  clock: { name: 'Clock Tower', page: 'Deadlines', also: 'sla work orders', icon: 'clock', href: '/admin/sla-orders' },
  observatory: { name: 'Data Observatory', page: 'Heat map', also: 'heatmap', icon: 'heat', href: '/admin/heatmap' },
  community: { name: 'Community Centre', page: 'Community votes', icon: 'votes', href: '/admin/community' },
  home: { name: 'Volunteer Centre', page: 'Volunteer work', icon: 'hand', href: '/admin/volunteers' },
  vault: { name: 'Treasury', page: 'Budget and costs', also: 'finance', icon: 'finance', href: '/admin/finance' },
  archive: { name: 'Records Office', page: 'Archive', icon: 'archive', href: '/admin/archive' },
  map: { name: 'Map Centre', page: 'Public map', icon: 'map', href: '/public/public-map' },
};
// Facade signs follow the manager's names for the buildings.
Object.assign(SIGN_TEXT, {
  triage: { title: 'Dispatch', sub: 'Review & assign', icon: 'alert', bg: '#087f80' },
  home: { title: 'VOLUNTEER CENTRE', icon: 'home', bg: '#5b3f8f', banner: true },
  vault: { title: 'Treasury', sub: 'Budget', icon: 'shield', bg: '#4f78a8' },
  archive: { title: 'Records Office', sub: 'Archive', icon: 'folder', bg: '#e0862f' },
  community: { title: 'Community Centre', sub: 'Votes', icon: 'megaphone', bg: '#4f9a6b' },
  observatory: { title: 'Data Observatory', sub: 'Heat map', icon: 'heat', bg: '#087f80' },
});

// The city's real figures, read once when the page opens (see CityPage.Data on the server).
const DB = (() => { try { return JSON.parse($('#city-db')?.textContent || 'null'); } catch { return null; } })() ?? {
  canAct: false, canAssign: false, role: '', cityId: 0, live: { crews: [], reports: [] }, kpi: { open: '0', response: '-', sla: '-', rating: '-' }, figures: {}, escalations: [], orders: [], targets: [], hotspots: [], days: 14,
  proposals: [], volunteers: { ready: 0, hours: 0, people: 0, newOffers: 0, ads: [] }, finance: { year: new Date().getFullYear(), departments: [] },
};
const canAct = DB.canAct === true, canAssign = DB.canAssign === true;
// The reviewer has the streets, dispatch and the crews: the manager's buildings are not theirs.
if (DB.role === 'reviewer') Object.keys(PLACES).filter((id) => !['triage', 'depot', 'archive', 'map'].includes(id)).forEach((id) => delete PLACES[id]);
// Every post here comes from the popup, which shows the error itself.
const post = (url, data) => window.RoadNa?.post(url, data, { quiet: true }) ?? Promise.resolve({ ok: false, error: 'The page is still loading. Try again.' });
const JOD = (n) => `${Math.round(n).toLocaleString('en')} JOD`;
const ago = (min) => (min < 60 ? `${Math.max(1, min)} min ago` : min < 1440 ? `${Math.round(min / 60)} h ago` : `${Math.round(min / 1440)} days ago`);
// The deadline extension reasons the server accepts (Statuses.DeadlineExtensionReason).
const REASON = { materials: 'Waiting for materials', weather: 'Weather on site', emergency: 'Crew moved to an emergency', access: 'Road access blocked', other: 'Another reason' };
// The time now in Jordan, as "14:05" and as minutes since midnight.
const ammanNow = () => new Intl.DateTimeFormat('en-GB', { timeZone: 'Asia/Amman', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date());
const ammanMinutes = () => { const [h, m] = ammanNow().split(':').map(Number); return h * 60 + m; };
const state = { escalations: [...DB.escalations], layers: { reports: true, crews: true, fixed: false, heat: false, labels: true, names: false }, days: Pins.FIXED_FIRST, open: null, follow: null, decisions: [], budgetLog: [],
  orders: DB.orders.map((o) => ({ ...o, status: o.late ? 'late' : 'risk' })),
  proposals: DB.proposals,
  departments: DB.finance.departments.map((d) => ({ ...d })) };

function fallback(text) {
  app.dataset.state = 'fallback';
  if (text) $('#fallback-text').textContent = text;
  $('#city-fallback').hidden = false;
}
function webglAvailable() { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch { return false; } }

// Places list: the keyboard and screen-reader way into every building.
function buildPlacesList(openPlace) {
  const list = $('#places-list');
  list.replaceChildren(...Object.entries(PLACES).map(([id, p]) => {
    const li = document.createElement('li');
    const b = document.createElement('button');
    b.type = 'button'; b.dataset.open = id;
    b.innerHTML = `${icon(p.icon)}<span><strong>${esc(p.name)}</strong> ${esc(p.page)}</span>`;
    b.addEventListener('click', () => { $('#places-menu').open = false; openPlace(id); });
    li.append(b); return li;
  }));
}

// Remember the City view for this tab (window.name, like the preview role).
function rememberView() {
  const parts = (window.name || '').split(';').filter((p) => p && !p.startsWith('roadna-view:'));
  window.name = [...parts, 'roadna-view:city'].join(';');
}
document.querySelector('.view-switch [data-view="classic"]').addEventListener('click', () => {
  window.name = (window.name || '').split(';').filter((p) => p && !p.startsWith('roadna-view:')).join(';');
});

async function start() {
  rememberView();
  if (!webglAvailable()) { fallback(); return; }
  let mods;
  try {
    mods = await Promise.all([
      import('/js/cityworld/engine.js'), import('/js/cityworld/live.js'), import('/js/cityworld/overlay.js'), import('/js/cityworld/sun.js'),
    ]);
  } catch (error) { console.warn('City mode:', error); fallback('The 3D city could not load. Every screen is still in the classic view.'); return; }
  const [{ createEngine }, { createLiveCity, isBusy }, { createOverlay }, { sunAt, sunTimes }] = mods;
  let engine;
  try { engine = await createEngine(canvas, { camera: { minDist: 12, maxDist: 150, elNear: 0.56, elFar: 0.95 } }); }
  catch (error) { console.warn('City mode:', error); fallback(); return; }
  const { world, rig, traffic, issues } = engine;
  const overlay = createOverlay(layer, engine);
  const live = createLiveCity(engine, { cityId: DB.cityId });
  const CARS = engine.quality === 'low' ? 10 : 16;
  traffic.spawnTraffic(CARS);
  live.apply(DB.live);
  canvas.addEventListener('webglcontextlost', (e) => { e.preventDefault(); engine.stop(); fallback('The 3D view was interrupted. Every screen is still in the classic view.'); }, { once: true });

  const placeOf = (id) => world.places.find((p) => p.id === id);
  const waited = (issue) => Math.max(0, Math.round((Date.now() - issue.createdAt) / 60000));
  const waitText = (issue) => { const m = waited(issue); return m < 60 ? `${m} min` : m < 1440 ? `${Math.round(m / 60)} h` : `${Math.round(m / 1440)} days`; };
  const unassigned = (issue) => issue.live === 'review' || issue.live === 'waiting';
  const openIssues = () => issues.list.filter((i) => i.ref && i.live !== 'fixed');

  // --- Camera framing ------------------------------------------------------------------------
  const drawerOpen = () => !drawer.hidden;
  const shiftX = () => (isPhone() ? 0 : drawerOpen() ? -0.17 : 0);
  function overview() {
    const fov = isPhone() ? 38 : 30, r = isPhone() ? 27 : 34;
    return flat()
      ? { target: { x: 0, y: 0, z: 0.5 }, dist: rig.fit(r + 2, fov), az: 0, el: 1.38, fov, sx: shiftX(), sy: isPhone() ? -0.03 : 0 }
      : { target: { x: 0.5, y: 0, z: 1.2 }, dist: rig.fit(r, fov), az: Math.PI / 4, el: 0.86, fov, sx: shiftX(), sy: 0.03 };
  }
  const focusOn = (x, z, d) => { rig.focus({ x, y: 0, z }, isPhone() ? d * 1.6 : d * 1.8); rig.set({ sx: shiftX(), sy: isPhone() ? -0.1 : 0.02, ...(flat() ? { el: 1.3, az: 0 } : {}) }); };
  const resetView = () => { state.follow = null; rig.set(overview()); };

  // --- Building labels -----------------------------------------------------------------------
  // A small round icon. Its name opens on hover or focus, and stays open while the building has something to say.
  const labels = new Map();
  for (const [id, info] of Object.entries(PLACES)) {
    const place = placeOf(id); if (!place) continue;
    const b = document.createElement('button');
    b.type = 'button'; b.className = 'city-label'; b.dataset.place = id;
    b.innerHTML = `<span class="city-label__icon">${icon(info.icon, 16)}</span><span class="city-label__text"><strong>${esc(info.name)}</strong> <em></em></span>`;
    b.addEventListener('click', () => openPlace(id));
    labels.set(id, overlay.add(b, place.label.clone().setY(place.label.y + 0.6)));
  }
  const count = (n, one, many = `${one}s`) => `${n} ${n === 1 ? one : many}`;
  // What each building has to say now, from the same figures as its drawer: the words, the tone, and whether it calls for someone.
  const SAYS = {
    hall: () => state.escalations.length && [count(state.escalations.length, 'decision'), 'bad', true],
    clock: () => { const n = state.orders.filter((o) => o.status === 'late').length; return n && [`${n} late`, 'bad', true]; },
    triage: () => { const n = openIssues().filter((i) => i.live === 'review').length; return n && [`${n} to review`, 'warn', true]; },
    depot: () => { const n = live.crews.filter((c) => !isBusy(c)).length; return live.crews.length && (n ? [`${count(n, 'crew')} free`, 'good', true] : ['no crew free', 'bad', true]); },
    community: () => { const n = state.proposals.filter((p) => p.state === 'closed').length; return n && [`${n} to decide`, 'warn', true]; },
    home: () => DB.volunteers.newOffers && [count(DB.volunteers.newOffers, 'new offer'), 'warn', false],
    archive: () => { const n = [...live.glows.values()].filter((g) => g.today).length; return n && [`${n} fixed today`, 'good', false]; },
  };
  function syncLabels() {
    for (const [id, it] of labels) {
      const [text, tone, calls] = SAYS[id]?.() || ['', '', false];
      if (it.said === text) continue;
      it.said = text; it.open = calls; it.w = 0;
      it.el.querySelector('em').textContent = text;
      it.el.dataset.tone = tone; it.el.classList.toggle('is-open', calls);
      it.el.setAttribute('aria-label', `${PLACES[id].name}, ${PLACES[id].page}${text ? `. ${text}` : ''}`);
    }
  }

  // --- Report pins and crew tags ----------------------------------------------------------------
  const pins = new Map(), tags = new Map(), glows = new Map();
  const landing = Pins.fresh(DB.cityId, DB.live.reports.filter((r) => r.municipalityId === DB.cityId && r.status !== 'fixed').map((r) => r.id));
  function syncPins(landDelay = 0) {
    const open = openIssues(), marked = selected(), news = [];
    for (const [issue, it] of pins) if (!open.includes(issue)) { overlay.remove(it); pins.delete(issue); }
    for (const issue of open) {
      let it = pins.get(issue);
      const isFirst = !it;
      if (!it) {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'city-pin';
        b.addEventListener('click', () => openReport(issue));
        // The foot of the pin stands on the problem itself; a lamp's pin stands at its base.
        const at = issue.meshes.ring.position;
        it = overlay.add(b, new THREE.Vector3(at.x, at.y, at.z));
        pins.set(issue, it);
      }
      const look = `${issue.live}${issue.late}${issue.icon}`;
      if (it.look !== look) { it.look = look; it.el.innerHTML = Pins.html({ status: issue.live, late: issue.late, icon: issue.icon }, { stem: true }); }
      const label = `${issue.code}, ${issue.info.label}, ${issue.street}. ${live.reportText(issue)}${lateText(issue)}`;
      if (it.el.getAttribute('aria-label') !== label) { it.el.setAttribute('aria-label', label); it.el.title = `${issue.info.label}, ${issue.street}`; }
      it.el.classList.toggle('is-selected', issue === marked);
      if (isFirst && (issue.isNew || landing.has(issue.dbId))) { news.push(issue.dbId); if (issue.isNew) Pins.fresh(DB.cityId, [issue.dbId]); }
    }
    showGroups();
    // A new report lands on its own pin, or on the mark it is under.
    for (const id of news) setTimeout(() => { if (!together.land(id)) Pins.land([...pins].find(([issue]) => issue.dbId === id)?.[1].el); }, landDelay * 1000);
  }
  // A green glow where something was fixed: only with the Fixed switch on, for the days chosen beside it.
  function syncGlows() {
    for (const [ref, it] of glows) if (!live.glows.has(ref)) { overlay.remove(it); glows.delete(ref); }
    for (const [ref, spot] of live.glows) {
      let it = glows.get(ref);
      if (!it) {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'city-glow';
        b.setAttribute('aria-label', `Fixed: ${spot.title}, ${spot.place}, ${ref}`); b.title = `Fixed: ${spot.title}, ${spot.place}`;
        b.addEventListener('click', () => (PLACES.archive ? openPlace('archive') : null));
        it = overlay.add(b, new THREE.Vector3(spot.x, 0.1, spot.z));
        glows.set(ref, it);
      }
    }
    showGroups();
  }
  // --- Reports in the same place share one mark (js/map-groups.js) ------------------------------
  // How many pixels one step on the ground is, in half steps of the zoom. It changes only when the camera comes closer or goes back.
  const levelNow = () => Math.round(2 * Math.log2(rig.view.h / (2 * Math.tan(THREE.MathUtils.degToRad(rig.goal.fov) / 2) * rig.goal.dist))) / 2;
  let level = levelNow(), onStreets = new Map();
  const standing = (id) => { const r = onStreets.get(id); return r?.issue ? pins.get(r.issue) : glows.get(r?.ref); };
  const together = window.RoadNaGroupView.create({
    host: app, states: Object.keys(Pins.STATES), near: 62,
    where: (r) => ({ x: r.x * 2 ** level, y: r.z * 2 ** level }),
    closest: () => rig.goal.dist <= rig.limits.minDist * 1.2,
    openId: () => selected()?.dbId ?? null,
    put(el, id, dx, dy) {
      const spot = document.createElement('div'), up = el.classList.contains('mfan') ? 0 : -36;
      spot.className = 'mgroup-spot'; spot.append(el);
      const it = overlay.add(spot, new THREE.Vector3());
      const move = (to, x, y) => { it.pos.copy(standing(to).pos); it.dx = x; it.dy = y + up; };
      move(id, dx, dy);
      return { move, remove: () => overlay.remove(it) };
    },
    pin(id, shown, dx, dy) { const it = standing(id); if (it && shown) { it.dx = dx; it.dy = dy; } },
    row: (r) => ({ pin: Pins.html(r), title: r.title, state: Pins.stateText(r), time: r.time }),
    pick: (r) => (r.issue ? openReport(r.issue) : PLACES.archive ? openPlace('archive') : null),
    zoomIn(list) {
      const mid = (k) => (Math.min(...list.map((r) => r[k])) + Math.max(...list.map((r) => r[k]))) / 2;
      rig.focus({ x: mid('x'), y: 0, z: mid('z') }, rig.goal.dist / 2);      // two steps of the zoom, never closer than the camera may
    },
  });
  function showGroups() {
    const shown = [];
    if (state.layers.reports) {
      for (const [issue, it] of pins) shown.push({ id: issue.dbId, issue, x: it.pos.x, z: it.pos.z, status: issue.live, late: issue.late, icon: issue.icon, title: issue.info.label, time: `${waitText(issue)} ago` });
      if (state.layers.fixed) for (const [ref, spot] of live.glows) if (Pins.fixedWithin(spot.closedAt, DB.now, state.days)) shown.push({ id: spot.id, ref, x: spot.x, z: spot.z, status: 'fixed', late: false, icon: 'i-check', title: spot.title, time: spot.closedAt ? Pins.dayTime(spot.closedAt) : 'Now' });
    }
    onStreets = new Map(shown.map((r) => [r.id, r]));
    together.show(shown);
    hideGrouped();
  }
  // A pin is off the streets when a filter hides it or a mark holds it.
  function hideGrouped() {
    const under = together.hidden(), out = new Set([...onStreets.keys()].filter((id) => !under.has(id)));
    for (const [issue, it] of pins) it.hidden = !out.has(issue.dbId);
    for (const [ref, it] of glows) it.hidden = !out.has(live.glows.get(ref)?.id);
  }
  // Only when the camera rests: while it moves, the marks stay as they are.
  function regroup() {
    if (Math.abs(rig.goal.dist - rig.cur.dist) > rig.goal.dist * 0.01) return;
    const now = levelNow();
    if (now === level) return;
    level = now;
    together.again({ zoomed: true });
    hideGrouped();
  }
  function syncTags() {
    for (const crew of live.crews) {
      let it = tags.get(crew);
      if (!it) {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'city-tag'; b.innerHTML = Pins.crewHtml(crew.name, !crew.onFoot); b.dataset.foot = crew.onFoot;
        b.setAttribute('aria-label', `${crew.name}. Follow`);
        b.addEventListener('click', () => { state.follow = crew; openPlace('depot', { fly: false }); });
        it = overlay.add(b, () => new THREE.Vector3(crew.van.x, 1.3, crew.van.z));
        tags.set(crew, it);
      }
      if (it.el && it.el.dataset.foot !== String(crew.onFoot)) { it.el.innerHTML = Pins.crewHtml(crew.name, !crew.onFoot); it.el.dataset.foot = crew.onFoot; }
      it.hidden = !state.layers.crews || crew.van.hidden;
    }
  }

  // --- Heat layer: a warm patch under every open problem -------------------------------------------
  const heat = new THREE.Group(); heat.visible = false; world.root.add(heat);
  const heatGeo = new THREE.CircleGeometry(3.4, 40);
  const heatMat = new THREE.MeshBasicMaterial({ color: '#ff6f64', transparent: true, opacity: 0.22, depthWrite: false });
  const heatMeshes = new Map();
  function syncHeat() {
    const open = issues.list.filter((i) => i.status !== 'fixed');
    for (const [issue, m] of heatMeshes) if (!open.includes(issue)) { heat.remove(m); heatMeshes.delete(issue); }
    for (const issue of open) if (!heatMeshes.has(issue)) {
      const m = new THREE.Mesh(heatGeo, heatMat); m.rotation.x = -Math.PI / 2; m.position.set(issue.x, 0.09, issue.z); m.renderOrder = 2;
      heat.add(m); heatMeshes.set(issue, m);
    }
  }

  // Ask the server again, so a team leader's update shows here without reloading the page.
  async function refreshLive() {
    try {
      const res = await fetch(`/admin/city/live${location.search}`, { headers: { Accept: 'application/json' } });
      if (!res.ok) return;
      DB.live = await res.json();
      live.apply(DB.live);
    } catch { /* the next poll tries again */ }
  }
  setInterval(() => { if (!document.hidden) refreshLive(); }, 10000);

  // --- Needs someone: the reports no crew has yet, the late ones first -----------------------------
  const needsCard = $('#city-needs'), RANK = ['critical', 'high', 'medium', 'low'];
  const rank = (i) => (RANK.indexOf(i.priority) + 1 || 9);
  const needing = () => openIssues().filter(unassigned).sort((a, b) => (b.late === true) - (a.late === true) || rank(a) - rank(b) || a.createdAt - b.createdAt);
  let needsRef = null;
  const needed = () => { const list = needing(); return list.find((i) => i.ref === needsRef) ?? list[0] ?? null; };
  // The ringed pin: the report that is open, else the one on the card.
  const selected = () => (state.open?.startsWith('report:') ? issues.list.find((i) => state.open === `report:${i.id}`) : needsCard.offsetParent ? needed() : null);
  const longWait = (issue) => { const m = waited(issue); return m < 60 ? count(Math.max(1, m), 'minute') : m < 2880 ? count(Math.round(m / 60), 'hour') : count(Math.round(m / 1440), 'day'); };
  function syncNeeds() {
    const list = needing(), issue = needed();
    needsRef = issue?.ref ?? null;
    if (!issue) { repaint(needsCard, '<h2 class="needs__title" id="needs-title">Every report has a crew</h2><p class="needs__why">A new report shows here first.</p>'); return; }
    const why = `${issue.priority === 'critical' ? 'It is critical and has' : 'It has'} waited ${longWait(issue)}. ${issue.live === 'review' ? 'Nobody has reviewed it yet.' : 'It is reviewed, but no crew has it yet.'}`;
    repaint(needsCard, `<p class="needs__head"><span>Needs someone, ${list.indexOf(issue) + 1} of ${list.length}</span><span class="needs__tag" data-state="${issue.live}">${esc(Pins.stateText({ status: issue.live, late: issue.late }))}</span></p>
      <div aria-live="polite"><h2 class="needs__title" id="needs-title">${esc(issue.info.label)}</h2><p class="needs__place">${esc(issue.street)}, <bdi>${esc(issue.code)}</bdi></p><p class="needs__why">${why}</p></div>
      <div class="needs__go"><button class="btn btn--primary" type="button" data-needs="open">Open the report</button>${list.length > 1 ? `<button class="btn btn--outline" type="button" data-needs="next">Next ${icon('next', 16)}</button>` : ''}</div>`);
  }
  needsCard.addEventListener('click', (e) => {
    const go = e.target.closest('[data-needs]')?.dataset.needs; if (!go) return;
    if (go === 'open') { openReport(needed()); return; }
    const list = needing(), next = list[(list.indexOf(needed()) + 1) % list.length];
    needsRef = next.ref; state.follow = null;
    syncNeeds(); syncPins(); focusOn(next.x, next.z, 24);
    needsCard.querySelector('[data-needs="next"]')?.focus({ preventScroll: true });
  });

  // --- Light over the city: the real sun of this city and this minute, or a time you choose for this visit ----
  const [LAT, LNG] = DB.center ?? [31.95, 35.93], clock12 = new Intl.DateTimeFormat('en-US', { timeZone: 'Asia/Amman', hour: 'numeric', minute: '2-digit' });
  const say = (time) => clock12.format(time).toLowerCase();
  const clockNow = () => state.at ?? Date.now();      // state.at is only set by tests
  const minutesOf = (time) => { const t = new Date(time + 3 * 3600000); return t.getUTCHours() * 60 + t.getUTCMinutes(); };      // Jordan stays on UTC+3 all year
  const midnight = (now) => now - minutesOf(now) * 60000 - now % 60000;
  const SEEN = {   // the sun of today at each choice; at night it is well under the horizon
    day: (t) => sunAt(t.noon, LAT, LNG),
    sunset: (t) => ({ alt: 6, az: sunAt(t.set, LAT, LNG).az }),
    night: (t) => ({ alt: -14, az: sunAt(t.set, LAT, LNG).az + 20 }),
  };
  // Windows go dark one by one from ten in the evening, and the first ones light up again before dawn.
  const awake = (h) => (h >= 22 ? 1 - (h - 22) * 0.36 : h < 1 ? 0.28 - h * 0.13 : h < 4.5 ? 0.15 : h < 6.5 ? 0.15 + (h - 4.5) * 0.25 : 1);
  let goal = null;
  function aimLight() {
    const now = clockNow(), times = sunTimes(midnight(now), LAT, LNG), h = minutesOf(now) / 60, live = state.light === 'now';
    goal = live ? { ...sunAt(now, LAT, LNG), homes: awake(h) } : { ...SEEN[state.light](times), homes: 1 };
    engine.clock = minutesOf(now);
    const quiet = live && (h >= 23 || h < 5.5);
    if (quiet !== state.quiet) { state.quiet = quiet; engine.people.setBusy(quiet ? 0.35 : 1); traffic.setDensity(quiet ? Math.ceil(CARS * 0.4) : CARS); }
    const next = now < times.rise ? `Sunrise ${say(times.rise)}` : now < times.set ? `Sunset ${say(times.set)}` : `Sunrise ${say(sunTimes(midnight(now) + 86400000, LAT, LNG).rise)}`;
    if ($('#light-sun').textContent !== next) $('#light-sun').textContent = next;
  }
  function setLight(name) {
    state.light = name;
    document.querySelectorAll('[data-light]').forEach((b) => b.setAttribute('aria-pressed', String(b.dataset.light === name)));
    aimLight();
  }
  document.querySelectorAll('[data-light]').forEach((b) => b.addEventListener('click', () => setLight(b.dataset.light)));
  setLight('now');
  // The sun moves to its goal in about a second and then rests; with reduced motion it is there at once.
  function moveLight(dt) {
    const now = engine.daylight, k = motionQuery.matches || dt === 0 ? 1 : 1 - Math.exp(-dt * 3);
    const alt = goal.alt - now.alt, az = goal.az - now.az, homes = goal.homes - now.homes;
    if (Math.abs(alt) < 0.02 && Math.abs(az) < 0.02 && Math.abs(homes) < 0.004) return;
    engine.setSun(now.alt + alt * k, now.az + az * k, now.homes + homes * k);
  }
  engine.onSky((sky) => { app.style.setProperty('--sky-top', sky.top); app.style.setProperty('--sky-bottom', sky.bottom); });

  // --- Drawer -------------------------------------------------------------------------------------
  let lastFocus = null, refresh = null;
  // The panels are redrawn on a timer: only touch the page when something really changed, or a click that lands
  // between two redraws is lost.
  const repaint = (el, html) => { const next = document.createElement('template'); next.innerHTML = html; if (next.innerHTML !== el.innerHTML) el.innerHTML = html; };
  function showDrawer({ eyebrow, title, iconId, body, foot }) {
    if (drawer.hidden) lastFocus = document.activeElement;
    $('#drawer-eyebrow').textContent = eyebrow;
    $('#drawer-title').textContent = title;
    $('#drawer-icon').innerHTML = icon(iconId, 22);
    $('#drawer-body').innerHTML = body;
    $('#drawer-foot').innerHTML = foot || '';
    drawer.hidden = false; app.classList.add('has-drawer');
    $('#city-brief').hidden = true;
    syncPins();
    $('#drawer-title').focus({ preventScroll: true });
  }
  function closeDrawer() {
    drawer.hidden = true; app.classList.remove('has-drawer'); refresh = null; state.open = null; state.follow = null;
    labels.forEach((it) => it.el.classList.remove('is-active'));
    rig.set({ sx: shiftX() });
    (lastFocus && document.contains(lastFocus) ? lastFocus : canvas).focus({ preventScroll: true });
  }
  $('#drawer-close').addEventListener('click', closeDrawer);
  const fullLink = (info) => `<a class="btn btn--outline btn--sm" href="${info.href}">Open full page ${icon('next', 16)}</a>`;
  const stat = (label, value, note = '') => `<div class="d-stat"><span>${esc(label)}</span><strong>${esc(value)}</strong>${note ? `<small>${esc(note)}</small>` : ''}</div>`;

  const RENDER = {
    hall: () => {
      const k = DB.kpi, F = DB.figures;
      const open = state.escalations.map((e) => `<li class="d-card d-card--alert"><p class="d-card__title">${esc(e.title)} <span class="mono"><bdi>${esc(e.code)}</bdi></span></p><p>“${esc(e.quote)}”</p><p class="d-muted">${esc(e.who)} · ${ago(e.minutes)}</p>${canAct ? `<div class="d-actions"><button class="btn btn--primary btn--sm" type="button" data-act="decide" data-id="${e.id}">Decide</button></div>` : ''}</li>`).join('');
      const done = state.decisions.map((d) => `<li class="d-card d-card--done"><p class="d-card__title">${esc(d.title)} <span class="chip chip--resolved">Decided ${esc(d.at)}</span></p><p>${esc(d.choice)}</p><p class="d-muted">“${esc(d.note)}”</p></li>`).join('');
      return `<div class="d-stats">${stat('Open incidents', k.open)}${stat('Avg fix time', k.response, 'last 30 days')}${stat('On time', k.sla, 'last 30 days')}${stat('Satisfaction', k.rating)}</div>
        <div class="d-stats d-stats--3">${stat('To review', String(F.toReview ?? 0))}${stat('Waiting for a crew', String(F.waiting ?? 0))}${stat('Late jobs', String(F.overdueJobs ?? 0))}</div>
        <section class="d-section"><h3 class="d-h">Escalated to you</h3>${open ? `<ul class="d-list">${open}</ul>` : '<p class="d-empty">Nothing is waiting for you. Supervisors send work orders here when they need a decision.</p>'}</section>
        ${done ? `<section class="d-section"><h3 class="d-h">Decided now</h3><ul class="d-list">${done}</ul></section>` : ''}`;
    },
    triage: () => {
      const rows = openIssues().sort((a, b) => unassigned(b) - unassigned(a) || waited(b) - waited(a)).map((i) => {
        const action = unassigned(i) && canAssign
          ? `<button class="btn btn--primary btn--sm" type="button" data-act="assign" data-id="${i.id}">Assign</button>`
          : `<span class="chip ${unassigned(i) ? 'chip--progress' : 'chip--assigned'}">${esc(live.crewOf(i)?.code ?? 'No crew')}</span>`;
        return `<li class="d-row"><button class="d-row__main" type="button" data-report="${i.id}"><strong>${esc(i.info.label)}${i.priority ? ` · ${esc(PRIORITY[i.priority])}` : ''}</strong><span>${esc(i.street)}, <bdi>${esc(i.code)}</bdi></span><span>${esc(live.reportText(i))}${lateText(i)}, ${waitText(i)}</span></button>${action}</li>`;
      }).join('');
      return `<p class="d-lede">${canAssign ? 'Give each waiting report to a free crew. Reject or merge one on Review and assign.' : 'The reviewer gives reports to crews. You see where each one stands.'}</p>
        <section class="d-section"><h3 class="d-h">Open reports</h3>${rows ? `<ul class="d-list">${rows}</ul>` : '<p class="d-empty">No report is open.</p>'}</section>`;
    },
    depot: () => {
      const rows = live.crews.map((c) => `<li class="d-row"><span class="d-row__main"><strong><span class="crew-code" data-type="${c.type}">${esc(c.code)}</span>${esc(c.name)}</strong><span>${esc(c.truck)}, ${esc(live.crewStatus(c)).replace(/^./, (x) => x.toLowerCase())}</span></span><button class="btn btn--outline btn--sm" type="button" data-follow="${c.id}" aria-pressed="${state.follow === c}">${state.follow === c ? 'Following' : 'Follow'}</button></li>`).join('');
      const free = live.crews.filter((c) => !isBusy(c)).length;
      return `<div class="d-stats d-stats--3">${stat('Crews', String(live.crews.length))}${stat('Free', String(free))}${stat('On a job', String(live.crews.length - free))}</div>
        <section class="d-section"><h3 class="d-h">Crews</h3>${rows ? `<ul class="d-list">${rows}</ul>` : '<p class="d-empty">This city has no crew yet.</p>'}</section>
        <p class="d-lede">Status is what each team leader last pressed. No vehicle sends GPS, so a crew’s place on the streets is illustrative. A crew without a vehicle is shown on foot. The other cars are only scenery.</p>`;
    },
    clock: () => {
      const late = state.orders.filter((o) => o.status === 'late').length;
      const rows = state.orders.map((o) => `<li class="d-row"><span class="d-row__main"><strong>${esc(o.title)}</strong><span>${esc(o.area || 'No area')}, ${esc(o.crew)}, <bdi>${esc(o.code)}</bdi></span><span>${o.status === 'extended' ? `Extended to ${esc(o.due)}, ${esc(REASON[o.reason] ?? o.reason)}` : `${o.status === 'late' ? 'Was due' : 'Due'} ${esc(o.due)}`}</span></span>${o.status === 'extended' ? '<span class="chip chip--resolved">Extended</span>' : canAct ? `<button class="btn btn--outline btn--sm" type="button" data-act="extend" data-id="${o.id}">More time</button>` : ''}</li>`).join('');
      const CHIP = { critical: 'chip--critical', high: 'chip--progress' };
      const targets = DB.targets.map((t) => `<tr><td><span class="chip ${CHIP[t.priority] ?? ''}">${esc(PRIORITY[t.priority] ?? t.priority)}</span></td><td>${esc(t.respond)}</td><td>${esc(t.fix)}</td></tr>`).join('');
      return `<div class="d-stats">${stat('On time', DB.kpi.sla, 'last 30 days')}${stat('Late or due in 6 h', String(state.orders.length), late ? `${late} already late` : 'none late')}</div>
        <section class="d-section"><h3 class="d-h">Due soon or late</h3>${rows ? `<ul class="d-list">${rows}</ul>` : '<p class="d-empty">No job is late or due in the next 6 hours.</p>'}</section>
        ${targets ? `<section class="d-section"><h3 class="d-h">Targets by priority</h3><table class="d-table"><thead><tr><th scope="col">Priority</th><th scope="col">Respond</th><th scope="col">Fix</th></tr></thead><tbody>${targets}</tbody></table></section>` : ''}`;
    },
    observatory: () => `<button class="btn ${state.layers.heat ? 'btn--outline' : 'btn--primary'} btn--sm" type="button" data-toggle-heat aria-pressed="${state.layers.heat}">${state.layers.heat ? 'Hide the heat layer' : 'Show the heat layer on the city'}</button>
        <p class="d-lede">The heat layer marks the open reports. Their place on the streets is illustrative.</p>
        <section class="d-section"><h3 class="d-h">Busiest areas, last ${DB.days} days</h3>${DB.hotspots.length ? `<ul class="d-list">${DB.hotspots.map((h) => `<li class="d-row"><span class="d-row__main"><strong>${esc(h.name)}</strong><span>${h.reports} report${h.reports === 1 ? '' : 's'}</span></span></li>`).join('')}</ul>` : '<p class="d-empty">No reports in this period yet.</p>'}</section>`,
    community: () => state.proposals.length ? `<ul class="d-list">${state.proposals.map((p) => {
        const bars = p.results.map((r) => `<div class="bar"><span>${esc(r.label)}</span><strong>${r.pct}%</strong><i class="bar__fill" data-p="${Math.round(r.pct / 10) * 10}"></i></div>`).join('');
        const chip = p.state === 'cancelled' ? '<span class="chip chip--closed chip--plain"><svg class="icon" width="13" height="13" aria-hidden="true"><use href="#i-block"/></svg>Cancelled</span>' : p.state === 'decided' ? `<span class="chip chip--resolved">Decided: ${esc(p.decision?.choice ?? '')}</span>` : p.state === 'closed' ? '<span class="chip chip--progress">Ready for your decision</span>' : '<span class="chip chip--assigned">Open</span>';
        const meta = p.state === 'cancelled' ? `Cancelled ${esc(p.ended.on)} · no result` : p.state === 'open' ? `Closes ${esc(p.closes)} · results after voting closes` : `Closed ${esc(p.closes)} · ${p.votes.toLocaleString('en')} vote${p.votes === 1 ? '' : 's'}`;
        return `<li class="d-card"><p class="d-card__title">${esc(p.q)} ${chip}</p>${p.state === 'open' ? '' : p.state === 'cancelled' ? `<p class="d-muted">${p.results.map((r) => esc(r.label)).join(' / ')}</p>` : bars}<p class="d-muted">${meta}</p>${p.ended ? `<p class="d-muted">${p.state === 'cancelled' ? 'The reason' : 'It ended early'}: ${esc(p.ended.reason)}</p>` : ''}${p.state === 'decided' && p.decision ? `<p class="d-muted">“${esc(p.decision.message)}”</p>` : ''}${p.state === 'closed' && canAct ? `<div class="d-actions"><button class="btn btn--primary btn--sm" type="button" data-act="decision" data-id="${p.id}">Post decision</button></div>` : ''}</li>`;
      }).join('')}</ul>` : '<p class="d-empty">No proposals yet. Publish one to ask residents to vote.</p>',
    home: () => {
      const V = DB.volunteers;
      return `<div class="d-stats">${stat('Signed the rules', String(V.ready))}${stat('Hours given', String(V.hours))}${stat('People who helped', String(V.people))}${stat('New offers', String(V.newOffers))}</div>
        <section class="d-section"><h3 class="d-h">Your volunteer ads</h3>${V.ads.length ? `<ul class="d-list">${V.ads.map((a) => `<li class="d-row"><span class="d-row__main"><strong>${esc(a.title)}</strong><span>${esc(a.when)} · ${a.filled} of ${a.spots} places</span></span><span class="chip ${a.full || !a.open ? '' : 'chip--resolved'}">${!a.open ? 'Ended' : a.full ? 'Full' : 'Open'}</span></li>`).join('')}</ul>` : '<p class="d-empty">No ads yet.</p>'}</section>
        <p class="d-lede">Volunteering is free. Nobody pays or is paid, and it never moves a report up the queue.</p>`;
    },
    vault: () => {
      // Spent is of every department. The budget and what is left are only of those that have one.
      const D = state.departments, sum = (list, f) => list.reduce((s, d) => s + f(d), 0), planned = D.filter((d) => d.budget !== null), none = D.filter((d) => d.budget === null);
      const spent = sum(D, (d) => d.spent), without = sum(none, (d) => d.spent), budget = sum(planned, (d) => d.budget), left = budget - spent + without;
      const pct = (a, b) => (b > 0 ? Math.round((100 * a) / b) : 0);
      const rows = D.map((d) => { if (d.budget === null) return `<li class="d-row"><span class="d-row__main"><strong>${esc(d.name)}</strong><span>No budget yet · ${JOD(d.spent)} spent already</span></span></li>`; const used = pct(d.spent, d.budget), over = d.spent > d.budget; return `<li class="d-row"><span class="d-row__main"><strong>${esc(d.name)}</strong><span>${over ? `${JOD(d.spent - d.budget)} over its budget of ${JOD(d.budget)}` : `${JOD(d.budget - d.spent)} left of ${JOD(d.budget)}`} · ${used}% used</span><span class="meter ${used >= 90 ? 'meter--bad' : used >= 80 ? 'meter--warn' : ''}"><i data-p="${Math.min(100, Math.round(used / 10) * 10)}"></i></span></span>${canAct ? `<button class="btn btn--outline btn--sm" type="button" data-act="budget" data-id="${d.id}">Move</button>` : ''}</li>`; }).join('');
      const log = state.budgetLog.map((b) => `<li class="d-row"><span class="d-row__main"><strong>${JOD(b.amount)} from ${esc(b.from)} to ${esc(b.to)}</strong><span>${esc(b.reason)} · ${esc(b.at)}</span></span><span class="chip chip--resolved">Moved</span></li>`).join('');
      return `<div class="d-stats">${stat(`Spent in ${DB.finance.year}`, JOD(spent), without ? `${JOD(without)} by departments without a budget` : planned.length ? `${pct(spent, budget)}% of the budget` : 'No budget yet')}${planned.length ? stat(left < 0 ? 'Over the budget' : 'Budget left', JOD(Math.abs(left)), none.length ? 'Only of departments with a budget' : '') : ''}</div>
        <section class="d-section"><h3 class="d-h">Departments</h3>${rows ? `<ul class="d-list">${rows}</ul>` : '<p class="d-empty">This city has no departments yet.</p>'}</section>
        ${log ? `<section class="d-section"><h3 class="d-h">Moved now</h3><ul class="d-list">${log}</ul></section>` : ''}`;
    },
    archive: () => {
      const rows = DB.live.reports.filter((r) => r.municipalityId === DB.cityId && r.status === 'fixed').slice(0, 8).map((r) => `<li class="d-row"><span class="d-row__main"><strong>${esc(r.title)}</strong><span>${esc(r.ref)} · ${esc(r.place)}</span></span><span class="chip chip--resolved">Fixed</span></li>`).join('');
      return `<div class="d-stats">${stat('Closed, 30 days', String(DB.figures.closedLast30Days ?? '-'))}${stat('Ratings, 30 days', String(DB.figures.ratings ?? '-'))}</div>
        <section class="d-section"><h3 class="d-h">Closed this week</h3>${rows ? `<ul class="d-list">${rows}</ul>` : '<p class="d-empty">Nothing was closed this week.</p>'}</section>`;
    },
    map: () => '<p class="d-lede">The public map shows residents every report in their area, without names. It opens in the classic view.</p>',
  };
  // The main action of each building sits in the drawer footer, next to Open full page.
  // The super admin looks only: the actions that change real data are left out for them.
  const FOOT_ACT = { ...(canAct ? { community: ['proposal', 'Publish a proposal'], home: ['ad', 'Post a volunteer ad'], vault: ['budget', 'Move budget'] } : {}) };
  if (!canAct) document.querySelectorAll('#new-menu [data-action="ad"], #new-menu [data-action="proposal"], #new-menu [data-action="budget"]').forEach((b) => b.closest('li').remove());
  const rerender = (id) => { if (state.open === id) $('#drawer-body').innerHTML = RENDER[id](); };

  function openPlace(id, o = {}) {
    const info = PLACES[id], place = placeOf(id); if (!info) return;
    state.open = id;
    labels.forEach((it, key) => it.el.classList.toggle('is-active', key === id));
    const act = FOOT_ACT[id], foot = `${act ? `<button class="btn btn--primary btn--sm" type="button" data-act="${act[0]}">${icon('plus', 16)}${esc(act[1])}</button>` : ''}${fullLink(info)}`;
    const render = () => showDrawer({ eyebrow: info.name, title: info.page, iconId: info.icon, body: RENDER[id](), foot });
    render();
    refresh = ['triage', 'depot', 'hall', 'archive'].includes(id) ? () => { if (modal.open) return; if (!drawer.contains(document.activeElement) || document.activeElement === $('#drawer-title')) { repaint($('#drawer-body'), RENDER[id]()); } } : null;
    if (o.fly !== false && place) focusOn(place.center.x, place.center.z, 30);
    else rig.set({ sx: shiftX() });
  }
  function openReport(issue) {
    state.open = `report:${issue.id}`;
    labels.forEach((it) => it.el.classList.remove('is-active'));
    const render = () => {
      if (issue.live === 'fixed') return `<p class="d-lede">Fixed and closed. It is in the Records Office.</p>`;
      const crew = live.crewOf(issue);
      const action = unassigned(issue) && canAssign
        ? `<div class="d-actions"><button class="btn btn--primary btn--sm" type="button" data-act="assign" data-id="${issue.id}">Assign a crew</button></div>`
        : unassigned(issue) ? '<p class="d-empty">No crew yet. The reviewer assigns it.</p>'
          : crew ? `<p class="d-lede">${esc(crew.name)} · ${esc(live.crewStatus(crew))}</p>` : '';
      return `<div class="d-stats">${stat('Status', live.reportText(issue))}${stat('Priority', PRIORITY[issue.priority] || 'Not set')}${stat('Street', issue.street)}${stat('Reported', `${waitText(issue)} ago`)}</div>${action}`;
    };
    showDrawer({ eyebrow: issue.code, title: issue.info.label, iconId: 'dispatch', body: render(), foot: `<a class="btn btn--outline btn--sm" href="/admin/review-assign">Open Review and assign ${icon('next', 16)}</a>` });
    refresh = () => { if (modal.open) return; if (!drawer.contains(document.activeElement) || document.activeElement === $('#drawer-title')) repaint($('#drawer-body'), render()); };
    focusOn(issue.x, issue.z, 24);
  }

  // Actions inside the drawer
  $('#drawer-body').addEventListener('click', (e) => {
    const t = e.target.closest('button'); if (!t) return;
    if (t.dataset.act) ACT[t.dataset.act](t.dataset.id);
    else if (t.dataset.report) { const issue = issues.list.find((i) => i.id === Number(t.dataset.report)); if (issue) openReport(issue); }
    else if (t.dataset.follow) {
      const crew = live.crews.find((c) => c.id === Number(t.dataset.follow));
      state.follow = state.follow === crew ? null : crew;
      if (state.follow && crew.van.hidden) { const d = placeOf('depot'); focusOn(d.center.x, d.center.z, 26); }
      $('#drawer-body').innerHTML = RENDER.depot();
    } else if (t.dataset.go) openPlace(t.dataset.go);
    else if (t.hasAttribute('data-toggle-heat')) { setLayer('heat', !state.layers.heat); $('#drawer-body').innerHTML = RENDER.observatory(); $('#drawer-body [data-toggle-heat]').focus(); }
  });

  // --- Glass popup: every action taken from the city -----------------------------------
  const modal = $('#city-modal'), mform = $('#modal-form');
  let modalHandler = null, modalReturn = null;
  const fieldErr = (name) => `<p class="field__error" id="err-${name}"></p>`;
  const fText = (name, label, o = {}) => `<div class="field"><label class="field__label" for="m-${name}">${esc(label)}</label><input class="input" id="m-${name}" name="${name}" type="${o.type || 'text'}" ${o.attrs || ''} value="${esc(o.value ?? '')}" placeholder="${esc(o.ph || '')}" aria-describedby="err-${name}${o.hint ? ` hint-${name}` : ''}">${o.hint ? `<p class="field__hint" id="hint-${name}">${esc(o.hint)}</p>` : ''}${fieldErr(name)}</div>`;
  const fArea = (name, label, o = {}) => `<div class="field"><label class="field__label" for="m-${name}">${esc(label)}</label><textarea class="textarea" id="m-${name}" name="${name}" rows="3" placeholder="${esc(o.ph || '')}" aria-describedby="err-${name}${o.hint ? ` hint-${name}` : ''}"></textarea>${o.hint ? `<p class="field__hint" id="hint-${name}">${esc(o.hint)}</p>` : ''}${fieldErr(name)}</div>`;
  const fSelect = (name, label, options, o = {}) => `<div class="field"><label class="field__label" for="m-${name}">${esc(label)}</label><select class="input select" id="m-${name}" name="${name}" aria-describedby="err-${name}">${o.placeholder ? `<option value="">${esc(o.placeholder)}</option>` : ''}${options.map(([v, t]) => `<option value="${esc(v)}" ${String(v) === String(o.value) ? 'selected' : ''}>${esc(t)}</option>`).join('')}</select>${fieldErr(name)}</div>`;
  const fOpts = (name, legend, items, o = {}) => `<fieldset class="opts${o.cols === 2 ? ' opts--2' : ''}" id="opts-${name}" aria-describedby="err-${name}"><legend>${esc(legend)}</legend>${items.map((i) => `<label class="opt"><input type="radio" name="${name}" value="${esc(i.value)}" ${i.checked ? 'checked' : ''} ${i.disabled ? 'disabled' : ''}><span>${esc(i.label)}${i.sub ? `<small>${esc(i.sub)}</small>` : ''}${i.warn ? `<small class="opt__warn">${esc(i.warn)}</small>` : ''}</span></label>`).join('')}</fieldset>${fieldErr(name)}`;
  const fCheck = (name, label, checked = true) => `<label class="check"><input type="checkbox" name="${name}" ${checked ? 'checked' : ''}> ${esc(label)}</label>`;
  const note = (html) => `<p class="m-note">${html}</p>`;

  function openModal({ eyebrow, title, iconId, body, submit = 'Save', onSubmit }) {
    if (!modal.open) modalReturn = document.activeElement;
    closeNewMenu();
    $('#modal-eyebrow').textContent = eyebrow;
    $('#modal-title').textContent = title;
    $('#modal-icon').innerHTML = icon(iconId, 22);
    $('#modal-body').innerHTML = body;
    $('#modal-error').textContent = '';
    $('#modal-submit').textContent = submit;
    modalHandler = onSubmit;
    if (!modal.open) modal.showModal();
    ($('#modal-body').querySelector('input:not([disabled]):not([type="checkbox"]), select, textarea') || $('#modal-submit')).focus();
  }
  const closeModal = () => { if (modal.open) modal.close(); };
  modal.addEventListener('close', () => { modalHandler = null; if (modalReturn && document.contains(modalReturn)) modalReturn.focus({ preventScroll: true }); });
  modal.querySelectorAll('[data-modal-close]').forEach((b) => b.addEventListener('click', closeModal));
  modal.addEventListener('click', (e) => { if (e.target === modal) closeModal(); });
  function clearErr(el) {
    const name = el?.name; if (!name) return;
    mform.querySelectorAll(`[name="${name}"], #opts-${name}`).forEach((x) => x.removeAttribute('aria-invalid'));
    const err = $(`#err-${name}`); if (err) err.textContent = '';
    $('#modal-error').textContent = '';
  }
  mform.addEventListener('input', (e) => clearErr(e.target));
  mform.addEventListener('change', (e) => clearErr(e.target));
  mform.addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!modalHandler) { closeModal(); return; }
    const data = new FormData(mform), errors = [], submit = $('#modal-submit');
    const v = {
      get: (n) => (data.get(n) ?? '').toString().trim(), on: (n) => data.has(n),
      fail: (n, msg) => errors.push([n, msg]), get ok() { return errors.length === 0; },
      error: (msg) => { $('#modal-error').textContent = msg; },
    };
    // A handler that saves on the server is async; the button waits so one press sends once.
    submit.disabled = true;
    let result;
    try { result = await modalHandler(v); } finally { submit.disabled = false; }
    if (errors.length) {
      for (const [n, msg] of errors) {
        const group = $(`#opts-${n}`), el = group || mform.elements[n];
        if (el?.setAttribute) el.setAttribute('aria-invalid', 'true');
        const err = $(`#err-${n}`); if (err) err.textContent = msg;
      }
      const first = errors[0][0];
      ($(`#opts-${first} input:not([disabled])`) || mform.elements[first])?.focus?.();
      return;
    }
    if (result === false) return;
    closeModal();
  });

  const PRIORITY = { critical: 'Critical', high: 'High', medium: 'Medium', low: 'Low' };
  const PRIORITY_OPTS = Object.entries(PRIORITY);

  const ACT = {
    // Decide an escalation: the same POST as the classic dashboard.
    decide(id) {
      const e = state.escalations.find((x) => x.id === Number(id)); if (!e || !canAct) return;
      const CH = { move_crew: 'Move a crew here', call_help: 'Call in outside help', overtime: 'Approve overtime', extend: 'Extend the deadline by 24 hours', send_crew: 'Send another crew' };
      openModal({
        eyebrow: `Escalation · ${e.code}`, title: e.title, iconId: 'hall', submit: 'Send decision',
        body: note(`“${esc(e.quote)}”<br><strong>${esc(e.who)}</strong> · ${ago(e.minutes)}`)
          + fOpts('choice', 'Your decision', [
            { value: 'move_crew', label: 'Move a crew here', sub: 'The supervisor moves one of their crews' },
            { value: 'send_crew', label: 'Send another crew', sub: 'A second crew joins the job' },
            { value: 'call_help', label: 'Call in outside help', sub: 'For example the water authority with a jetter tanker' },
            { value: 'overtime', label: 'Approve overtime', sub: 'The crew on site stays until it is done' },
            { value: 'extend', label: 'Extend the deadline', sub: '24 more hours for this work order' },
          ])
          + fArea('note', 'Message to the supervisor', { ph: 'Move Crew 6 over after lunch and keep me posted.', hint: 'The supervisor sees it on the Deadlines page.' }),
        async onSubmit(v) {
          const c = v.get('choice'), msg = v.get('note');
          if (!c) v.fail('choice', 'Choose what happens next.');
          if (msg.length < 5) v.fail('note', 'Write a short message for the supervisor.');
          if (!v.ok) return;
          // "Extend" moves the deadline 24 hours past whichever is later: the order's deadline or now (sent as UTC).
          const order = state.orders.find((o) => o.code === e.code);
          const base = Math.max(order ? Date.parse(`${String(order.dueAt).replace(/Z$/, '')}Z`) : 0, Date.now());
          const newDueAt = c === 'extend' ? new Date(base + 24 * 3600e3).toISOString().slice(0, 19) : undefined;
          const r = await post('/admin/dashboard/decide', { id: e.id, choice: c, message: msg, newDueAt });
          if (!r.ok) { v.error(r.error || 'The decision was not saved. Try again.'); return false; }
          state.escalations = state.escalations.filter((x) => x !== e);
          state.decisions.unshift({ id: e.id, title: e.title, choice: CH[c], note: msg, at: ammanNow() });
          updateEscalations(); toast(`Decision sent to ${e.who} · ${CH[c]}`, 'good'); rerender('hall');
        },
      });
    },
    // Give a report to a crew: the same POST as Review and assign, so the crew gets a real job.
    assign(id) {
      const issue = issues.list.find((i) => i.id === Number(id)); if (!issue || !canAssign || !unassigned(issue)) return;
      const crews = live.crews.filter((c) => c.dept === issue.dept), firstFree = crews.find((c) => !isBusy(c));
      openModal({
        eyebrow: `Assign · ${issue.code}`, title: `${issue.info.label} · ${issue.street}`, iconId: 'dispatch', submit: firstFree ? 'Send crew' : 'Close',
        body: note(`${esc(issue.dept)} · reported <strong>${waitText(issue)} ago</strong>`)
          + (crews.length
            ? fOpts('crew', 'Crew', crews.map((c) => ({ value: c.id, label: `${c.code} · ${c.name}`, sub: live.crewStatus(c), warn: c.vehicleNote, disabled: isBusy(c), checked: c === firstFree })))
            : '<p class="d-empty">No crew of this department yet.</p>')
          + (firstFree ? fSelect('priority', 'Priority', PRIORITY_OPTS, { value: issue.priority || 'medium' }) : ''),
        async onSubmit(v) {
          if (!firstFree) return;
          const teamId = Number(v.get('crew'));
          if (!teamId) { v.fail('crew', 'Choose a free crew.'); return; }
          const r = await post('/admin/review-assign/assign', { id: issue.dbId, teamId, priority: v.get('priority') });
          if (!r.ok) { v.error(r.error || 'The report was not assigned. Try again.'); return false; }
          await refreshLive();
          toast(r.message || 'The crew has the job', 'good');
          if (state.open === `report:${issue.id}`) openReport(issue); else rerender('triage');
        },
      });
    },
    // Extend a job's deadline: POST /admin/sla-orders/extend (the supervisor of the crew or a manager may).
    extend(id) {
      const o = state.orders.find((x) => x.id === Number(id)); if (!o || !canAct) return;
      const base = Math.max(Date.parse(`${String(o.dueAt).replace(/Z$/, '')}Z`), Date.now());
      const at = (h) => new Date(base + h * 3600e3);
      const label = (d) => new Intl.DateTimeFormat('en-GB', { timeZone: 'Asia/Amman', weekday: 'short', day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit', hour12: true }).format(d);
      const MORE = { '4h': 4, '1d': 24, '2d': 48 };
      openModal({
        eyebrow: `Clock Tower · ${o.code}`, title: `More time: ${o.title}`, iconId: 'clock', submit: 'Give more time',
        body: note(`${esc(o.area || 'No area')}, ${esc(o.crew)}<br>${o.status === 'late' ? 'Was due' : 'Due'} <strong>${esc(o.due)}</strong>`)
          + fOpts('more', 'New deadline', [{ value: '4h', label: '4 more hours', sub: label(at(4)) }, { value: '1d', label: '1 more day', sub: label(at(24)) }, { value: '2d', label: '2 more days', sub: label(at(48)) }])
          + fSelect('reason', 'Reason', Object.entries(REASON), { placeholder: 'Choose a reason' })
          + fCheck('tell', 'Tell the residents who follow this report'),
        async onSubmit(v) {
          const more = v.get('more'), reason = v.get('reason');
          if (!more) v.fail('more', 'Choose the new deadline.');
          if (!reason) v.fail('reason', 'Choose why it needs more time.');
          if (!v.ok) return;
          const due = at(MORE[more]);
          const r = await post('/admin/sla-orders/extend', { orderId: o.id, newDueAt: due.toISOString().slice(0, 19), reason, residentsTold: v.on('tell') });
          if (!r.ok) { v.error(r.error || 'The deadline was not moved. Try again.'); return false; }
          Object.assign(o, { due: label(due), status: 'extended', reason });
          toast(`${o.code} extended to ${o.due}${v.on('tell') ? ' · residents told' : ''}`, 'good'); rerender('clock');
        },
      });
    },
    // Post the decision on a closed vote: POST /admin/community/decide.
    decision(id) {
      const p = state.proposals.find((x) => x.id === Number(id)); if (!p || !canAct) return;
      const D = { go_ahead: 'Go ahead', not_now: 'Not now', change_plan: 'Change the plan' };
      openModal({
        eyebrow: 'Community Centre · vote closed', title: p.q, iconId: 'votes', submit: 'Post decision',
        body: `<div class="d-list">${p.results.map((x) => `<div class="bar"><span>${esc(x.label)}</span><strong>${x.pct}%</strong><i class="bar__fill" data-p="${Math.round(x.pct / 10) * 10}"></i></div>`).join('')}</div><p class="d-muted">${p.votes.toLocaleString('en')} vote${p.votes === 1 ? '' : 's'}</p>`
          + fOpts('decision', 'Your decision', [{ value: 'go_ahead', label: 'Go ahead', sub: 'It becomes work for the department' }, { value: 'not_now', label: 'Not now', sub: 'Residents see the reason' }, { value: 'change_plan', label: 'Change the plan', sub: 'Publish a new proposal later' }])
          + fArea('message', 'Message to the residents who voted', { ph: 'Thank you for voting. We will build the bike lane on the north side in spring.' }),
        async onSubmit(v) {
          const d = v.get('decision'), msg = v.get('message');
          if (!d) v.fail('decision', 'Choose your decision.');
          if (msg.length < 15) v.fail('message', 'Tell residents what happens next, in a sentence or two.');
          if (!v.ok) return;
          const r = await post('/admin/community/decide', { proposalId: p.id, choice: d, message: msg });
          if (!r.ok) { v.error(r.error || 'The decision was not posted. Try again.'); return false; }
          Object.assign(p, { state: 'decided', decision: { choice: D[d], message: msg } });
          toast(`Decision posted · ${p.votes.toLocaleString('en')} voters are told`, 'good'); rerender('community');
        },
      });
    },
    // Publish a proposal: POST /admin/community/publish. Voting closes at the end of the chosen day.
    proposal() {
      if (!canAct) return;
      openModal({
        eyebrow: 'Community Centre', title: 'Publish a proposal', iconId: 'votes', submit: 'Publish',
        body: fText('q', 'Question', { ph: 'Close Al-Bareed St to cars on Friday mornings?', hint: 'Ask one clear question residents can answer.' })
          + fSelect('days', 'Voting closes in', [['7', '7 days'], ['14', '14 days'], ['21', '21 days']], { value: '14' })
          + fText('c1', 'Choice 1', { ph: 'Yes' }) + fText('c2', 'Choice 2', { ph: 'No' }) + fText('c3', 'Choice 3 (optional)', { ph: 'Only in summer' })
          + note('Every resident of your city can vote. Results show after voting closes.'),
        async onSubmit(v) {
          const q = v.get('q'), c = ['c1', 'c2', 'c3'].map((n) => v.get(n));
          if (q.length < 10) v.fail('q', 'Write the question in a full sentence.');
          if (!c[0]) v.fail('c1', 'Add the first choice.');
          if (!c[1]) v.fail('c2', 'Add a second choice.');
          if (c[0] && c[1] && c[0].toLowerCase() === c[1].toLowerCase()) v.fail('c2', 'Each choice must be different.');
          if (!v.ok) return;
          const days = Number(v.get('days')), close = new Date(Date.now() + days * 864e5);
          const closesOn = new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Amman' }).format(close); // yyyy-mm-dd, Jordan date
          const question = q.endsWith('?') ? q : `${q}?`;
          const r = await post('/admin/community/publish', { question, closesOn, options: c.filter(Boolean) });
          if (!r.ok) { v.error(r.error || 'The proposal was not published. Try again.'); return false; }
          state.proposals.unshift({ id: 0, q: question, state: 'open', votes: 0, closes: close.toLocaleDateString('en-GB', { day: 'numeric', month: 'short' }), results: [], decision: null });
          toast(`Proposal published · residents can vote for ${days} days`, 'good');
          if (state.open === 'community') rerender('community'); else openPlace('community');
        },
      });
    },
    // Post a volunteer ad: POST /admin/volunteers/post. Times are Jordan time, as on the classic screen.
    ad() {
      if (!canAct) return;
      openModal({
        eyebrow: 'Volunteer Centre', title: 'Post a volunteer ad', iconId: 'hand', submit: 'Post ad',
        body: fText('title', 'What is the job', { ph: 'Clean the Bayt Ras school road' })
          + fOpts('kind', 'Kind of help', [{ value: 'work', label: 'Work support', sub: 'Time and hands', checked: true }, { value: 'resources', label: 'Resources support', sub: 'Lend a truck or tools' }], { cols: 2 })
          + `<div class="m-grid">${fText('starts', 'Starts', { type: 'datetime-local' })}${fText('ends', 'Ends (optional)', { type: 'datetime-local' })}</div>`
          + `<div class="m-grid">${fText('place', 'Where', { ph: 'Bayt Ras, by the girls’ school' })}${fText('spots', 'Places', { type: 'number', value: '12', attrs: 'min="1" max="200" inputmode="numeric"' })}</div>`
          + fText('bring', 'What to bring (optional)', { ph: 'Gloves and water. Tools are provided.' })
          + note('Shown to residents of <strong>every city</strong> on RoadNa. You accept or decline each applicant.'),
        async onSubmit(v) {
          const title = v.get('title'), starts = v.get('starts'), ends = v.get('ends'), where = v.get('place'), spots = Number(v.get('spots'));
          if (title.length < 6) v.fail('title', 'Describe the job in a few words.');
          if (!starts) v.fail('starts', 'Choose the day and time it starts.');
          if (ends && starts && ends <= starts) v.fail('ends', 'It must end after it starts.');
          if (!(spots >= 1 && spots <= 200)) v.fail('spots', 'Use a number from 1 to 200.');
          if (!where) v.fail('place', 'Add where to meet.');
          if (!v.ok) return;
          const r = await post('/admin/volunteers/post', { kind: v.get('kind') || 'work', title, place: where, details: v.get('bring') || undefined, spots: Math.round(spots), startsAt: starts, endsAt: ends || undefined });
          if (!r.ok) { v.error(r.error || 'The ad was not posted. Try again.'); return false; }
          const when = new Date(starts).toLocaleString('en-GB', { weekday: 'short', day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit', hour12: true });
          DB.volunteers.ads.unshift({ title, when, filled: 0, spots: Math.round(spots), open: true, full: false });
          toast('Ad posted · residents of every city can apply', 'good');
          if (state.open === 'home') rerender('home'); else openPlace('home');
        },
      });
    },
    // Move budget between departments: POST /admin/finance/transfer.
    budget(fromId) {
      const D = state.departments.filter((d) => d.budget !== null); if (!canAct) return;
      if (D.length < 2) { openModal({ eyebrow: 'Treasury', title: 'Move budget', iconId: 'finance', submit: 'Close', body: note(`Two departments need a budget for ${DB.finance.year} before money can move. Set budgets on the full Finance page.`), onSubmit() {} }); return; }
      const opts = D.map((d) => [d.id, `${d.name} · ${JOD(d.budget - d.spent)} left`]);
      const from0 = Number(fromId) || D[0].id, to0 = D.find((d) => d.id !== from0).id;
      openModal({
        eyebrow: 'Treasury', title: 'Move budget', iconId: 'finance', submit: 'Move budget',
        body: `<div class="m-grid">${fSelect('from', 'From', opts, { value: from0 })}${fSelect('to', 'To', opts, { value: to0 })}</div>`
          + fText('amount', 'Amount (JOD)', { type: 'number', ph: '10000', attrs: 'min="1" step="100" inputmode="numeric"' })
          + fArea('reason', 'Reason', { ph: 'Parks is on pace to go over budget; drainage has room after the dry autumn.' })
          + note('Only money not yet spent can move. The finance office sees every move.'),
        async onSubmit(v) {
          const from = D.find((d) => d.id === Number(v.get('from'))), to = D.find((d) => d.id === Number(v.get('to'))), amount = Number(v.get('amount')), reason = v.get('reason');
          if (from === to) v.fail('to', 'Choose a different department.');
          if (!(amount > 0)) v.fail('amount', 'Enter an amount in JOD.');
          else if (amount > from.budget - from.spent) v.fail('amount', `${from.name} has only ${JOD(from.budget - from.spent)} left.`);
          if (reason.length < 8) v.fail('reason', 'Say why the money moves.');
          if (!v.ok) return;
          const r = await post('/admin/finance/transfer', { fromDepartmentId: from.id, toDepartmentId: to.id, year: DB.finance.year, amount, reason });
          if (!r.ok) { v.error(r.error || 'The budget was not moved. Try again.'); return false; }
          from.budget -= amount; to.budget += amount;
          state.budgetLog.unshift({ amount, from: from.name, to: to.name, reason, at: ammanNow() });
          toast(`${JOD(amount)} moved from ${from.name} to ${to.name}`, 'good');
          if (state.open === 'vault') rerender('vault'); else openPlace('vault');
        },
      });
    },
  };

  // New: the quick actions menu in the top bar
  const newBtn = $('#new-btn'), newMenu = $('#new-menu');
  function closeNewMenu() { newMenu.hidden = true; newBtn.setAttribute('aria-expanded', 'false'); }
  newBtn.addEventListener('click', () => { const open = newMenu.hidden; newMenu.hidden = !open; newBtn.setAttribute('aria-expanded', String(open)); if (open) newMenu.querySelector('button').focus(); });
  newMenu.addEventListener('click', (e) => { const b = e.target.closest('[data-action]'); if (b) { closeNewMenu(); ACT[b.dataset.action](); } });
  document.addEventListener('click', (e) => { if (!newMenu.hidden && !e.target.closest('.city-new')) closeNewMenu(); });
  $('#drawer-foot').addEventListener('click', (e) => { const b = e.target.closest('[data-act]'); if (b) ACT[b.dataset.act](b.dataset.id); });

  // --- HUD, briefing, range, layers -----------------------------------------------------------
  function updateEscalations() {
    const n = state.escalations.length;
    document.querySelector('[data-kpi="escalated"]').textContent = String(n);
    $('#hud-escalated').closest('li').classList.toggle('is-clear', n === 0);
    syncLabels();
  }
  $('#hud-escalated').addEventListener('click', () => openPlace('hall'));
  $('#brief-close').addEventListener('click', () => { $('#city-brief').hidden = true; canvas.focus({ preventScroll: true }); });
  document.querySelectorAll('.city-brief [data-open]').forEach((b) => b.addEventListener('click', () => openPlace(b.dataset.open)));

  function setLayer(name, on) {
    state.layers[name] = on;
    document.querySelectorAll(`[data-layer="${name}"]`).forEach((b) => b.setAttribute('aria-pressed', String(on)));
    if (name === 'heat') { heat.visible = on; if (on) syncHeat(); }
    if (name === 'fixed') { daysSwitch.box.hidden = !on; syncGlows(); }
    if (name === 'reports') showGroups();
    if (name === 'labels') labels.forEach((it) => { it.hidden = !on; });
    if (name === 'names') { labels.forEach((it) => { it.w = 0; }); app.classList.toggle('all-names', on); if (on && !state.layers.labels) setLayer('labels', true); return; }
    app.classList.toggle(`no-${name}`, !on);
  }
  document.querySelectorAll('[data-layer]').forEach((b) => b.addEventListener('click', () => setLayer(b.dataset.layer, !state.layers[b.dataset.layer])));
  const daysSwitch = Pins.fixedDays((days) => { state.days = days; syncGlows(); });
  daysSwitch.box.hidden = true;
  daysSwitch.box.classList.add('fixed-days--float');
  $('#city-bars').prepend(daysSwitch.box);

  let nextIndex = 0;
  $('#next-report').addEventListener('click', () => {
    const open = openIssues().sort((a, b) => waited(b) - waited(a));
    if (!open.length) { toast('No open reports right now.', ''); return; }
    openReport(open[nextIndex++ % open.length]);
  });
  $('#rot-l').addEventListener('click', () => rig.rotate(-1));
  $('#rot-r').addEventListener('click', () => rig.rotate(1));
  $('#reset-view').addEventListener('click', () => { if (drawerOpen()) closeDrawer(); resetView(); });

  // Search: a place by name or page, or a report by its number.
  $('#city-search').addEventListener('submit', (e) => {
    e.preventDefault();
    const q = $('#city-q').value.trim().toLowerCase(), msg = $('#city-q-msg');
    if (!q) { msg.textContent = 'Type a place, a screen or a report number.'; return; }
    const placeId = Object.keys(PLACES).find((id) => PLACES[id].name.toLowerCase().includes(q) || PLACES[id].page.toLowerCase().includes(q) || PLACES[id].also?.includes(q));
    const num = q.replace(/[^0-9]/g, ''), issue = num && issues.list.find((i) => i.code.endsWith(num) && i.status !== 'fixed');
    if (issue) { msg.textContent = ''; openReport(issue); }
    else if (placeId) { msg.textContent = ''; openPlace(placeId); }
    else msg.textContent = `Nothing called “${$('#city-q').value.trim()}”. Try Treasury or a report number.`;
  });
  $('#city-q').addEventListener('input', () => { $('#city-q-msg').textContent = ''; });

  // --- Live activity feed --------------------------------------------------------------------
  function toast(text, tone) { pushFeed({ title: text, detail: '', tone }); }
  function pushFeed(ev) {
    const li = document.createElement('li');
    li.className = `feed-item${ev.tone ? ` feed-item--${ev.tone}` : ''}`;
    li.innerHTML = `<strong>${esc(ev.title)}</strong>${ev.detail ? `<span>${esc(ev.detail)}</span>` : ''}`;
    feed.prepend(li);
    while (feed.children.length > 3) feed.lastElementChild.remove();
    setTimeout(() => li.classList.add('is-old'), 7000);
  }
  live.on(pushFeed);

  // --- Pointer, wheel, touch and keyboard --------------------------------------------------------
  canvas.tabIndex = 0;
  const pointers = new Map();
  let drag = null, pinch = null;
  const dist2 = (a, b) => Math.hypot(a.x - b.x, a.y - b.y), ang2 = (a, b) => Math.atan2(b.y - a.y, b.x - a.x);
  canvas.addEventListener('pointerdown', (e) => {
    canvas.setPointerCapture(e.pointerId);
    pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (pointers.size === 1) drag = { x0: e.clientX, y0: e.clientY, x: e.clientX, y: e.clientY, button: e.button, moved: false };
    else if (pointers.size === 2) { const [a, b] = [...pointers.values()]; pinch = { d: dist2(a, b), a: ang2(a, b) }; drag = null; }
  });
  canvas.addEventListener('pointermove', (e) => {
    if (pointers.has(e.pointerId)) pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (pinch && pointers.size === 2) {
      const [a, b] = [...pointers.values()], d = dist2(a, b), an = ang2(a, b);
      rig.zoom(pinch.d / Math.max(1, d)); rig.goal.az -= an - pinch.a; pinch.d = d; pinch.a = an; state.follow = null; return;
    }
    if (drag) {
      const dx = e.clientX - drag.x, dy = e.clientY - drag.y;
      if (!drag.moved && Math.hypot(e.clientX - drag.x0, e.clientY - drag.y0) > 6) { drag.moved = true; canvas.classList.add('is-grabbing'); rig.stiffness = 14; state.follow = null; }
      if (drag.moved) { if (drag.button === 2 || e.shiftKey) rig.goal.az -= dx * 0.006; else rig.pan(dx, dy); }
      drag.x = e.clientX; drag.y = e.clientY;
      return;
    }
    if (e.pointerType === 'mouse') { const p = engine.pickPlace(e.clientX, e.clientY); canvas.classList.toggle('is-pointing', !!(p && PLACES[p.id])); }
  });
  const endPointer = (e) => {
    pointers.delete(e.pointerId);
    if (pointers.size < 2) pinch = null;
    if (drag && !drag.moved && e.type === 'pointerup' && drag.button === 0) {
      const p = engine.pickPlace(e.clientX, e.clientY);
      if (p && PLACES[p.id]) openPlace(p.id);
    }
    if (drag?.moved) rig.stiffness = 6;
    drag = null; canvas.classList.remove('is-grabbing');
  };
  canvas.addEventListener('pointerup', endPointer);
  canvas.addEventListener('pointercancel', endPointer);
  canvas.addEventListener('contextmenu', (e) => e.preventDefault());
  canvas.addEventListener('wheel', (e) => { e.preventDefault(); rig.zoom(Math.exp(Math.max(-60, Math.min(60, e.deltaY)) * 0.0022)); }, { passive: false });
  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape') { if (modal.open) return; if (!newMenu.hidden) { closeNewMenu(); newBtn.focus(); return; } const menu = document.querySelector('.places[open]'); if (menu) { menu.open = false; menu.querySelector('summary').focus(); return; } if (drawerOpen()) { closeDrawer(); return; } }
    if (e.target.closest('input, textarea, select, [contenteditable]')) return;
    if (e.target !== canvas && e.target !== document.body) return;
    const k = e.key;
    if (k === 'q' || k === 'Q') rig.rotate(-1);
    else if (k === 'e' || k === 'E') rig.rotate(1);
    else if (k === '+' || k === '=') rig.zoom(0.82);
    else if (k === '-' || k === '_') rig.zoom(1.22);
    else if (k === 'r' || k === 'R') resetView();
    else if (k.startsWith('Arrow')) { e.preventDefault(); rig.pan(k === 'ArrowLeft' ? 46 : k === 'ArrowRight' ? -46 : 0, k === 'ArrowUp' ? 46 : k === 'ArrowDown' ? -46 : 0); }
  });

  // --- Frame hooks --------------------------------------------------------------------------------
  function showClock() {
    const text = say(clockNow());
    if ($('#city-clock').textContent !== text) document.querySelectorAll('#city-clock, #light-now').forEach((el) => { el.textContent = text; });
  }
  let tick = 0;
  engine.onFrame((dt) => {
    moveLight(dt);
    if (state.follow && !state.follow.van.hidden) rig.focus({ x: state.follow.van.x, y: 0, z: state.follow.van.z });
    tick += dt;
    if (tick > 0.5) {
      tick = 0;
      syncPins(); syncTags(); syncGlows(); syncLabels(); syncNeeds(); if (heat.visible) syncHeat();
      showClock(); if (state.light === 'now' || engine.clock !== minutesOf(clockNow())) aimLight();
      refresh?.();
    }
  });
  // Labels never cover each other: nearer ones keep their place, the others step up a little. A name that finds no room
  // folds to its round icon; it never goes behind the bars over the map, where nobody could read it.
  const boxes = [], ROUND = 36, FARTHEST = 260;
  let walls = [], wallsAt = -1e9;
  function readWalls() {
    if (performance.now() - wallsAt < 1000) return;
    wallsAt = performance.now();
    const at = layer.getBoundingClientRect();
    walls = [...app.querySelectorAll('.city-top, .city-hud')].map((el) => el.getBoundingClientRect()).filter((r) => r.width)
      .map((r) => ({ x0: r.left - at.left, x1: r.right - at.left, y0: r.top - at.top, y1: r.bottom - at.top }));
  }
  // How far up (or down, below zero) a label of this width must go to stand free; null when that is too far or behind a bar.
  function liftOf(it, w, { down = false, farther = false } = {}) {
    const x0 = it.x - w / 2, x1 = it.x + w / 2;
    let dy = 0;
    for (let tries = 0; tries <= boxes.length + walls.length; tries++) {      // each step clears at least one box, so a free place is always found
      const y1 = it.y - dy, y0 = y1 - ROUND;
      const wall = dy ? walls.find((b) => x0 < b.x1 && x1 > b.x0 && y0 < b.y1 && y1 > b.y0) : null;
      if (!farther && Math.abs(dy) > FARTHEST || wall && !down) return null;
      if (wall) { dy = it.y - ROUND - wall.y1 - 4; continue; }
      const hit = boxes.find((b) => x0 < b.x1 + 4 && x1 > b.x0 - 4 && y0 < b.y1 + 3 && y1 > b.y0 - 3);
      if (!hit) return dy;
      dy = down ? it.y - ROUND - hit.y1 - 4 : it.y - hit.y0 + 4;      // one more than the gap above: exactly on it, a rounding error decided every frame anew
    }
    return dy;
  }
  let wasCompact = null;
  function declutter() {
    const compact = isPhone() || rig.cur.dist > 72;
    if (compact !== wasCompact) { wasCompact = compact; app.classList.toggle('is-compact', compact); }
    const shown = [...labels.values()].filter((it) => it.vis && !it.hidden).sort((a, b) => a.depth - b.depth);
    boxes.length = 0;
    readWalls();
    // The ringed pin stays clear: names step aside for it.
    const ringed = pins.get(selected());
    if (ringed?.vis && !ringed.hidden && !isPhone()) boxes.push({ x0: ringed.x - 20, x1: ringed.x + 20, y0: ringed.y - 58, y1: ringed.y });
    // A mark with a number is never under a name either.
    if (!isPhone()) for (const it of overlay.items) if (it.vis && !it.hidden && it.el.firstElementChild?.classList.contains('mgroup')) boxes.push({ x0: it.x - 27, x1: it.x + 31, y0: it.y - 31, y1: it.y + 27 });
    for (const it of shown) {
      // A name that is open only for the pointer never pushes the others: every label keeps its place while you point at it.
      const open = !isPhone() && (it.open || state.layers.names);
      if (open && !it.w) { it.el.classList.remove('is-tight'); it.tight = false; it.w = it.el.offsetWidth; }
      let w = open ? it.w : ROUND, dy = liftOf(it, w), tight = false;
      if (dy === null) { tight = open; w = ROUND; dy = liftOf(it, w) ?? liftOf(it, w, { down: true }) ?? liftOf(it, w, { down: true, farther: true }); }
      boxes.push({ x0: it.x - w / 2, x1: it.x + w / 2, y0: it.y - dy - ROUND, y1: it.y - dy });
      if (it.tight !== tight) { it.tight = tight; it.el.classList.toggle('is-tight', tight); }
      // Its own name: overlay.js adds it.dx and it.dy to the place itself (the marks use them), so a lift kept there would move the label twice.
      if (it.lift !== dy) { it.lift = dy; it.el.style.setProperty('--dy', `${-dy}px`); it.el.classList.toggle('is-lifted', dy > 0); }
    }
  }
  engine.afterFrame(() => { regroup(); overlay.update(); declutter(); });

  // --- Go -------------------------------------------------------------------------------------------
  buildPlacesList(openPlace);
  const motion = () => {
    // Reduced motion: the city still runs (crews still drive), but the camera never sweeps.
    rig.stiffness = motionQuery.matches ? 40 : 6;
    rig.set(overview(), motionQuery.matches);
  };
  motionQuery.addEventListener('change', motion);
  window.addEventListener('resize', () => { if (!state.open) rig.set(overview()); });
  const startView = overview();
  const swoop = !motionQuery.matches;
  rig.set(swoop ? { ...startView, dist: startView.dist * 1.35, az: (startView.az ?? 0) - 0.7, el: Math.min(1.3, startView.el + 0.2) } : startView, true);
  rig.update(0, false);
  rig.stiffness = swoop ? 1.4 : 40;
  engine.assemble(!swoop);
  engine.start();
  rig.set(startView);
  setTimeout(() => { rig.stiffness = motionQuery.matches ? 40 : 6; }, swoop ? 3000 : 0);
  moveLight(0); showClock();
  syncNeeds(); syncPins(swoop ? 3.3 : 0); syncTags(); syncGlows(); updateEscalations();
  app.dataset.state = 'ready';
  $('#city-loading').hidden = true;
  // Test and screenshot hook: drive frames even when the tab is hidden.
  window.RoadNaCity = { engine, live, setLight, sunAt: (time) => sunAt(time, LAT, LNG), needing, openPlace, openReport, closeDrawer, setLayer, act: ACT, closeModal, state };
}

start().catch((error) => { console.warn('City mode:', error); fallback(); });
