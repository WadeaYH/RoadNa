import { SPOTS } from './layout.js';
import { ROAD_Y } from './vehicles.js';
import { LOT } from './buildings.js';

// The city's real crews and open reports on the model streets. Nothing here moves a job forward: a crew's status
// changes only when its team leader changes it, and the page hears of it by asking the server again.
// Where things stand on the streets is illustrative: the model is not a map, and no vehicle sends GPS.
export const CREW_KINDS = {
  roads: { code: 'R', issue: 'pothole' },
  lighting: { code: 'L', issue: 'light' },
  sanitation: { code: 'S', issue: 'trash' },
  parks: { code: 'P', issue: 'trash' },
  drainage: { code: 'D', issue: 'drain' },
};
const TRUCKS = { patch: 'Asphalt patch truck', bucket: 'Bucket truck', compactor: 'Compactor truck', jetter: 'Jetter tanker' };
// Only a real vehicle that works is drawn. A crew without one is drawn on foot at its job.
const drives = (c) => Boolean(c.vehicle && !c.vehicleNote);
const truckText = (c) => (!c.vehicle ? 'No vehicle yet' : `${TRUCKS[c.vehicle] ?? 'Crew van'}${c.vehicleNote ? ', out of work' : ''}`);
const ON_SITE = ['arrived', 'in_progress'];
// The same rule as the server (CrewRules): out on a job, or an emergency it has not set out for yet.
export const isBusy = (crew) => Boolean(crew.emergency) || ['on_way', ...ON_SITE].includes(crew.doing);
// The colour of the ring on the street: the same five states as the pins (css/map-pins.css).
const RING = { review: '#f1f5f4', waiting: '#ff6f64', progress: '#f2a541', check: '#a595ff', fixed: '#6bd98b' };
const SHORT_OF_SITE = 6; // a crew "on the way" stops this far before the spot until it presses "Arrived"

