// The rule that puts reports in the same place under one mark (wwwroot/js/map-groups.js). Runs with `node --test`,
// and with the other tests through Scripts/MapGroupsTests.cs.
import { test } from "node:test";
import assert from "node:assert/strict";
import "../../RoadNa.Web/wwwroot/js/map-groups.js";

const { group, pixels, parts, NEAR, FAN } = globalThis.RoadNaGroups;
// Always the same "random" places, so a failure can be repeated.
const dice = (seed) => () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 2 ** 32; };
const shuffled = (list, next) => list.map((x) => [next(), x]).sort((a, b) => a[0] - b[0]).map(([, x]) => x);
const city = (count, seed = 7) => { const next = dice(seed); return Array.from({ length: count }, (_, i) => ({ id: i + 1, lat: 32.54 + next() * 0.03, lng: 35.83 + next() * 0.03 })); };
const at = (reports, zoom) => reports.map((r) => ({ id: r.id, ...pixels(r.lat, r.lng, zoom) }));
const idsOf = (a) => [...a.groups.flatMap((g) => g.ids), ...a.singles.map((s) => s.id)].sort((x, y) => x - y);

for (const count of [2, 40, 500]) {
  test(`${count} reports: the same groups in any order, and every report exactly once`, () => {
    const reports = city(count), next = dice(3);
    for (let zoom = 8; zoom <= 18; zoom++) {
      const expected = group(at(reports, zoom));
      for (let i = 0; i < 5; i++) assert.deepEqual(group(at(shuffled(reports, next), zoom)), expected);
      assert.deepEqual(idsOf(expected), reports.map((r) => r.id));
    }
  });

  test(`${count} reports: no mark lies on another mark or pin`, () => {
    for (let zoom = 8; zoom <= 18; zoom++) {
      const points = at(city(count), zoom), place = new Map(points.map((p) => [p.id, p])), a = group(points);
      const drawn = [...a.groups.map((g) => place.get(g.at)), ...a.singles.map((s) => place.get(s.id))];
      drawn.forEach((p, i) => drawn.slice(i + 1).forEach((q) => assert.ok(Math.hypot(p.x - q.x, p.y - q.y) >= NEAR)));
    }
  });
}

test("a new report never moves or splits a group that is already there", () => {
  const reports = city(200), place = { 13: null, 15: null, 17: null };
  for (const zoom of Object.keys(place).map(Number)) {
    const before = group(at(reports.slice(0, 150), zoom));
    const after = group(at(reports, zoom));
    for (const g of before.groups) {
      const now = after.groups.find((x) => x.key === g.key);
      assert.equal(now.at, g.at);
      assert.deepEqual(now.ids.filter((id) => id <= 150), g.ids);
    }
  }
});

test("moving the map changes nothing: only the zoom counts", () => {
  const points = at(city(80), 14);
  assert.deepEqual(group(points.map((p) => ({ ...p, x: p.x - 4000, y: p.y + 900 }))), group(points));
});

test("the closer the map, the fewer reports are hidden in groups", () => {
  const hidden = [10, 13, 16, 18].map((zoom) => group(at(city(300), zoom)).groups.reduce((sum, g) => sum + g.ids.length - 1, 0));
  assert.deepEqual([...hidden].sort((a, b) => b - a), hidden);
});

test("the open report keeps its own pin, and nothing lies on it", () => {
  const same = Array.from({ length: 40 }, (_, i) => ({ id: i + 1, x: 100, y: 100 }));
  for (const open of [1, 17, 40]) {
    const a = group(same, { open });
    assert.deepEqual(a.singles, [{ id: open, dx: 0, dy: 0 }]);
    assert.equal(a.groups[0].ids.length, 39);
    assert.ok(Math.hypot(a.groups[0].dx, a.groups[0].dy) >= NEAR);
    assert.deepEqual(idsOf(a), same.map((p) => p.id));
  }
});

test("two on the same spot: open one and the other stands beside it", () => {
  const a = group([{ id: 1, x: 5, y: 5 }, { id: 2, x: 5, y: 5 }], { open: 2 });
  assert.equal(a.groups.length, 0);
  assert.deepEqual(a.singles, [{ id: 2, dx: 0, dy: 0 }, { id: 1, dx: 0, dy: NEAR }]);
});

test("an open report that is not on the map (a filter hides it) changes nothing", () => {
  const points = at(city(40), 13);
  assert.deepEqual(group(points, { open: 999 }), group(points));
});

test("at the closest zoom a small group opens around its spot, a big one stays a mark", () => {
  const spot = (count) => Array.from({ length: count }, (_, i) => ({ id: i + 1, x: 0, y: 0 }));
  for (const count of [2, 3, FAN]) {
    const a = group(spot(count), { closest: true });
    assert.equal(a.groups.length, 0);
    assert.equal(a.singles.length, count);
    a.singles.forEach((p, i) => a.singles.slice(i + 1).forEach((q) => assert.ok(Math.hypot(p.dx - q.dx, p.dy - q.dy) >= 46, `${count}: two pins touch`)));
  }
  assert.equal(group(spot(FAN + 1), { closest: true }).groups[0].ids.length, FAN + 1);
});

test("reports a few pixels apart open around one spot", () => {
  const points = [{ id: 1, x: 100, y: 100 }, { id: 2, x: 110, y: 94 }], a = group(points, { closest: true });
  const drawn = a.singles.map((s) => { const p = points.find((q) => q.id === s.id); return [p.x + s.dx, p.y + s.dy]; });
  assert.deepEqual(drawn, [[100, 60], [100, 140]]);
});

test("the parts of the ring add up", () => {
  const items = ["progress", "review", "progress", "check"].map((status) => ({ status }));
  assert.deepEqual(parts(items, ["review", "waiting", "progress", "check"]), [{ state: "review", count: 1 }, { state: "progress", count: 2 }, { state: "check", count: 1 }]);
});
