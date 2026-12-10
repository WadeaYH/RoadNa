// City mode (manager): the live 3D city is the dashboard and the navigation.
// Each municipal building opens a short version of a classic screen in a side drawer.
// The reports and crews in the model city come from a small simulation: nothing is stored or sent.
import * as THREE from '../../../shared/cityworld/three.js';
import { SIGN_TEXT } from '../../../shared/cityworld/textures.js';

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
  hall: { name: 'City Hall', page: 'Overview and escalations', icon: 'hall', href: '../dashboard/dashboard.html' },
  triage: { name: 'Dispatch', page: 'Review and assign', icon: 'dispatch', href: '../review-assign/review-assign.html' },
  depot: { name: 'Crew Depot', page: 'Crews and operations map', icon: 'truck', href: '../ops-map/ops-map.html' },
  clock: { name: 'Clock Tower', page: 'SLA and work orders', icon: 'clock', href: '../sla-orders/sla-orders.html' },
  observatory: { name: 'Data Observatory', page: 'Heatmap and forecast', icon: 'heat', href: '../heatmap/heatmap.html' },
  community: { name: 'Community Centre', page: 'Community votes', icon: 'votes', href: '../community/community.html' },
  home: { name: 'Volunteer Centre', page: 'Volunteer work', icon: 'hand', href: '../volunteers/volunteers.html' },
  vault: { name: 'Treasury', page: 'Finance', icon: 'finance', href: '../finance/finance.html' },
  archive: { name: 'Records Office', page: 'Archive', icon: 'archive', href: '../archive/archive.html' },
  map: { name: 'Map Centre', page: 'Public map', icon: 'map', href: '../../public/public-map/public-map.html' },
};
// Facade signs follow the manager's names for the buildings.
Object.assign(SIGN_TEXT, {
  triage: { title: 'Dispatch', sub: 'Review & assign', icon: 'alert', bg: '#087f80' },
  home: { title: 'VOLUNTEER CENTRE', icon: 'home', bg: '#5b3f8f', banner: true },
  vault: { title: 'Treasury', sub: 'Finance', icon: 'shield', bg: '#4f78a8' },
  archive: { title: 'Records Office', sub: 'Archive', icon: 'folder', bg: '#e0862f' },
  community: { title: 'Community Centre', sub: 'Votes', icon: 'megaphone', bg: '#4f9a6b' },
  observatory: { title: 'Data Observatory', sub: 'Heatmap', icon: 'heat', bg: '#087f80' },
});

