import { SPOTS } from './layout.js';
import { ROAD_Y } from './vehicles.js';

// The city's real crews and open reports on the model streets. Nothing here moves a job forward: a crew's status
// changes only when its team leader changes it, and the page hears of it by asking the server again.
// Where things stand on the streets is illustrative: the model is not a map, and no vehicle sends GPS.
export const CREW_KINDS = {
  roads: { code: 'R', issue: 'pothole', truck: 'Asphalt patch truck' },
  lighting: { code: 'L', issue: 'light', truck: 'Bucket truck' },
  sanitation: { code: 'S', issue: 'trash', truck: 'Compactor truck' },
  parks: { code: 'P', issue: 'trash', truck: 'Compactor truck' },
  drainage: { code: 'D', issue: 'drain', truck: 'Jetter tanker' },
};
const ON_SITE = ['arrived', 'in_progress'];
// The same rule as the server: a crew with jobs it has not set out for yet can still be given one.
export const isBusy = (crew) => ['on_way', ...ON_SITE].includes(crew.doing);
const SHORT_OF_SITE = 6; // a crew "on the way" stops this far before the spot until it presses "Arrived"

export function createLiveCity(engine, { cityId }) {
  const { world, traffic, issues } = engine;
  const listeners = new Set();
  const emit = (title, detail, tone = '') => listeners.forEach((fn) => fn({ title, detail, tone }));
  const byRef = new Map(), crews = [], crewById = new Map();
  const laneEC = world.net.byId.get('E>C'), doors = SPOTS.depotDoors;
  const joinS = (door) => laneEC.project(door.x - 1.25, -0.85);
  const laneClear = (s) => !traffic.cars.some((c) => !c.hidden && c.piece === laneEC && c.s > s - 4.5 && c.s < s + 1.6 && !c.maneuver);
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

  function sendVan(crew, issue) {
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
    const issue = issues.spawn(kind.issue) || issues.spawn('pothole') || issues.spawn('drain');
    if (!issue) return null;
    Object.assign(issue, { ref: r.ref, code: r.ref, dbId: r.id, street: r.place || 'Street not named', dept: r.dept, createdAt: utc(r.createdAt) });
    issue.info = { ...issue.info, label: r.title, category: r.category };
    byRef.set(r.ref, issue);
    return issue;
  }
  const utc = (iso) => Date.parse(String(iso).endsWith('Z') ? iso : `${iso}Z`);

  function addCrew(c) {
    const kind = CREW_KINDS[c.kind] ?? CREW_KINDS.roads;
    const van = traffic.create(c.vehicle, { mode: 'crew', speed: 3.3 }) || traffic.create('patch', { mode: 'crew', speed: 3.3 });
    if (!van) return null;
    van.hidden = true; van.mode = 'depot';
    const number = c.name.match(/\d+/)?.[0] ?? String(crews.filter((x) => x.type === c.kind).length + 1);
    const crew = { id: c.id, type: c.kind, code: `${kind.code}-${number}`, truck: kind.truck, door: doors[crews.length % doors.length], van, plan: [], doing: null, key: 'depot', goal: null, moving: false };
    crews.push(crew); crewById.set(c.id, crew);
    return crew;
  }

  // The crew whose job this report is: the one on it now, else one that has it waiting.
  const crewOf = (issue) => crews.find((c) => c.plan[0] === issue.ref) ?? crews.find((c) => c.plan.includes(issue.ref)) ?? null;
  const jobOf = (issue) => { const c = crewOf(issue); return c && c.plan[0] === issue.ref ? c.doing : null; };

  function paint(issue) {
    const doing = jobOf(issue);
    const working = doing === 'in_progress';
    if (working && issue.status !== 'working') issues.startWork(issue, crewOf(issue).van);
    else if (!working) {
      if (issue.status === 'working') issues.stopWork(issue);
      issues.setStatus(issue, issue.live === 'review' || issue.live === 'waiting' ? 'reported' : 'assigned');
    }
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
    return crew.plan.length > 1 ? `${text} · ${crew.plan.length - 1} more waiting` : text;
  };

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
      issue.live = r.status; issue.priority = r.priority; issue.dept = r.dept;
      open.add(r.ref);
      if (fresh && loaded) emit(`New report · ${issue.info.label}`, `${issue.ref} · ${issue.street}`, 'warn');
    }
    for (const [ref, issue] of byRef) {
      if (open.has(ref)) continue;
      const fixed = mine.some((r) => r.ref === ref && r.status === 'fixed');
      if (fixed) { issue.live = 'fixed'; issues.finish(issue); emit(`${issue.info.label} fixed`, `${ref} · ${issue.street}`, 'good'); }
      else issues.remove(issue);
      byRef.delete(ref);
    }
    for (const c of teams) {
      const crew = crewById.get(c.id) ?? addCrew(c);
      if (!crew) continue;
      const before = `${crew.plan[0]}:${crew.doing}`;
      Object.assign(crew, { name: c.name, dept: c.dept, leader: c.leader, plan: c.plan, doing: c.doing });
      sendVan(crew, byRef.get(c.plan[0]));
      if (loaded && `${c.plan[0]}:${c.doing}` !== before) emit(`${c.name}: ${crewStatus(crew)}`, c.plan[0] ?? '', c.doing === 'in_progress' ? 'good' : '');
    }
    for (const issue of byRef.values()) paint(issue);
    loaded = true;
  }

  return {
    apply, crews, crewOf, crewStatus, reportText,
    on(fn) { listeners.add(fn); return () => listeners.delete(fn); },
  };
}
