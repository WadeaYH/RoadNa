"use strict";

// Which reports stand so close together that a map draws them as one mark. Only the rule: no map tool and no page in here.
// Every map uses it (js/map-group-view.js draws the marks). Tests: BackEnd/RoadNa.Tests/Scripts/map-groups.test.mjs.
//
// The oldest report holds its place, and every newer one closer than `near` pixels joins it. So the same reports at the same
// zoom always give the same groups, in any order, and a new report never moves or splits a group that is already there.
globalThis.RoadNaGroups = (() => {
  // One pin is 44 px wide with its rim: closer than this and they lie on each other.
  const NEAR = 52;
  // The most pins that open around one spot. More stay one mark, and its list opens them.
  const FAN = 12;

  /** Where a place is on the flat map of the whole world, in pixels at this zoom. Moving or turning a map does not change it. */
  function pixels(lat, lng, zoom, tile = 256) {
    const size = tile * 2 ** zoom, sin = Math.sin((Number(lat) * Math.PI) / 180);
    return { x: ((Number(lng) + 180) / 360) * size, y: (0.5 - Math.log((1 + sin) / (1 - sin)) / (4 * Math.PI)) * size };
  }

  // Pins around one spot, the first one on top. The circle grows with their number, so they never touch.
  function around(count) {
    const radius = Math.max(40, (count * 50) / (2 * Math.PI));
    return Array.from({ length: count }, (_, i) => {
      const turn = (i / count) * 2 * Math.PI - Math.PI / 2;
      return { dx: Math.round(Math.cos(turn) * radius), dy: Math.round(Math.sin(turn) * radius) };
    });
  }

  // How far something has to step aside, so that it does not lie under the report that is open.
  function aside(spot, open, near) {
    const x = spot.x - open.x, y = spot.y - open.y, far = Math.hypot(x, y);
    if (far >= near) return { dx: 0, dy: 0 };
    if (far < 1) return { dx: 0, dy: near };
    return { dx: Math.round((x / far) * near - x), dy: Math.round((y / far) * near - y) };
  }

  /**
   * `points`: [{ id, x, y }], x and y in pixels. `open`: the id of the report that is open, which always keeps its own pin.
   * `closest`: the map cannot come closer, so a small group opens around its spot.
   * Answers with `groups` [{ key, at, ids, dx, dy }], `singles` [{ id, dx, dy }] and `fans` [{ key, at, pins }]. `at` is the report
   * whose place it is, dx and dy are pixels on the screen from there. Every id comes back exactly once, in a group or alone.
   */
  function group(points, { near = NEAR, fan = FAN, open = null, closest = false } = {}) {
    const sorted = [...points].sort((a, b) => a.id - b.id), first = [];
    for (const p of sorted) {
      const home = first.find((g) => Math.hypot(g.at.x - p.x, g.at.y - p.y) < near);
      if (home) home.all.push(p); else first.push({ at: p, all: [p] });
    }
    const opened = open === null ? null : sorted.find((p) => p.id === open) ?? null;
    const answer = { groups: [], singles: [], fans: [] };
    for (const { at, all } of first) {
      if (all.length === 1 && all[0] === opened) { answer.singles.push({ id: at.id, dx: 0, dy: 0 }); continue; }
      if (closest && all.length > 1 && all.length <= fan) {
        // Each pin opens from its own place, also when the places are a few pixels apart.
        const pins = around(all.length).map((step, i) => ({ id: all[i].id, dx: Math.round(at.x - all[i].x) + step.dx, dy: Math.round(at.y - all[i].y) + step.dy }));
        answer.singles.push(...pins);
        answer.fans.push({ key: `f${at.id}`, at: at.id, pins: around(all.length) });
        continue;
      }
      const rest = all.filter((p) => p !== opened);
      if (rest.length < all.length) answer.singles.push({ id: opened.id, dx: 0, dy: 0 });
      const one = rest.length === 1, spot = one ? rest[0] : at, step = opened ? aside(spot, opened, near) : { dx: 0, dy: 0 };
      if (one) answer.singles.push({ id: spot.id, ...step });
      else answer.groups.push({ key: `g${at.id}`, at: at.id, ids: rest.map((p) => p.id), ...step });
    }
    return answer;
  }

  /** How many of each state, in the order given. States that are not there are left out. */
  const parts = (items, states) => states.map((state) => ({ state, count: items.filter((i) => i.status === state).length })).filter((p) => p.count > 0);

  return { NEAR, FAN, pixels, group, parts };
})();