export function createLiveCity(engine, { cityId }) {
  const { world, traffic, issues, people } = engine;
  const listeners = new Set();
  const emit = (title, detail, tone = '') => listeners.forEach((fn) => fn({ title, detail, tone }));
  const byRef = new Map(), crews = [], crewById = new Map();
  const laneEC = world.net.byId.get('E>C'), doors = SPOTS.depotDoors;
  const joinS = (door) => laneEC.project(door.x - 1.25, -0.85);
  const laneClear = (s) => !traffic.cars.some((c) => !c.hidden && c.piece === laneEC && c.s > s - 4.5 && c.s < s + 1.6 && !c.maneuver);
  const glows = new Map();   // fixed reports: ref → where they glow on the streets when the Fixed switch is on
  let loaded = false;

  // ---------- Vans ----------
  const park = (crew) => { crew.van.mode = 'hold'; crew.van.holdLateral = 0.72; crew.moving = false; };
  // The goal is read again when each leg ends, so a status that changes on the way is still followed.
  function follow(crew) {
    const goal = crew.goal, van = crew.van;
    if (!goal) { goHome(crew); return; }
    van.mode = 'crew'; van.holdLateral = 0; crew.moving = true;
    const arrive = () => { if (crew.goal === goal) park(crew); else follow(crew); };
    if (!traffic.routeTo(van, goal.lane, goal.s, arrive)) park(crew);
  }
  function leaveDepot(crew) {
    const van = crew.van, d = crew.door, s = joinS(d);
    traffic.reset(van, { mode: 'crew', speed: 3.3 }); van.beacon = true; van.hidden = false; van.scale = 1;
    van.x = d.x; van.z = -3.9; van.y = 0.22; van.h = -Math.PI / 2;
    crew.moving = true;
    traffic.maneuver(van, [[d.x, 0.22, -4.1], [d.x, 0.22, -2.9], [d.x - 0.12, 0.12, -1.75], [d.x - 0.7, ROAD_Y, -0.95], [d.x - 1.25, ROAD_Y, -0.85]], {
      speed: 1.5,
      wait: () => laneClear(s),
      done: () => { traffic.place(van, laneEC, s); van.mode = 'crew'; van.v = 1.2; follow(crew); },
    });
  }
  function hideVan(crew) { crew.van.hidden = true; crew.van.beacon = false; crew.van.mode = 'depot'; crew.moving = false; }
  function goHome(crew) {
    const van = crew.van, door = doors[0], s = laneEC.project(door.x + 1.3, -0.85);
    if (van.hidden) return;
    van.mode = 'crew'; van.holdLateral = 0; crew.moving = true;
    const ok = traffic.routeTo(van, laneEC, s, () => traffic.maneuver(van, [[door.x + 1.3, ROAD_Y, -0.85], [door.x + 0.55, ROAD_Y, -1.05], [door.x + 0.1, 0.14, -1.9], [door.x, 0.22, -3.0], [door.x, 0.22, -4.2]], {
      speed: 1.3, done: () => { if (crew.goal) leaveDepot(crew); else hideVan(crew); },
    }));
    if (!ok) hideVan(crew);
  }

  // ---------- Crews on foot ----------
  // They stand on the pavement beside the job, or a little before it while they are on the way.
  function sendOnFoot(crew, issue) {
    const out = issue && (crew.doing === 'on_way' || ON_SITE.includes(crew.doing)), key = out ? `${crew.doing}:${issue.ref}` : 'depot';
    if (key === crew.key) return;
    crew.key = key;
    crew.walkers.forEach((p) => people.removeWorker(p)); crew.walkers = [];
    crew.van.hidden = !out;
    if (!out) return;
    const spot = issues.workSpot(issue), back = crew.doing === 'on_way' ? SHORT_OF_SITE : 0, p = { x: issue.x, z: issue.z, h: 0 };
    if (spot) spot.lane.sample(Math.max(0.8, spot.s - back), p);
    const side = spot ? 1.35 : 0.7, x = p.x + Math.sin(p.h) * side, z = p.z + Math.cos(p.h) * side;
    Object.assign(crew.van, { x, z, h: p.h });
    for (const [i, along] of [-0.35, 0.35].entries()) {
      const w = people.addScripted({ x: x + Math.cos(p.h) * along, z: z - Math.sin(p.h) * along, h: p.h + (i ? 2.4 : 0.6), mode: 'idle' });
      if (w) { w.y = LOT; crew.walkers.push(w); }
    }
  }

  function sendVan(crew, issue) {
    if (crew.onFoot) { sendOnFoot(crew, issue); return; }
    const spot = issue && (crew.doing === 'on_way' || ON_SITE.includes(crew.doing)) ? issues.workSpot(issue) : null;
    const goal = spot && { lane: spot.lane, s: crew.doing === 'on_way' ? Math.max(0.8, spot.s - SHORT_OF_SITE) : spot.s };
    const key = goal ? `${crew.doing === 'on_way' ? 'road' : 'site'}:${issue.ref}` : 'depot';
    if (key === crew.key) return;
    crew.key = key; crew.goal = goal;
    if (!goal) { if (!crew.moving) goHome(crew); return; }
    if (crew.van.hidden) {
      // Already on site when the page opens: draw it there, not driving in.
      if (!loaded && ON_SITE.includes(crew.doing)) {
        traffic.reset(crew.van, { mode: 'crew', speed: 3.3 }); crew.van.hidden = false; crew.van.beacon = true; crew.van.scale = 1;
        traffic.place(crew.van, goal.lane, goal.s); park(crew);
      } else leaveDepot(crew);
    } else if (!crew.moving) follow(crew);
  }

  // ---------- Reports and crews from the server ----------
  function addReport(r) {
    const kind = CREW_KINDS[r.kind] ?? CREW_KINDS.roads;
    // A street light or a bin may have no free one left: then it is a pothole on the road, and there is always room for that.
    const issue = issues.spawn(kind.issue) || issues.spawn('pothole') || issues.spawn('pothole', { anywhere: true });
    if (!issue) return null;
    Object.assign(issue, { ref: r.ref, code: r.ref, dbId: r.id, street: r.place || 'Street not named', dept: r.dept, createdAt: utc(r.createdAt) });
    issue.info = { ...issue.info, label: r.title, category: r.category };
    byRef.set(r.ref, issue);
    return issue;
  }
  const utc = (iso) => Date.parse(String(iso).endsWith('Z') ? iso : `${iso}Z`);

  function addCrew(c) {
    const kind = CREW_KINDS[c.kind] ?? CREW_KINDS.roads;
    const number = c.name.match(/\d+/)?.[0] ?? String(crews.filter((x) => x.type === c.kind).length + 1);
    const crew = { id: c.id, type: c.kind, code: `${kind.code}-${number}`, door: doors[crews.length % doors.length], van: null, walkers: [], plan: [], doing: null, key: 'depot', goal: null, moving: false };
    crews.push(crew); crewById.set(c.id, crew);
    return crew;
  }
  // The truck comes from the city's own vehicle list, and changes when the crew gets or loses one.
  function equip(crew, c) {
    crew.truck = truckText(c);
    const type = drives(c) ? c.vehicle : null;
    if (crew.van && crew.vehicle === type) return;
    if (crew.van && !crew.onFoot) hideVan(crew);
    crew.walkers.forEach((p) => people.removeWorker(p)); crew.walkers = [];
    const van = type && traffic.create(type, { mode: 'crew', speed: 3.3 });
    if (van) { van.hidden = true; van.mode = 'depot'; }
    Object.assign(crew, { vehicle: type, onFoot: !van, van: van || { x: crew.door.x, z: -3.9, h: 0, hidden: true }, key: 'depot', goal: null, moving: false });
  }

  // The crew whose job this report is: the one on it now, else one that has it waiting.
  const crewOf = (issue) => crews.find((c) => c.plan[0] === issue.ref) ?? crews.find((c) => c.plan.includes(issue.ref)) ?? null;
  const jobOf = (issue) => { const c = crewOf(issue); return c && c.plan[0] === issue.ref ? c.doing : null; };

  function paint(issue) {
    const doing = jobOf(issue);
    const working = doing === 'in_progress';
    if (working && issue.status !== 'working') { const crew = crewOf(issue); issues.startWork(issue, crew.onFoot ? null : crew.van); }
    else if (!working) {
      if (issue.status === 'working') issues.stopWork(issue);
      issues.setStatus(issue, issue.live === 'review' || issue.live === 'waiting' ? 'reported' : 'assigned');
    }
    issue.meshes.ring?.material.color.set(RING[issue.live] ?? RING.review);
  }

  const reportText = (issue) => {
    if (issue.live === 'fixed') return 'Fixed';
    if (issue.live === 'review') return 'Waiting for review';
    if (issue.live === 'waiting') return 'Waiting for a crew';
    if (issue.live === 'check') return 'Done, waiting for the check';
    return { assigned: 'Given to a crew, not left yet', on_way: 'Crew on the way', arrived: 'Crew arrived', in_progress: 'Crew working on it', sent_back: 'Sent back to the crew' }[jobOf(issue)] ?? 'In a crew’s queue';
  };
  const crewStatus = (crew) => {
    const issue = byRef.get(crew.plan[0]), at = issue?.street ?? crew.plan[0];
    const text = { assigned: `Has ${crew.plan[0]}, not left yet`, on_way: `On the way to ${at}`, arrived: `Arrived at ${at}`, in_progress: `Working at ${at}`, sent_back: `${crew.plan[0]} sent back to redo` }[crew.doing] ?? 'Free at the depot';
    if (crew.emergency && !['on_way', ...ON_SITE].includes(crew.doing)) return `Going to an emergency, ${crew.emergency}`;
    return crew.plan.length > 1 ? `${text}, ${crew.plan.length - 1} more waiting` : text;
  };

  // A repaired problem is no longer drawn, so its place on the model street comes from its number: always the same one.
  function glowSpot(ref) {
    const lanes = world.net.lanes.filter((l) => !l.reserved && l.length > 7);
    let hash = 7;
    for (const ch of ref) hash = (hash * 31 + ch.charCodeAt(0)) >>> 0;
    for (let turn = 0; ; turn++) {
      const lane = lanes[(hash + turn * 5) % lanes.length], p = lane.sample(2.6 + ((hash >>> 8) + turn * 37) % 100 / 100 * (lane.length - 5.2), { x: 0, z: 0, h: 0 });
      const taken = [...glows.values(), ...byRef.values()].some((o) => Math.hypot(o.x - p.x, o.z - p.z) < 2.2);
      if (!taken || turn > 24) return { x: p.x, z: p.z };
    }
  }

  function apply(data) {
    const mine = data.reports.filter((r) => r.municipalityId === cityId);
    // A report's department decides the look of its marker: take it from a crew of the same department.
    const teams = data.crews.filter((c) => c.municipalityId === cityId);
    const kindOfDept = new Map(teams.map((c) => [c.dept, c.kind]));
    const open = new Set();
    for (const r of [...mine].sort((a, b) => utc(a.createdAt) - utc(b.createdAt))) {
      if (r.status === 'fixed') continue;
      let issue = byRef.get(r.ref);
      const fresh = !issue;
      issue ??= addReport({ ...r, kind: kindOfDept.get(r.dept) });
      if (!issue) continue;
      Object.assign(issue, { live: r.status, priority: r.priority, dept: r.dept, icon: r.icon, late: r.late });
      if (fresh && loaded) issue.isNew = true;
      open.add(r.ref);
      if (fresh && loaded) emit(`New report · ${issue.info.label}`, `${issue.ref} · ${issue.street}`, 'warn');
    }
    for (const [ref, issue] of byRef) {
      if (open.has(ref)) continue;
      const fixed = mine.some((r) => r.ref === ref && r.status === 'fixed');
      if (fixed) { issue.live = 'fixed'; glows.set(ref, { x: issue.x, z: issue.z }); issues.finish(issue); emit(`${issue.info.label} fixed`, `${ref} · ${issue.street}`, 'good'); }
      else issues.remove(issue);
      byRef.delete(ref);
    }
    const done = mine.filter((r) => r.status === 'fixed');
    for (const r of done) glows.set(r.ref, { ...(glows.get(r.ref) ?? glowSpot(r.ref)), id: r.id, ref: r.ref, title: r.title, place: r.place, closedAt: r.closedAt, today: r.fixedToday });
    for (const ref of [...glows.keys()]) if (!done.some((r) => r.ref === ref)) glows.delete(ref);
    for (const c of teams) {
      const crew = crewById.get(c.id) ?? addCrew(c);
      if (!crew) continue;
      const before = `${crew.plan[0]}:${crew.doing}`;
      Object.assign(crew, { name: c.name, dept: c.dept, leader: c.leader, plan: c.plan, doing: c.doing, emergency: c.emergency, vehicleNote: c.vehicleNote });
      equip(crew, c);
      sendVan(crew, byRef.get(c.plan[0]));
      if (loaded && `${c.plan[0]}:${c.doing}` !== before) emit(`${c.name}: ${crewStatus(crew)}`, c.plan[0] ?? '', c.doing === 'in_progress' ? 'good' : '');
    }
    for (const issue of byRef.values()) paint(issue);
    loaded = true;
  }

  return {
    apply, crews, glows, crewOf, crewStatus, reportText,
    on(fn) { listeners.add(fn); return () => listeners.delete(fn); },
  };
}