// Sample numbers for the time range, the same figures as the classic dashboard.
const KPI = {
  today: { open: '128', response: '39.8 h', sla: '89.6%', rating: '4.4 / 5' },
  14: { open: '128', response: '41.3 h', sla: '91.4%', rating: '4.3 / 5' },
  30: { open: '128', response: '43.0 h', sla: '90.2%', rating: '4.3 / 5' },
};
const state = { escalations: [{ id: 'WO-1190', title: 'Storm drain overflowing near Irbid Camp', quote: 'Drainage Crew 3 is on the collapsed cover and this one is flooding the road.', who: 'Eng. Laila Haddad, drainage supervisor, 1 hour ago' }], layers: { reports: true, crews: true, heat: false, labels: true }, open: null, follow: null, fixedLog: [], decisions: [], budgetLog: [], placing: null,
  orders: [
    { id: 'WO-2026-0121', title: 'Streetlight cluster dark', area: 'Al-Andalus', crew: 'Lighting Crew 1', due: 'Late since 6:00 pm yesterday', due4h: 'Today, 2:00 pm', status: 'late' },
    { id: 'WO-2026-0109', title: 'Pothole near the school gate', area: 'Bayt Ras', crew: 'Roads Crew 2', due: 'Today, 1:00 pm', due4h: 'Today, 5:00 pm', status: 'risk' },
    { id: 'WO-2026-0118', title: 'Deep pothole in the right lane', area: 'Al-Nuzha', crew: 'Roads Crew 4', due: 'Today, 3:00 pm', due4h: 'Today, 7:00 pm', status: 'risk' },
  ],
  proposals: [
    { id: 'P-2', q: 'A bike lane on Al-Hashemi St?', area: 'Downtown', status: 'closed', votes: 2316, closes: 'Nov 3', results: [['Yes, build the bike lane', 58], ['No, keep both lanes', 31], ['Only at weekends', 11]] },
    { id: 'P-1', q: 'Plant shade trees along University St?', area: 'Al-Nuzha', status: 'open', votes: 412, closes: 'Nov 22', results: [['Yes', 0], ['No', 0]] },
  ] };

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
      import('../../../shared/cityworld/engine.js'), import('../../../shared/cityworld/sim.js'), import('../../../shared/cityworld/overlay.js'),
    ]);
  } catch (error) { console.warn('City mode:', error); fallback('The 3D city could not load. Every screen is still in the classic view.'); return; }
  const [{ createEngine }, { createSim, CREW_TYPES, CREW_FOR }, { createOverlay }] = mods;
  let engine;
  try { engine = await createEngine(canvas, { camera: { minDist: 12, maxDist: 150, elNear: 0.56, elFar: 0.95 } }); }
  catch (error) { console.warn('City mode:', error); fallback(); return; }
  const { world, rig, traffic, issues } = engine;
  const overlay = createOverlay(layer, engine);
  const baseTraffic = engine.quality === 'low' ? 10 : 16;
  const sim = createSim(engine, { clock: 9 * 60 + 40, baseTraffic, minutesPerSecond: 1 });
  traffic.spawnTraffic(baseTraffic);
  // Start the shift with work already on the streets.
  for (const t of ['pothole', 'light', 'pothole', 'trash', 'drain']) sim.addIssue(t);
  canvas.addEventListener('webglcontextlost', (e) => { e.preventDefault(); engine.stop(); fallback('The 3D view was interrupted. Every screen is still in the classic view.'); }, { once: true });

  const placeOf = (id) => world.places.find((p) => p.id === id);
  const fmt = (min) => `${String(Math.floor(min / 60) % 24).padStart(2, '0')}:${String(Math.floor(min % 60)).padStart(2, '0')}`;
  const waited = (issue) => Math.max(0, Math.round((sim.state.clock - (issue.reportedClock ?? issue.createdClock ?? sim.state.clock) + 1440) % 1440));

  // --- Camera framing ------------------------------------------------------------------------
  const drawerOpen = () => !drawer.hidden;
  const shiftX = () => (isPhone() ? 0 : drawerOpen() ? -0.17 : 0);
  function overview() {
    const fov = isPhone() ? 38 : 30, r = isPhone() ? 27 : 34;
    return flat()
      ? { target: { x: 0, y: 0, z: 0.5 }, dist: rig.fit(r + 2, fov), az: 0, el: 1.38, fov, sx: shiftX(), sy: isPhone() ? -0.06 : 0 }
      : { target: { x: 0.5, y: 0, z: 1.2 }, dist: rig.fit(r, fov), az: Math.PI / 4, el: 0.86, fov, sx: shiftX(), sy: 0.03 };
  }
  const focusOn = (x, z, d) => { rig.focus({ x, y: 0, z }, isPhone() ? d * 1.6 : d * 1.8); rig.set({ sx: shiftX(), sy: isPhone() ? -0.1 : 0.02, ...(flat() ? { el: 1.3, az: 0 } : {}) }); };
  const resetView = () => { state.follow = null; rig.set(overview()); };

  // --- Building labels -----------------------------------------------------------------------
  const labels = new Map();
  for (const [id, info] of Object.entries(PLACES)) {
    const place = placeOf(id); if (!place) continue;
    const b = document.createElement('button');
    b.type = 'button'; b.className = 'city-label'; b.dataset.place = id;
    b.innerHTML = `<span class="city-label__icon">${icon(info.icon, 16)}</span><span class="city-label__text"><strong>${esc(info.name)}</strong><small>${esc(info.page)}</small></span>${id === 'hall' ? '<span class="city-label__alert" id="hall-alert">1</span>' : ''}`;
    b.addEventListener('click', () => openPlace(id));
    labels.set(id, overlay.add(b, place.label.clone().setY(place.label.y + 0.6)));
  }

  // --- Report pins and crew tags ----------------------------------------------------------------
  const pins = new Map(), tags = new Map();
  const STATUS = { new: ['new', 'Not reported yet'], reported: ['reported', 'Waiting for a crew'], assigned: ['working', 'Crew on the way'], working: ['working', 'Crew working'] };
  function syncPins() {
    const open = issues.list.filter((i) => i.status !== 'fixed');
    for (const [issue, it] of pins) if (!open.includes(issue)) { overlay.remove(it); pins.delete(issue); }
    for (const issue of open) {
      let it = pins.get(issue);
      if (!it) {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'city-pin';
        b.addEventListener('click', () => openReport(issue));
        it = overlay.add(b, issue.anchor);
        pins.set(issue, it);
      }
      const [tone, text] = STATUS[issue.status] || STATUS.new;
      if (it.tone !== tone) { it.el.dataset.tone = tone; it.tone = tone; }
      const label = `${issue.code}, ${issue.info.label}, ${issue.street}. ${text}`;
      if (it.el.getAttribute('aria-label') !== label) { it.el.setAttribute('aria-label', label); it.el.textContent = issue.code.replace('RN-', ''); }
      it.hidden = !state.layers.reports;
    }
  }
  function syncTags() {
    for (const crew of sim.crews) {
      let it = tags.get(crew);
      if (!it) {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'city-tag'; b.dataset.type = crew.type; b.textContent = crew.code;
        b.setAttribute('aria-label', `${crew.name}. Follow`);
        b.addEventListener('click', () => { state.follow = crew; openPlace('depot', { fly: false }); });
        it = overlay.add(b, () => new THREE.Vector3(crew.van.x, 1.3, crew.van.z));
        tags.set(crew, it);
      }
      it.hidden = !state.layers.crews || crew.van.hidden;
    }
  }

  // --- Heat layer: a warm patch under every open problem -------------------------------------------
  const heat = new THREE.Group(); heat.visible = false; world.root.add(heat);
  const heatGeo = new THREE.CircleGeometry(3.4, 40);
  const heatMat = new THREE.MeshBasicMaterial({ color: '#e5484d', transparent: true, opacity: 0.2, depthWrite: false });
  const heatMeshes = new Map();
  function syncHeat() {
    const open = issues.list.filter((i) => i.status !== 'fixed');
    for (const [issue, m] of heatMeshes) if (!open.includes(issue)) { heat.remove(m); heatMeshes.delete(issue); }
    for (const issue of open) if (!heatMeshes.has(issue)) {
      const m = new THREE.Mesh(heatGeo, heatMat); m.rotation.x = -Math.PI / 2; m.position.set(issue.x, 0.09, issue.z); m.renderOrder = 2;
      heat.add(m); heatMeshes.set(issue, m);
    }
  }

  // --- Drawer -------------------------------------------------------------------------------------
  let lastFocus = null, refresh = null;
  function showDrawer({ eyebrow, title, iconId, body, foot }) {
    if (drawer.hidden) lastFocus = document.activeElement;
    $('#drawer-eyebrow').textContent = eyebrow;
    $('#drawer-title').textContent = title;
    $('#drawer-icon').innerHTML = icon(iconId, 22);
    $('#drawer-body').innerHTML = body;
    $('#drawer-foot').innerHTML = foot || '';
    drawer.hidden = false; app.classList.add('has-drawer');
    $('#city-brief').hidden = true;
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
      const range = KPI[currentRange], st = sim.stats();
      const open = state.escalations.map((e) => `<li class="d-card d-card--alert"><p class="d-card__title">${esc(e.title)} <span class="mono">${esc(e.id)}</span></p><p>“${esc(e.quote)}”</p><p class="d-muted">${esc(e.who)}</p><div class="d-actions"><button class="btn btn--primary btn--sm" type="button" data-act="decide" data-id="${esc(e.id)}">Decide</button><button class="btn btn--outline btn--sm" type="button" data-go="depot">See crews</button></div></li>`).join('');
      const done = state.decisions.map((d) => `<li class="d-card d-card--done"><p class="d-card__title">${esc(d.title)} <span class="chip chip--resolved">Decided ${esc(d.at)}</span></p><p>${esc(d.choice)}</p><p class="d-muted">“${esc(d.note)}”</p></li>`).join('');
      return `<div class="d-stats">${stat('Open incidents', range.open)}${stat('Avg response', range.response)}${stat('SLA met', range.sla, 'target 90%')}${stat('Satisfaction', range.rating)}</div>
        <section class="d-section"><h3 class="d-h">Escalated to you</h3>${open ? `<ul class="d-list">${open}</ul>` : '<p class="d-empty">Nothing is waiting for you. Supervisors send work orders here when they need a decision.</p>'}</section>
        ${done ? `<section class="d-section"><h3 class="d-h">Decided this shift</h3><ul class="d-list">${done}</ul></section>` : ''}
        <section class="d-section"><h3 class="d-h">In the model city now</h3><div class="d-stats">${stat('Open problems', String(st.reports + st.unreported))}${stat('Crews out', `${sim.crews.length - st.crewsIdle} of ${sim.crews.length}`)}${stat('Fixed this shift', String(sim.state.fixed))}${stat('Residents', st.moodLabel[1])}</div></section>`;
    },
    triage: () => {
      const open = issues.list.filter((i) => ['reported', 'assigned', 'working'].includes(i.status)).sort((a, b) => waited(b) - waited(a));
      const rows = open.map((i) => {
        const action = i.status === 'reported'
          ? `<button class="btn btn--primary btn--sm" type="button" data-act="assign" data-id="${i.id}">Assign</button>`
          : `<span class="chip chip--assigned">${esc(i.crew?.code ?? 'Crew')} · ${i.status === 'working' ? `${Math.round(i.progress * 100)}%` : 'on the way'}</span>`;
        return `<li class="d-row"><button class="d-row__main" type="button" data-report="${i.id}"><strong>${esc(i.info.label)}${i.priority ? ` · ${esc(PRIORITY[i.priority])}` : ''}</strong><span>${esc(i.code)} · ${esc(i.street)} · ${waited(i)} min</span></button>${action}</li>`;
      }).join('');
      return `<label class="d-switch"><input type="checkbox" id="auto-assign" ${sim.state.auto ? 'checked' : ''}> Assign crews automatically</label>
        <p class="d-lede">Reviewers check each report and send the right crew. Turn automatic off to assign them yourself.</p>
        <section class="d-section"><h3 class="d-h">Reports in the model city</h3>${rows ? `<ul class="d-list">${rows}</ul>` : '<p class="d-empty">No reports are waiting. New ones appear as residents send them.</p>'}</section>`;
    },
    depot: () => {
      const rows = sim.crews.map((c) => `<li class="d-row"><span class="d-row__main"><strong><span class="crew-code" data-type="${c.type}">${esc(c.code)}</span>${esc(c.name)}</strong><span>${esc(c.info.vehicleName)} · ${esc(sim.crewStatus(c))}</span></span><button class="btn btn--outline btn--sm" type="button" data-follow="${c.id}" aria-pressed="${state.follow === c}">${state.follow === c ? 'Following' : 'Follow'}</button></li>`).join('');
      return `<div class="d-stats d-stats--3">${stat('On duty', `${sim.crews.length} of ${sim.maxCrews}`)}${stat('At the depot', String(sim.stats().crewsIdle))}${stat('Jobs done', String(sim.state.fixed))}</div>
        <section class="d-section"><h3 class="d-h">Crews</h3><ul class="d-list">${rows}</ul></section>`;
    },
    clock: () => {
      const avg = sim.stats().avgResponse, risk = state.orders.filter((o) => o.status !== 'extended').length;
      const rows = state.orders.map((o) => `<li class="d-row"><span class="d-row__main"><strong>${esc(o.title)}</strong><span>${esc(o.id)} · ${esc(o.area)} · ${esc(o.crew)}</span><span>${o.status === 'extended' ? `Extended to ${esc(o.due)} · ${esc(o.reason)}` : `Due ${esc(o.due)}`}</span></span>${o.status === 'extended' ? '<span class="chip chip--resolved">Extended</span>' : `<button class="btn btn--outline btn--sm" type="button" data-act="extend" data-id="${esc(o.id)}">Extend</button>`}</li>`).join('');
      return `<div class="d-stats">${stat('SLA met', KPI[currentRange].sla, 'target 90%')}${stat('Orders at risk', String(8 + risk))}</div>
        <section class="d-section"><h3 class="d-h">Due soon or late</h3><ul class="d-list">${rows}</ul></section>
        <section class="d-section"><h3 class="d-h">Targets by priority</h3><table class="d-table"><thead><tr><th scope="col">Priority</th><th scope="col">Respond</th><th scope="col">Fix</th><th scope="col">Met</th></tr></thead><tbody>
        <tr><td><span class="chip chip--critical">Critical</span></td><td>1 h</td><td>4 h</td><td>88%</td></tr><tr><td><span class="chip chip--progress">High</span></td><td>4 h</td><td>72 h</td><td>91%</td></tr><tr><td><span class="chip">Medium</span></td><td>1 day</td><td>7 days</td><td>94%</td></tr><tr><td><span class="chip">Low</span></td><td>1 day</td><td>14 days</td><td>97%</td></tr></tbody></table></section>
        <p class="d-lede">${avg ? `In the model city, fixes take ${avg} min on average from the report.` : 'No fixes in the model city yet this shift.'}</p>`;
    },
    observatory: () => `<button class="btn ${state.layers.heat ? 'btn--outline' : 'btn--primary'} btn--sm" type="button" data-toggle-heat aria-pressed="${state.layers.heat}">${state.layers.heat ? 'Hide the heat layer' : 'Show the heat layer on the city'}</button>
        <section class="d-section"><h3 class="d-h">Hotspots, last 14 days</h3><ul class="d-list">
        <li class="d-row"><span class="d-row__main"><strong>Al-Nuzha</strong><span>Potholes and drains · 46 reports</span></span><span class="chip chip--critical">Rising</span></li>
        <li class="d-row"><span class="d-row__main"><strong>Downtown</strong><span>Lighting and sanitation · 38 reports</span></span><span class="chip chip--progress">Steady</span></li>
        <li class="d-row"><span class="d-row__main"><strong>Al-Hashemi</strong><span>Traffic signals · 21 reports</span></span><span class="chip">Falling</span></li>
        <li class="d-row"><span class="d-row__main"><strong>Bayt Ras</strong><span>Roads near schools · 17 reports</span></span><span class="chip">Steady</span></li></ul></section>
        <section class="d-section"><h3 class="d-h">Forecast</h3><p class="d-lede">Rain is forecast for Thursday: expect about 30% more drainage reports in Al-Manara and Al-Andalus.</p></section>`,
    community: () => `<ul class="d-list">${state.proposals.map((p) => {
        const bars = p.results.map(([label, pct]) => `<div class="bar"><span>${esc(label)}</span><strong>${pct}%</strong><i class="bar__fill" data-p="${Math.round(pct / 10) * 10}"></i></div>`).join('');
        const chip = p.status === 'decided' ? `<span class="chip chip--resolved">Decided: ${esc(p.decision)}</span>` : p.status === 'closed' ? '<span class="chip chip--progress">Ready for your decision</span>' : '<span class="chip chip--assigned">Open</span>';
        const meta = p.status === 'open' ? `${esc(p.area)} · closes ${esc(p.closes)} · ${p.votes.toLocaleString('en')} votes so far` : `${esc(p.area)} · closed ${esc(p.closes)} · ${p.votes.toLocaleString('en')} votes`;
        return `<li class="d-card"><p class="d-card__title">${esc(p.q)} ${chip}</p>${p.status === 'open' ? '' : bars}<p class="d-muted">${meta}</p>${p.status === 'decided' ? `<p class="d-muted">“${esc(p.message)}”</p>` : ''}${p.status === 'closed' ? `<div class="d-actions"><button class="btn btn--primary btn--sm" type="button" data-act="decision" data-id="${esc(p.id)}">Post decision</button></div>` : ''}</li>`;
      }).join('')}</ul>`,
    home: () => {
      const V = window.RoadNaVolunteer;
      if (!V) return '<p class="d-empty">Volunteer data is not available.</p>';
      const t = V.totals(), ads = V.ADS.filter((a) => a.muni === 'irbid').slice(0, 4);
      return `<div class="d-stats">${stat('Volunteers ready', String(t.available))}${stat('Hours given', String(t.hours))}${stat('Worth', `${t.value.toLocaleString('en')} JOD`)}${stat('New offers', String(t.newOffers))}</div>
        <section class="d-section"><h3 class="d-h">Your volunteer ads</h3><ul class="d-list">${ads.map((a) => `<li class="d-row"><span class="d-row__main"><strong>${esc(a.title)}</strong><span>${esc(a.when)} · ${a.filled} of ${a.spots} places</span></span><span class="chip ${a.status === 'full' ? '' : 'chip--resolved'}">${a.status === 'full' ? 'Full' : 'Open'}</span></li>`).join('')}</ul></section>
        <p class="d-lede">Volunteering is free. Nobody pays or is paid, and it never moves a report up the queue.</p>`;
    },
    vault: () => {
      const F = window.RoadNaFinance;
      if (!F) return '<p class="d-empty">Finance data is not available.</p>';
      const t = F.totals();
      const rows = F.DEPARTMENTS.map((d) => { const used = F.pct(d.spent, d.budget); return `<li class="d-row"><span class="d-row__main"><strong>${esc(d.name)}</strong><span>${F.money(d.budget - d.spent)} left of ${F.money(d.budget)} · ${used}% used</span><span class="meter ${used >= 90 ? 'meter--bad' : used >= 80 ? 'meter--warn' : ''}"><i data-p="${Math.min(100, Math.round(used / 10) * 10)}"></i></span></span><button class="btn btn--outline btn--sm" type="button" data-act="budget" data-id="${esc(d.key)}">Move</button></li>`; }).join('');
      const log = state.budgetLog.map((b) => `<li class="d-row"><span class="d-row__main"><strong>${F.money(b.amount)} from ${esc(b.from)} to ${esc(b.to)}</strong><span>${esc(b.reason)} · ${esc(b.at)}</span></span><span class="chip chip--resolved">Moved</span></li>`).join('');
      return `<div class="d-stats">${stat('Spent this year', F.money(t.spent), `${t.used}% of the budget`)}${stat('Budget left', F.money(t.left))}</div>
        <section class="d-section"><h3 class="d-h">Departments</h3><ul class="d-list">${rows}</ul></section>
        ${log ? `<section class="d-section"><h3 class="d-h">Moved this shift</h3><ul class="d-list">${log}</ul></section>` : ''}`;
    },
    archive: () => {
      const rows = state.fixedLog.slice(0, 6).map((e, i) => `<li class="d-row"><span class="d-row__main"><strong>${esc(e.title)}</strong><span>${esc(e.detail)}</span></span>${e.reopened ? '<span class="chip chip--progress">Reopened</span>' : `<button class="btn btn--outline btn--sm" type="button" data-act="reopen" data-id="${i}">Reopen</button>`}</li>`).join('');
      return `<div class="d-stats d-stats--3">${stat('Closed this year', '1,912')}${stat('Reopened', '3.1%')}${stat('This shift', String(sim.state.fixed))}</div>
        <section class="d-section"><h3 class="d-h">Closed in the model city</h3>${rows ? `<ul class="d-list">${rows}</ul>` : '<p class="d-empty">Fixes land here as crews finish them.</p>'}</section>`;
    },
    map: () => '<p class="d-lede">The public map shows residents every report in their area, without names. It opens in the classic view.</p>',
  };
  // The main action of each building sits in the drawer footer, next to Open full page.
  const FOOT_ACT = { triage: ['log', 'Log a problem'], depot: ['crew', 'Add a crew'], community: ['proposal', 'Publish a proposal'], home: ['ad', 'Post a volunteer ad'], vault: ['budget', 'Move budget'] };
  const rerender = (id) => { if (state.open === id) $('#drawer-body').innerHTML = RENDER[id](); };

  let currentRange = '14';
  function openPlace(id, o = {}) {
    const info = PLACES[id], place = placeOf(id); if (!info) return;
    state.open = id;
    labels.forEach((it, key) => it.el.classList.toggle('is-active', key === id));
    const act = FOOT_ACT[id], foot = `${act ? `<button class="btn btn--primary btn--sm" type="button" data-act="${act[0]}">${icon('plus', 16)}${esc(act[1])}</button>` : ''}${fullLink(info)}`;
    const render = () => showDrawer({ eyebrow: info.name, title: info.page, iconId: info.icon, body: RENDER[id](), foot });
    render();
    refresh = ['triage', 'depot', 'hall', 'archive'].includes(id) ? () => { if (modal.open) return; if (!drawer.contains(document.activeElement) || document.activeElement === $('#drawer-title')) { $('#drawer-body').innerHTML = RENDER[id](); } } : null;
    if (o.fly !== false && place) focusOn(place.center.x, place.center.z, 30);
    else rig.set({ sx: shiftX() });
  }
  function openReport(issue) {
    state.open = `report:${issue.id}`;
    labels.forEach((it) => it.el.classList.remove('is-active'));
    const render = () => {
      if (issue.status === 'fixed') return `<p class="d-lede">Fixed and closed. It is in the Records Office.</p>`;
      const [, text] = STATUS[issue.status] || STATUS.new, crew = CREW_TYPES[CREW_FOR[issue.type]], free = sim.idleFor(issue).length;
      const action = issue.status === 'reported' || issue.status === 'new'
        ? `<div class="d-actions"><button class="btn btn--primary btn--sm" type="button" data-act="assign" data-id="${issue.id}">Assign a crew</button></div>${free ? '' : `<p class="d-empty">No ${esc(crew.name.toLowerCase())} crew is free right now.</p>`}`
        : `<p class="d-lede">${esc(issue.crew?.name ?? 'A crew')} · ${esc(sim.crewStatus(issue.crew))}</p><div class="progress"><i class="progress__fill" data-p="${Math.round(issue.progress * 10) * 10}"></i></div>`;
      return `<div class="d-stats">${stat('Status', text)}${stat('Priority', PRIORITY[issue.priority] || 'Not set')}${stat('Street', issue.street)}${stat(issue.status === 'new' ? 'Appeared' : 'Waiting', `${waited(issue)} min`)}</div>${action}`;
    };
    showDrawer({ eyebrow: issue.code, title: issue.info.label, iconId: 'dispatch', body: render(), foot: `<a class="btn btn--outline btn--sm" href="../review-assign/review-assign.html">Open Review and assign ${icon('next', 16)}</a>` });
    refresh = () => { if (modal.open) return; if (!drawer.contains(document.activeElement) || document.activeElement === $('#drawer-title')) $('#drawer-body').innerHTML = render(); };
    focusOn(issue.x, issue.z, 24);
  }

  // Actions inside the drawer
  $('#drawer-body').addEventListener('click', (e) => {
    const t = e.target.closest('button'); if (!t) return;
    if (t.dataset.act) ACT[t.dataset.act](t.dataset.id);
    else if (t.dataset.report) { const issue = issues.list.find((i) => i.id === Number(t.dataset.report)); if (issue) openReport(issue); }
    else if (t.dataset.follow) {
      const crew = sim.crews.find((c) => c.id === Number(t.dataset.follow));
      state.follow = state.follow === crew ? null : crew;
      if (state.follow && crew.van.hidden) { const d = placeOf('depot'); focusOn(d.center.x, d.center.z, 26); }
      $('#drawer-body').innerHTML = RENDER.depot();
    } else if (t.dataset.go) openPlace(t.dataset.go);
    else if (t.hasAttribute('data-toggle-heat')) { setLayer('heat', !state.layers.heat); $('#drawer-body').innerHTML = RENDER.observatory(); $('#drawer-body [data-toggle-heat]').focus(); }
  });
  $('#drawer-body').addEventListener('change', (e) => { if (e.target.id === 'auto-assign') sim.setAuto(e.target.checked); });

  // --- Glass popup: every action the manager takes from the city -----------------------------------
  const modal = $('#city-modal'), mform = $('#modal-form');
  let modalHandler = null, modalReturn = null;
  const fieldErr = (name) => `<p class="field__error" id="err-${name}"></p>`;
  const fText = (name, label, o = {}) => `<div class="field"><label class="field__label" for="m-${name}">${esc(label)}</label><input class="input" id="m-${name}" name="${name}" type="${o.type || 'text'}" ${o.attrs || ''} value="${esc(o.value ?? '')}" placeholder="${esc(o.ph || '')}" aria-describedby="err-${name}${o.hint ? ` hint-${name}` : ''}">${o.hint ? `<p class="field__hint" id="hint-${name}">${esc(o.hint)}</p>` : ''}${fieldErr(name)}</div>`;
  const fArea = (name, label, o = {}) => `<div class="field"><label class="field__label" for="m-${name}">${esc(label)}</label><textarea class="textarea" id="m-${name}" name="${name}" rows="3" placeholder="${esc(o.ph || '')}" aria-describedby="err-${name}${o.hint ? ` hint-${name}` : ''}"></textarea>${o.hint ? `<p class="field__hint" id="hint-${name}">${esc(o.hint)}</p>` : ''}${fieldErr(name)}</div>`;
  const fSelect = (name, label, options, o = {}) => `<div class="field"><label class="field__label" for="m-${name}">${esc(label)}</label><select class="input select" id="m-${name}" name="${name}" aria-describedby="err-${name}">${o.placeholder ? `<option value="">${esc(o.placeholder)}</option>` : ''}${options.map(([v, t]) => `<option value="${esc(v)}" ${String(v) === String(o.value) ? 'selected' : ''}>${esc(t)}</option>`).join('')}</select>${fieldErr(name)}</div>`;
  const fOpts = (name, legend, items, o = {}) => `<fieldset class="opts${o.cols === 2 ? ' opts--2' : ''}" id="opts-${name}" aria-describedby="err-${name}"><legend>${esc(legend)}</legend>${items.map((i) => `<label class="opt"><input type="radio" name="${name}" value="${esc(i.value)}" ${i.checked ? 'checked' : ''} ${i.disabled ? 'disabled' : ''}><span>${esc(i.label)}${i.sub ? `<small>${esc(i.sub)}</small>` : ''}</span></label>`).join('')}</fieldset>${fieldErr(name)}`;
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
  mform.addEventListener('submit', (e) => {
    e.preventDefault();
    if (!modalHandler) { closeModal(); return; }
    const data = new FormData(mform), errors = [];
    const v = {
      get: (n) => (data.get(n) ?? '').toString().trim(), on: (n) => data.has(n),
      fail: (n, msg) => errors.push([n, msg]), get ok() { return errors.length === 0; },
      error: (msg) => { $('#modal-error').textContent = msg; },
    };
    const result = modalHandler(v);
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
  const label = (type) => sim.types[type].label;

  // Log a problem: pick the type, then click the street (or let the city choose).
  function finishLog(issue, o) {
    issue.priority = o.priority; issue.byStaff = true;
    sim.report(issue, 'municipal');
    if (o.assign) { const r = sim.dispatch(issue); toast(r.ok ? `${issue.code} logged · ${r.crew.name} is on the way` : `${issue.code} logged · ${r.reason}`, r.ok ? 'good' : 'warn'); }
    else toast(`${issue.code} logged · waiting for a crew`, 'warn');
    openReport(issue);
  }
  const PLACE_HINT = { pothole: 'Click a road to place the pothole', drain: 'Click a road to place the blocked drain', light: 'Click next to a street lamp', trash: 'Click next to a street bin' };
  function startPlacing(o) {
    state.placing = o;
    if (drawerOpen()) closeDrawer();
    app.classList.add('is-placing');
    $('#placing-text').textContent = PLACE_HINT[o.type];
    $('#city-placing').hidden = false;
    canvas.focus({ preventScroll: true });
  }
  function stopPlacing() { state.placing = null; app.classList.remove('is-placing'); $('#city-placing').hidden = true; }
  $('#placing-cancel').addEventListener('click', stopPlacing);
  function placeAt(cx, cy) {
    const o = state.placing, p = engine.groundPoint(cx, cy);
    const issue = p && sim.addIssueAt(o.type, p.x, p.z);
    if (!issue) { $('#placing-text').textContent = o.type === 'light' ? 'No street lamp there. Click closer to a lamp.' : o.type === 'trash' ? 'No bin there. Click closer to a street bin.' : 'That spot is not on a road. Click a road.'; return; }
    stopPlacing(); finishLog(issue, o);
  }

  const ACT = {
    decide(id) {
      const e = state.escalations.find((x) => x.id === id); if (!e) return;
      const CH = { move: 'Move Roads Crew 6 to Irbid Camp for two hours', extend: 'Extend WO-1190 by 24 hours', help: 'Call in the water authority with a jetter tanker', overtime: 'Approve overtime for Drainage Crew 3' };
      openModal({
        eyebrow: `Escalation · ${e.id}`, title: e.title, iconId: 'hall', submit: 'Send decision',
        body: note(`“${esc(e.quote)}”<br><strong>${esc(e.who)}</strong>`)
          + fOpts('choice', 'Your decision', [
            { value: 'move', label: 'Move a crew here', sub: 'Roads Crew 6 leaves Al-Nuzha for two hours' },
            { value: 'help', label: 'Call in the water authority', sub: 'They send a jetter tanker today' },
            { value: 'overtime', label: 'Approve overtime', sub: 'Drainage Crew 3 stays until the road is clear' },
            { value: 'extend', label: 'Extend the deadline', sub: '24 more hours for this work order' },
          ])
          + fArea('note', 'Message to the supervisor', { ph: 'Laila, move Crew 6 over after lunch and keep me posted.', hint: 'She sees it on her SLA screen.' }),
        onSubmit(v) {
          const c = v.get('choice'), msg = v.get('note');
          if (!c) v.fail('choice', 'Choose what happens next.');
          if (msg.length < 8) v.fail('note', 'Write a short message for the supervisor.');
          if (!v.ok) return;
          state.escalations = state.escalations.filter((x) => x !== e);
          state.decisions.unshift({ id: e.id, title: e.title, choice: CH[c], note: msg, at: fmt(sim.state.clock) });
          updateEscalations(); toast(`Decision sent to Eng. Laila Haddad · ${CH[c]}`, 'good'); rerender('hall');
        },
      });
    },
    assign(id) {
      const issue = issues.list.find((i) => i.id === Number(id)); if (!issue || issue.status !== 'reported' && issue.status !== 'new') return;
      const type = CREW_FOR[issue.type], crews = sim.crews.filter((c) => c.type === type), firstFree = crews.find((c) => c.state === 'idle');
      if (!crews.length || !firstFree) {
        openModal({
          eyebrow: `Assign · ${issue.code}`, title: `No ${CREW_TYPES[type].name.toLowerCase()} crew is free`, iconId: 'dispatch', submit: 'Add a crew',
          body: note(`${esc(label(issue.type))} on <strong>${esc(issue.street)}</strong>, waiting ${waited(issue)} min.`) + `<p class="d-lede">${crews.length ? `${crews.map((c) => `${esc(c.code)} is ${esc(sim.crewStatus(c).toLowerCase())}`).join('. ')}. The first one back takes it, or put another crew on duty.` : `There is no ${esc(CREW_TYPES[type].name.toLowerCase())} crew on duty. Put one on duty to fix it.`}</p>`,
          onSubmit() { ACT.crew(type, issue); return false; },
        });
        return;
      }
      openModal({
        eyebrow: `Assign · ${issue.code}`, title: `${label(issue.type)} on ${issue.street}`, iconId: 'dispatch', submit: 'Send crew',
        body: note(`Waiting <strong>${waited(issue)} min</strong> · ${esc(issue.info.category)}`)
          + fOpts('crew', 'Crew', crews.map((c) => ({ value: c.id, label: `${c.code} · ${c.name}`, sub: c.state === 'idle' ? `Free at the depot · about ${sim.eta(issue)} min away` : sim.crewStatus(c), disabled: c.state !== 'idle', checked: c === firstFree })))
          + `<div class="m-grid">${fSelect('priority', 'Priority', PRIORITY_OPTS, { value: issue.priority || (issue.severity > 1.3 ? 'high' : 'medium') })}${fSelect('notify', 'Tell the reporter', [['yes', 'Yes, send an update'], ['no', 'Not now']], { value: 'yes' })}</div>`
          + fArea('brief', 'Note for the crew (optional)', { ph: 'Cones on both sides, school traffic until 8:30.' }),
        onSubmit(v) {
          const crew = sim.crews.find((c) => String(c.id) === v.get('crew'));
          if (!crew) { v.fail('crew', 'Choose a free crew.'); return; }
          issue.priority = v.get('priority');
          const r = sim.dispatch(issue, crew);
          if (!r.ok) { v.error(r.reason); return false; }
          toast(`${crew.name} is on the way to ${issue.street}`, 'good');
          if (state.open === `report:${issue.id}`) openReport(issue); else rerender('triage');
        },
      });
    },
    log() {
      openModal({
        eyebrow: 'Crew Depot · Dispatch', title: 'Log a problem', iconId: 'dispatch', submit: 'Continue',
        body: fOpts('type', 'What is wrong', [
          { value: 'pothole', label: 'Pothole', sub: 'Roads crew' }, { value: 'light', label: 'Broken streetlight', sub: 'Lighting crew' },
          { value: 'trash', label: 'Overflowing bin', sub: 'Sanitation crew' }, { value: 'drain', label: 'Blocked drain', sub: 'Drainage crew' },
        ], { cols: 2 })
          + fOpts('where', 'Where', [{ value: 'click', label: 'I will click the spot', sub: 'Choose the exact street on the city', checked: true }, { value: 'any', label: 'Any street for now', sub: 'The model city picks one' }])
          + `<div class="m-grid">${fSelect('priority', 'Priority', PRIORITY_OPTS, { value: 'medium' })}<div class="field"><span class="field__label">Crew</span>${fCheck('assign', 'Send a crew straight away')}</div></div>`,
        onSubmit(v) {
          const type = v.get('type');
          if (!type) { v.fail('type', 'Choose what is wrong.'); return; }
          const o = { type, priority: v.get('priority'), assign: v.on('assign') };
          if (v.get('where') === 'any') {
            const issue = sim.addIssue(type);
            if (!issue) { v.error('There is no free spot for that right now. Try clicking a street instead.'); return false; }
            closeModal(); finishLog(issue, o); return;
          }
          closeModal(); startPlacing(o);
        },
      });
    },
    crew(preType, forIssue) {
      const full = sim.crews.length >= sim.maxCrews;
      const count = (k) => sim.crews.filter((c) => c.type === k).length;
      openModal({
        eyebrow: 'Crew Depot', title: 'Put a crew on duty', iconId: 'truck', submit: full ? 'Close' : 'Put on duty',
        body: full ? note(`All <strong>${sim.maxCrews} bays</strong> at the depot are in use. A crew has to finish its shift first.`)
          : fOpts('type', 'Which crew', Object.entries(CREW_TYPES).map(([k, t]) => ({ value: k, label: `${t.name} crew`, sub: `${t.vehicleName} · ${count(k)} on duty`, checked: k === preType })), { cols: 2 })
            + fSelect('shift', 'Shift', [['15', 'Until 3:00 pm'], ['19', 'Until 7:00 pm'], ['night', 'Overnight, until 6:00 am']], { value: '15' })
            + note(`${sim.maxCrews - sim.crews.length} of ${sim.maxCrews} depot bays are free.`),
        onSubmit(v) {
          if (full) return;
          const type = v.get('type');
          if (!type) { v.fail('type', 'Choose which crew goes on duty.'); return; }
          const c = sim.hireCrew(type);
          if (!c) { v.error('The depot has no free bay for another crew.'); return false; }
          toast(`${c.name} is on duty at the Crew Depot`, 'good');
          rerender('depot');
          if (forIssue && forIssue.status === 'reported') { closeModal(); ACT.assign(forIssue.id); return false; }
        },
      });
    },
    extend(id) {
      const o = state.orders.find((x) => x.id === id); if (!o) return;
      const NEW = { '4h': o.due4h, '1d': 'Tomorrow, 3:00 pm', '2d': 'Mon 9 Nov, 3:00 pm' };
      openModal({
        eyebrow: `Clock Tower · ${o.id}`, title: `Extend: ${o.title}`, iconId: 'clock', submit: 'Extend deadline',
        body: note(`${esc(o.area)} · ${esc(o.crew)}<br>Due <strong>${esc(o.due)}</strong>`)
          + fOpts('more', 'New deadline', [{ value: '4h', label: '4 more hours', sub: o.due4h }, { value: '1d', label: '1 more working day', sub: NEW['1d'] }, { value: '2d', label: '2 more working days', sub: NEW['2d'] }])
          + fSelect('reason', 'Reason', [['Waiting for materials', 'Waiting for materials'], ['Rain on site', 'Rain on site'], ['Crew moved to an emergency', 'Crew moved to an emergency'], ['Road access blocked', 'Road access blocked']], { placeholder: 'Choose a reason' })
          + fCheck('tell', 'Tell the residents who follow this report'),
        onSubmit(v) {
          const more = v.get('more'), reason = v.get('reason');
          if (!more) v.fail('more', 'Choose the new deadline.');
          if (!reason) v.fail('reason', 'Choose why it needs more time.');
          if (!v.ok) return;
          Object.assign(o, { due: NEW[more], status: 'extended', reason });
          toast(`${o.id} extended to ${o.due}${v.on('tell') ? ' · residents told' : ''}`, 'good'); rerender('clock');
        },
      });
    },
    decision(id) {
      const p = state.proposals.find((x) => x.id === id); if (!p) return;
      const D = { go: 'Go ahead', later: 'Not now', change: 'Change the plan' };
      openModal({
        eyebrow: 'Community Centre · vote closed', title: p.q, iconId: 'votes', submit: 'Post decision',
        body: `<div class="d-list">${p.results.map(([l, pct]) => `<div class="bar"><span>${esc(l)}</span><strong>${pct}%</strong><i class="bar__fill" data-p="${Math.round(pct / 10) * 10}"></i></div>`).join('')}</div><p class="d-muted">${p.votes.toLocaleString('en')} votes · ${esc(p.area)}</p>`
          + fOpts('decision', 'Your decision', [{ value: 'go', label: 'Go ahead', sub: 'It becomes work for the Roads Department' }, { value: 'later', label: 'Not now', sub: 'Residents see the reason' }, { value: 'change', label: 'Change the plan', sub: 'Publish a new proposal later' }])
          + fArea('message', 'Message to the residents who voted', { ph: 'Thank you for voting. We will build the bike lane on the north side in spring.' }),
        onSubmit(v) {
          const d = v.get('decision'), msg = v.get('message');
          if (!d) v.fail('decision', 'Choose your decision.');
          if (msg.length < 15) v.fail('message', 'Tell residents what happens next, in a sentence or two.');
          if (!v.ok) return;
          Object.assign(p, { status: 'decided', decision: D[d], message: msg });
          toast(`Decision posted · ${p.votes.toLocaleString('en')} voters are told`, 'good'); rerender('community');
        },
      });
    },
    proposal() {
      const AREAS = ['Al-Nuzha', 'Downtown', 'Al-Hashemi', 'Bayt Ras', 'Al-Manara', 'Al-Andalus', 'All of Greater Irbid'];
      openModal({
        eyebrow: 'Community Centre', title: 'Publish a proposal', iconId: 'votes', submit: 'Publish',
        body: fText('q', 'Question', { ph: 'Close Al-Bareed St to cars on Friday mornings?', hint: 'Ask one clear question residents can answer.' })
          + `<div class="m-grid">${fSelect('area', 'Who can vote', AREAS.map((a) => [a, a]), { value: 'Al-Nuzha' })}${fSelect('days', 'Voting closes in', [['7', '7 days'], ['14', '14 days'], ['21', '21 days']], { value: '14' })}</div>`
          + fText('c1', 'Choice 1', { ph: 'Yes' }) + fText('c2', 'Choice 2', { ph: 'No' }) + fText('c3', 'Choice 3 (optional)', { ph: 'Only in summer' }),
        onSubmit(v) {
          const q = v.get('q'), c = ['c1', 'c2', 'c3'].map((n) => v.get(n));
          if (q.length < 10) v.fail('q', 'Write the question in a full sentence.');
          if (!c[0]) v.fail('c1', 'Add the first choice.');
          if (!c[1]) v.fail('c2', 'Add a second choice.');
          if (c[0] && c[1] && c[0].toLowerCase() === c[1].toLowerCase()) v.fail('c2', 'Each choice must be different.');
          if (!v.ok) return;
          const days = Number(v.get('days')), close = new Date(2026, 10, 6 + days);
          state.proposals.unshift({ id: `P-${state.proposals.length + 1}`, q: q.endsWith('?') ? q : `${q}?`, area: v.get('area'), status: 'open', votes: 0, closes: close.toLocaleDateString('en', { month: 'short', day: 'numeric' }), results: c.filter(Boolean).map((x) => [x, 0]) });
          toast(`Proposal published · ${v.get('area')} can vote for ${days} days`, 'good');
          if (state.open === 'community') rerender('community'); else openPlace('community');
        },
      });
    },
    ad() {
      const V = window.RoadNaVolunteer;
      openModal({
        eyebrow: 'Volunteer Centre', title: 'Post a volunteer ad', iconId: 'hand', submit: 'Post ad',
        body: fText('title', 'What is the job', { ph: 'Clean the Bayt Ras school road' })
          + fOpts('kind', 'Kind of help', [{ value: 'work', label: 'Work support', sub: 'Time and hands', checked: true }, { value: 'resources', label: 'Resources support', sub: 'Lend a truck or tools' }], { cols: 2 })
          + `<div class="m-grid">${fText('when', 'When', { ph: 'Sat 21 Nov, 8:00 to 12:00' })}${fText('spots', 'Places', { type: 'number', value: '12', attrs: 'min="1" max="200" inputmode="numeric"' })}</div>`
          + fText('place', 'Where', { ph: 'Bayt Ras, by the girls’ school' })
          + fText('bring', 'What to bring (optional)', { ph: 'Gloves and water. Tools are provided.' })
          + note('Shown to residents of <strong>every city</strong> on RoadNa. You accept or decline each applicant.'),
        onSubmit(v) {
          const title = v.get('title'), when = v.get('when'), where = v.get('place'), spots = Number(v.get('spots'));
          if (title.length < 6) v.fail('title', 'Describe the job in a few words.');
          if (!when) v.fail('when', 'Add the day and time.');
          if (!(spots >= 1 && spots <= 200)) v.fail('spots', 'Use a number from 1 to 200.');
          if (!where) v.fail('place', 'Add where to meet.');
          if (!v.ok) return;
          V?.ADS.unshift({ id: `VA-IR-${String(30 + (V.ADS.length % 60)).padStart(3, '0')}`, muni: 'irbid', kind: v.get('kind') || 'work', title, when, place: where, spots: Math.round(spots), filled: 0, bring: v.get('bring'), status: 'open' });
          toast('Ad posted · residents of every city can apply', 'good');
          if (state.open === 'home') rerender('home'); else openPlace('home');
        },
      });
    },
    budget(fromKey) {
      const F = window.RoadNaFinance; if (!F) return;
      const opts = F.DEPARTMENTS.map((d) => [d.key, `${d.short} · ${F.money(d.budget - d.spent)} left`]);
      openModal({
        eyebrow: 'Treasury', title: 'Move budget', iconId: 'finance', submit: 'Move budget',
        body: `<div class="m-grid">${fSelect('from', 'From', opts, { value: fromKey || 'drainage' })}${fSelect('to', 'To', opts, { value: fromKey === 'parks' ? 'roads' : 'parks' })}</div>`
          + fText('amount', 'Amount (JOD)', { type: 'number', ph: '10000', attrs: 'min="1" step="100" inputmode="numeric"' })
          + fArea('reason', 'Reason', { ph: 'Parks is on pace to go over budget; drainage has room after the dry autumn.' })
          + note('Only money not yet spent can move. The finance office sees every move.'),
        onSubmit(v) {
          const from = F.dept(v.get('from')), to = F.dept(v.get('to')), amount = Number(v.get('amount')), reason = v.get('reason');
          if (from === to) v.fail('to', 'Choose a different department.');
          if (!(amount > 0)) v.fail('amount', 'Enter an amount in JOD.');
          else if (amount > from.budget - from.spent) v.fail('amount', `${from.short} has only ${F.money(from.budget - from.spent)} left.`);
          if (reason.length < 8) v.fail('reason', 'Say why the money moves.');
          if (!v.ok) return;
          from.budget -= amount; to.budget += amount;
          state.budgetLog.unshift({ amount, from: from.short, to: to.short, reason, at: fmt(sim.state.clock) });
          toast(`${F.money(amount)} moved from ${from.short} to ${to.short}`, 'good');
          if (state.open === 'vault') rerender('vault'); else openPlace('vault');
        },
      });
    },
    reopen(index) {
      const e = state.fixedLog[Number(index)]; if (!e || e.reopened) return;
      openModal({
        eyebrow: `Records Office · ${e.code}`, title: `Reopen: ${e.title}`, iconId: 'archive', submit: 'Reopen report',
        body: note(esc(e.detail)) + fArea('why', 'Why is it reopened', { ph: 'The patch sank again after the rain.', hint: 'The supervisor and the reporter see this.' }),
        onSubmit(v) {
          const why = v.get('why');
          if (why.length < 8) { v.fail('why', 'Say what is wrong with the repair.'); return; }
          const issue = sim.addIssue(e.type);
          if (!issue) { v.error('There is no free spot for that right now. Try again in a moment.'); return false; }
          e.reopened = true; issue.priority = 'high'; sim.report(issue, 'municipal');
          toast(`${e.code} reopened as ${issue.code}`, 'warn');
          closeModal(); openReport(issue);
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
    const a = $('#hall-alert'); if (a) { a.textContent = String(n); a.hidden = n === 0; }
  }
  $('#hud-escalated').addEventListener('click', () => openPlace('hall'));
  document.querySelectorAll('[data-range]').forEach((b) => b.addEventListener('click', () => {
    currentRange = b.dataset.range;
    document.querySelectorAll('[data-range]').forEach((x) => x.setAttribute('aria-pressed', String(x === b)));
    for (const [k, v] of Object.entries(KPI[currentRange])) { const el = document.querySelector(`[data-kpi="${k}"]`); if (el) el.textContent = v; }
    if (state.open === 'hall' || state.open === 'clock') $('#drawer-body').innerHTML = RENDER[state.open]();
  }));
  $('#brief-close').addEventListener('click', () => { $('#city-brief').hidden = true; canvas.focus({ preventScroll: true }); });
  document.querySelectorAll('.city-brief [data-open]').forEach((b) => b.addEventListener('click', () => openPlace(b.dataset.open)));

  function setLayer(name, on) {
    state.layers[name] = on;
    document.querySelectorAll(`[data-layer="${name}"]`).forEach((b) => b.setAttribute('aria-pressed', String(on)));
    if (name === 'heat') { heat.visible = on; if (on) syncHeat(); }
    if (name === 'labels') labels.forEach((it) => { it.hidden = !on; });
    app.classList.toggle(`no-${name}`, !on);
  }
  document.querySelectorAll('[data-layer]').forEach((b) => b.addEventListener('click', () => setLayer(b.dataset.layer, !state.layers[b.dataset.layer])));

  let nextIndex = 0;
  $('#next-report').addEventListener('click', () => {
    const open = issues.list.filter((i) => i.status !== 'fixed').sort((a, b) => waited(b) - waited(a));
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
    const placeId = Object.keys(PLACES).find((id) => PLACES[id].name.toLowerCase().includes(q) || PLACES[id].page.toLowerCase().includes(q));
    const num = q.replace(/[^0-9]/g, ''), issue = num && issues.list.find((i) => i.code.endsWith(num) && i.status !== 'fixed');
    if (issue) { msg.textContent = ''; openReport(issue); }
    else if (placeId) { msg.textContent = ''; openPlace(placeId); }
    else msg.textContent = `Nothing called “${$('#city-q').value.trim()}”. Try Finance or a report number.`;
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
  sim.on((ev) => {
    if (ev.type === 'fixed') state.fixedLog.unshift({ code: ev.issue.code, type: ev.issue.type, title: `${ev.issue.info.label} on ${ev.issue.street}`, detail: `${ev.issue.code} · ${ev.crew.name} · ${ev.minutes} min after the report` });
    if (['reported', 'dispatch', 'fixed', 'waiting', 'protest', 'jam'].includes(ev.type)) pushFeed(ev);
  });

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
    if (drag && !drag.moved && e.type === 'pointerup' && drag.button === 0 && state.placing) placeAt(e.clientX, e.clientY);
    else if (drag && !drag.moved && e.type === 'pointerup' && drag.button === 0) {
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
    if (e.key === 'Escape') { if (modal.open) return; if (state.placing) { stopPlacing(); return; } if (!newMenu.hidden) { closeNewMenu(); newBtn.focus(); return; } if ($('#places-menu').open) { $('#places-menu').open = false; return; } if (drawerOpen()) { closeDrawer(); return; } }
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
  let tick = 0;
  engine.onFrame((dt, time, sdt) => {
    sim.tick(sdt);
    const dl = engine.daylightFromClock(sim.state.clock);
    if (Math.abs(dl.night - engine.daylight.night) > 0.002 || Math.abs(dl.warm - engine.daylight.warm) > 0.002) engine.setDaylight(dl.night, dl.warm);
    if (state.follow && !state.follow.van.hidden) rig.focus({ x: state.follow.van.x, y: 0, z: state.follow.van.z });
    tick += dt;
    if (tick > 0.5) {
      tick = 0;
      syncPins(); syncTags(); if (heat.visible) syncHeat();
      $('#city-clock').textContent = fmt(sim.state.clock);
      refresh?.();
    }
  });
  // Labels never cover each other: nearer ones keep their place, the others step up.
  const boxes = [];
  function declutter() {
    app.classList.toggle('is-compact', isPhone() || rig.cur.dist > 72);
    const shown = [...labels.values()].filter((it) => it.vis && !it.hidden).sort((a, b) => a.depth - b.depth);
    boxes.length = 0;
    for (const it of shown) {
      const w = it.el.offsetWidth, h = it.el.offsetHeight;
      let dy = 0;
      for (let tries = 0; tries < 6; tries++) {
        const x0 = it.x - w / 2, x1 = it.x + w / 2, y1 = it.y - dy, y0 = y1 - h;
        const hit = boxes.find((b) => x0 < b.x1 + 4 && x1 > b.x0 - 4 && y0 < b.y1 + 3 && y1 > b.y0 - 3);
        if (!hit) { boxes.push({ x0, x1, y0, y1 }); break; }
        dy = it.y - hit.y0 + 3;
      }
      if (it.dy !== dy) { it.dy = dy; it.el.style.setProperty('--dy', `${-dy}px`); it.el.classList.toggle('is-lifted', dy > 0); }
    }
  }
  engine.afterFrame(() => { overlay.update(); declutter(); });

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
  syncPins(); syncTags(); updateEscalations();
  app.dataset.state = 'ready';
  $('#city-loading').hidden = true;
  // Test and screenshot hook: drive frames even when the tab is hidden.
  window.RoadNaCity = { engine, sim, openPlace, openReport, closeDrawer, setLayer, act: ACT, closeModal, placeAt, state };
}

start().catch((error) => { console.warn('City mode:', error); fallback(); });
