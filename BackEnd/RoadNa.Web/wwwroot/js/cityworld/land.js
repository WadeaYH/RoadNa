import * as THREE from './three.js';
import { Builder, C, rng, ease, lerp, roundedRectShape } from './kit.js';
import { BOARD, RING, ROAD } from './layout.js';
import { filler, villa, LOT } from './buildings.js';
import * as P from './props.js';
import { createGlows } from './fx.js';

// The country around the city: the roads go on, then neighborhoods, fields and olive groves, then hills.
// It is scenery only. No report, crew or vehicle is ever placed here.
const FLAT = 74, SIZE = 200, GROUND = -0.03;
const height = (x, z) => {
  const r = Math.hypot(x, z), hill = 6 + 4 * Math.sin(x * 0.045 + 1.3) * Math.cos(z * 0.05) + 3 * Math.sin(x * 0.021 - z * 0.033);
  return GROUND + ease(r, FLAT, FLAT + 62) * hill;
};

export function createLand(root, mats, { small = false } = {}) {
  const R = rng(77), group = new THREE.Group(); group.name = 'land'; root.add(group);
  const add = (b, o) => { const m = b.toMesh(mats, ['solid', 'facet', 'foliage', 'lamp'], o); if (m) group.add(m); return m; };

  // --- The ground: flat near the city, then hills in large facets -------------------------------
  const cells = small ? 54 : 84, plane = new THREE.PlaneGeometry(SIZE * 2, SIZE * 2, cells, cells).toNonIndexed(); plane.rotateX(-Math.PI / 2);
  {
    const p = plane.attributes.position, colors = new Float32Array(p.count * 3), c = new THREE.Color();
    const near = new THREE.Color('#a9b78f'), dry = new THREE.Color('#cdbf92'), sage = new THREE.Color('#93ad80'), stone = new THREE.Color('#c9b793');
    for (let i = 0; i < p.count; i += 3) {
      let mx = 0, mz = 0, my = 0;
      for (let j = 0; j < 3; j++) { const x = p.getX(i + j), z = p.getZ(i + j), y = height(x, z); p.setY(i + j, y); mx += x / 3; mz += z / 3; my += y / 3; }
      const far = ease(Math.hypot(mx, mz), 48, 96), n = 0.5 + 0.5 * Math.sin(mx * 0.09 + Math.sin(mz * 0.07) * 2) * Math.cos(mz * 0.08);
      c.copy(near).lerp(n > 0.55 ? dry : sage, far * (0.35 + 0.5 * n)).lerp(stone, ease(my, 7, 13) * 0.6).multiplyScalar(0.96 + R() * 0.07);
      for (let j = 0; j < 3; j++) c.toArray(colors, (i + j) * 3);
    }
    plane.setAttribute('color', new THREE.BufferAttribute(colors, 3)); plane.computeVertexNormals();
    const ground = new THREE.Mesh(plane, mats.facet); ground.receiveShadow = true; ground.matrixAutoUpdate = false; group.add(ground);
  }

  // --- The four main streets go on out of the city ----------------------------------------------
  const roads = new Builder(), lamps = [];
  for (const [dx, dz] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
    const ring = (dx ? RING.hx : RING.hz) + ROAD.half, edge = dx ? BOARD.hx : BOARD.hz, wide = ROAD.half * 2, ry = dx ? 0 : Math.PI / 2;
    const strip = (from, to, y0, y1, w, color) => {   // one flat piece of road between two distances from the middle
      const mid = (from + to) / 2, len = Math.hypot(to - from, y1 - y0), sign = dx || -dz;
      roads.box(len + 0.04, 0.05, w, color, dx * mid, (y0 + y1) / 2 - 0.05, dz * mid, { ry, rz: Math.atan2(y1 - y0, to - from) * sign });
    };
    strip(ring, ring + ROAD.walk + 0.1, LOT + 0.02, LOT + 0.02, wide, C.road);   // over the sidewalk of the ring
    strip(ring + ROAD.walk + 0.1, edge + 1, 0.06, 0.06, wide, C.road);
    const Y = (d) => Math.max(0.04, height(dx * d, dz * d) + 0.12);
    for (let d = edge + 1; d < 168; d += 4) {
      strip(d, d + 4, Y(d), Y(d + 4), wide, C.road);
      for (const k of [0.6, 2.6]) strip(d + k, d + k + 0.95, lerp(Y(d), Y(d + 4), k / 4) + 0.012, lerp(Y(d), Y(d + 4), (k + 0.95) / 4) + 0.012, 0.07, C.roadLine);
    }
    for (let d = edge + 3, i = 0; d < FLAT; d += 9, i++) {
      const s = i % 2 ? 1 : -1, x = dx * d + dz * s * 2.1, z = dz * d + dx * s * 2.1;
      roads.push(0, -0.2, 0); P.streetLamp(roads, x, z, dx ? s * Math.PI / 2 : (s > 0 ? Math.PI : 0), lamps); roads.pop();
    }
  }
  lamps.forEach((l) => { l.y -= 0.2; });
  add(roads);

  // --- What is drawn many times -----------------------------------------------------------------
  const kinds = new Map(), v = new THREE.Vector3(), s = new THREE.Vector3(), q = new THREE.Quaternion(), UP = new THREE.Vector3(0, 1, 0);
  const model = (name, make) => { const b = new Builder(); make(b); kinds.set(name, { b, at: [] }); };
  const put = (name, x, z, size = 1, ry = R() * 6.28) => kinds.get(name).at.push(new THREE.Matrix4().compose(v.set(x, height(x, z), z), q.setFromAxisAngle(UP, ry), s.setScalar(size)));
  model('olive', (b) => P.olive(b, 0, 0, { y: 0 }));
  model('cypress', (b) => P.cypress(b, 0, 0, { y: 0 }));
  model('tree', (b) => P.roundTree(b, 0, 0, { y: 0 }));
  model('tree2', (b) => P.roundTree(b, 0, 0, { y: 0, tint: 2 }));
  [[4.0, 3.2, 2], [3.6, 3.2, 1], [4.2, 3.4, 3], [3.8, 3.0, 2], [3.4, 3.4, 4]].forEach(([w, d, f], i) => model(`house${i}`, (b) => filler(b, 0, 0, w, d, f, 0, R, { y: 0, lite: true, color: '#f0e8da', tanks: 1 + i % 2 })));
  model('house5', (b) => villa(b, 3.4, 3.4, R, '#f3ecdf'));
  const TINTS = ['#fffaf0', '#f3dcc0', '#efd6bd', '#e6cfa4', '#ece8dd', '#f7ead3', '#e0c8a8'].map((c) => new THREE.Color(c));   // one drawing, many stone colours
  const tree = (x, z, k = 1) => put(R.pick(['tree', 'tree2', 'cypress', 'olive']), x, z, k * R.range(0.8, 1.15));
  const house = (x, z, ry, low = false) => put(R() < (low ? 0.42 : 0.18) ? 'house5' : `house${low ? R.int(0, 1) : R.int(0, 4)}`, x, z, R.range(0.94, 1.06), ry);

  // --- Neighborhoods and fields, in the blocks between the roads -----------------------------------
  const land = new Builder(), W = 13.6, D = 10.6;
  const field = (cx, cz, base, row, high) => {
    land.slab(roundedRectShape(cx - W / 2, cz - D / 2, cx + W / 2, cz + D / 2, 0.8), 0.05, base, GROUND);
    const n = 11, along = R() < 0.5;
    for (let i = 0; i < n; i++) {
      const o = (i + 0.5) / n - 0.5;
      if (along) land.box(W - 1.3, high, 0.42, row, cx, GROUND + 0.05, cz + o * (D - 0.8)); else land.box(0.42, high, D - 1.2, row, cx + o * (W - 0.8), GROUND + 0.05, cz);
    }
    if (R() < 0.45) land.box(W, 0.3, 0.2, C.stone3, cx, GROUND, cz + (R() < 0.5 ? 1 : -1) * (D / 2 + 0.45));   // a dry stone wall
  };
  for (const sx of [1, -1]) for (const sz of [1, -1]) for (let i = 0; i < 5; i++) for (let j = 0; j < 6; j++) {
    const cx = sx * (3.2 + W / 2 + i * 15.6), cz = sz * (3.2 + D / 2 + j * 12.1), out = Math.max(Math.abs(cx) - W / 2 - BOARD.hx, Math.abs(cz) - D / 2 - BOARD.hz);
    if (out < 0.2 || Math.hypot(cx, cz) > FLAT - 3) continue;
    const pick = R();
    if (pick < 0.86 - out * 0.034) {
      land.slab(roundedRectShape(cx - W / 2, cz - D / 2, cx + W / 2, cz + D / 2, 1), 0.04, out < 10 ? '#d9cdb4' : '#b9cba2', GROUND);
      for (const k of [-1, 0, 1]) for (const m of [-1, 1]) {
        const x = cx + k * 4.5, z = cz + m * 2.75;
        if (R() < 0.76 - out * 0.012) house(x, z, m > 0 ? 0 : Math.PI, out > 9); else { land.box(3.4, 0.03, 3.4, C.grass, x, GROUND + 0.04, z); tree(x - 0.8, z + 0.5); tree(x + 0.9, z - 0.6, 0.9); }
      }
      for (const k of [-2.25, 2.25]) tree(cx + k, cz + R.range(-0.4, 0.4), 0.7);
    } else if (pick < 0.7 && out > 10 || R() < 0.42) {
      land.slab(roundedRectShape(cx - W / 2, cz - D / 2, cx + W / 2, cz + D / 2, 0.8), 0.04, '#c5b387', GROUND);
      for (let a = 0; a < 5; a++) for (let b = 0; b < 4; b++) put('olive', cx + (a - 2) * 2.6 + R.range(-0.2, 0.2), cz + (b - 1.5) * 2.5 + R.range(-0.2, 0.2), R.range(0.8, 1));
    } else field(cx, cz, ...R.pick([['#cfb878', '#e0cc8d', 0.2], ['#a88663', '#8fb06c', 0.16], ['#a88663', '#b89672', 0.09], ['#9db57f', '#84a567', 0.22]]));
    if (out > 6 && R() < 0.4) for (let k = 0; k < 6; k++) put('cypress', cx + sx * (W / 2 + 0.95), cz - D / 2 + 1 + k * 1.7, R.range(0.85, 1.1));   // a windbreak
  }

  // --- Villages and trees on the hills ----------------------------------------------------------
  const off = (x, z) => Math.abs(x) > 4.5 && Math.abs(z) > 4.5;
  for (let i = 0; i < (small ? 130 : 300); i++) { const a = R() * 6.283, r = R.range(FLAT, 150), x = Math.cos(a) * r, z = Math.sin(a) * r; if (off(x, z)) put(R() < 0.6 ? 'olive' : R() < 0.5 ? 'cypress' : 'tree2', x, z, R.range(0.9, 1.7)); }
  for (let i = 0; i < 9; i++) { const a = i / 9 * 6.283 + 0.35, r = R.range(FLAT + 12, 118), x = Math.cos(a) * r, z = Math.sin(a) * r; for (let k = 0; k < 5; k++) { const hx = x + (k % 3 - 1) * 5.2 + R.range(-0.8, 0.8), hz = z + (k > 2 ? 5 : 0) + R.range(-0.8, 0.8); if (off(hx, hz)) house(hx, hz, a + R.range(-0.3, 0.3), true); } }
  add(land, { cast: false });
  for (const [name, { b, at }] of kinds) {
    if (!at.length) continue;
    const one = b.toMesh(mats, ['solid', 'foliage', 'glass', 'metal'], {}), many = new THREE.InstancedMesh(one.geometry, one.material, at.length);
    at.forEach((m, i) => { many.setMatrixAt(i, m); if (name.startsWith('house')) many.setColorAt(i, TINTS[(i * 5 + i % 3) % TINTS.length]); }); many.castShadow = many.receiveShadow = true; many.matrixAutoUpdate = false; many.computeBoundingSphere(); group.add(many);
  }

  const glows = createGlows(group, lamps);
  return { group, glows, dispose() { group.traverse((o) => { o.geometry?.dispose(); if (o.isInstancedMesh) o.dispose(); }); glows.dispose(); } };
}
