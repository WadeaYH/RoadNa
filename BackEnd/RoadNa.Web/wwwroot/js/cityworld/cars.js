import * as THREE from './three.js';
import { Builder, C, clamp, lerp, smooth } from './kit.js';

// The vehicles of RoadNa, drawn once and used everywhere: the 3D city, the Live map, the home film and the pictures.
// A body is one smooth skin made from cross-sections along the car. Glass, lamps, door lines and badges are cut from
// flat shapes and laid onto that skin, so they follow its curves. Wheels are separate, because they roll.
// Kinds: paint (takes the colour of the car), glass, trim, chrome, head, tail, beacon.

let Q = 1; // detail: 1 is close up, 2 is a street full of cars
const INK = '#1b2428', GLASS = '#1d2f37', RUBBER = '#20272a', STEEL = '#b3bdbb', SEAM = '#273236';

// Monotone cubic through [x, y] points: a profile without bumps between them.
function profile(pts) {
  const n = pts.length, d = [], m = [];
  for (let i = 0; i < n - 1; i++) d.push((pts[i + 1][1] - pts[i][1]) / (pts[i + 1][0] - pts[i][0]));
  m[0] = d[0]; m[n - 1] = d[n - 2];
  for (let i = 1; i < n - 1; i++) m[i] = d[i - 1] * d[i] <= 0 ? 0 : (2 * d[i - 1] * d[i]) / (d[i - 1] + d[i]);
  return (x) => {
    if (x <= pts[0][0]) return pts[0][1];
    if (x >= pts[n - 1][0]) return pts[n - 1][1];
    let i = 0; while (x > pts[i + 1][0]) i++;
    const h = pts[i + 1][0] - pts[i][0], t = (x - pts[i][0]) / h, t2 = t * t, t3 = t2 * t;
    return (2 * t3 - 3 * t2 + 1) * pts[i][1] + (t3 - 2 * t2 + t) * h * m[i] + (-2 * t3 + 3 * t2) * pts[i + 1][1] + (t3 - t2) * h * m[i + 1];
  };
}
const SIDE = profile([[0, 0.9], [0.1, 0.965], [0.3, 0.992], [0.52, 1], [0.8, 0.985], [1, 0.95]]);

// Everything without a kind of its own is trim.
class Kit extends Builder {
  bucket(kind) { return super.bucket(kind === 'solid' ? 'trim' : kind); }
  box(w, h, d, color, x, y, z, o = {}) { return super.box(w, h, d, color, x, y, z, Q > 1 && Math.min(w, h, d) < 0.06 ? { ...o, r: 0 } : o); }
  cyl(r, h, color, x, y, z, o = {}) { return super.cyl(r, h, color, x, y, z, Q > 1 ? { ...o, seg: Math.max(6, Math.round((o.seg ?? 10) * 0.6)) } : o); }
}

/** The skin of a car or a cab. All sizes are in city units; x is forward, y up. */
class Skin {
  constructor(o) {
    this.o = o = { nF: 6, nR: 7, sill: 0.115, lift: 0.012, roof: 0.76, crown: 0.012, round: 0.05, leanF: 0.3, leanR: 0.2, wheels: [], arch: 0, wy: 0, cx: 0, hips: 0.022, step: 0.035, ...o };
    this.top = profile(o.top); this.belt = profile(o.belt);
    const h = o.L / 2, xs = [], add = (x) => { if (x >= -h && x <= h) xs.push(x); };
    for (const [n, s] of [[o.nF, 1], [o.nR, -1]]) for (const a of Q > 1 ? [0, 3, 9, 18, 30, 44] : [0, 2, 5, 9, 14, 20, 27, 35, 44]) add(s * h * Math.pow(Math.cos((a * Math.PI) / 180), 2 / n));
    for (let x = -h * 0.93; x < h * 0.93; x += o.step * Q) add(x);
    for (const w of o.wheels) for (const k of Q > 1 ? [0, 0.35, 0.65, 0.86, 0.97, 1.002] : [0, 0.22, 0.42, 0.6, 0.75, 0.86, 0.94, 0.985, 1.002]) { add(w + o.arch * k); add(w - o.arch * k); }
    xs.sort((a, b) => a - b);
    this.xs = xs.filter((x, i) => !i || x - xs[i - 1] > (Math.abs(x) > h * 0.98 ? 1e-6 : 0.0016));
    this.build();
  }
  section(x) {
    const { L, W, nF, nR, sill, lift, wheels, arch, wy, round, crown, roof, hips } = this.o;
    const u = Math.abs(x) / (L / 2), n = x >= 0 ? nF : nR, w = (W / 2) * Math.pow(Math.max(0, 1 - Math.pow(u, n)), 1 / n);
    const yt = this.top(x), bl = Math.min(this.belt(x), yt - 0.055), full = this.belt(x);
    let yb = sill + lift * Math.pow(u, 12), bulge = 0;
    for (const c of wheels) { const d = Math.abs(x - c); if (d < arch) yb = Math.max(yb, wy + Math.sqrt(arch * arch - d * d)); bulge += Math.exp(-Math.pow((x - c) / (arch * 1.1), 2)); }
    yb = Math.min(yb, bl - 0.012);
    const pts = [], g = clamp((yt - bl - 0.055) / 0.13, 0, 1);
    for (let i = 0; i <= 8; i++) {
      const y = lerp(yb, bl, i / 8), k = clamp((y - sill) / (full - sill), 0, 1);
      pts.push([y, w * SIDE(k) * (1 + hips * bulge * (1 - k * 0.6))]);
    }
    const z0 = pts[8][1] * lerp(0.985, 0.955, g), zr = w * lerp(0.9, roof, smooth(g)), rc = Math.min(round, (yt - bl) * 0.6), ye = yt - rc;
    for (let i = 0; i <= 4; i++) { const t = i / 4; pts.push([lerp(bl + 0.004, ye, t), lerp(z0, zr, Math.pow(t, 1.12))]); }
    for (let i = 1; i <= 5; i++) { const a = (i / 5) * Math.PI / 2; pts.push([ye + rc * Math.sin(a), zr - rc * 1.35 * (1 - Math.cos(a)) * Math.min(1, w * 8)]); }
    const ze = pts[pts.length - 1][1];
    for (let i = 1; i <= 5; i++) { const t = 1 - i / 5; pts.push([yt + crown * (1 - t * t) * Math.min(1, w * 5), ze * t]); }
    return pts;
  }
  shear(x, y) {
    const { L, leanF, leanR, nose = 0.2 } = this.o, u = Math.abs(x) / (L / 2), k = smooth(clamp((u - 0.7) / 0.3, 0, 1));
    return x - Math.sign(x) * k * ((x > 0 ? leanF : leanR) * Math.max(0, y - nose) + 0.45 * Math.max(0, 0.165 - y));
  }
  build() {
    const rows = this.xs.map((x) => this.section(x)), M = rows[0].length, N = M * 2 - 1, pos = [], idx = [], cx = this.o.cx;
    rows.forEach((r, i) => {
      for (let j = 0; j < N; j++) { const q = j < M ? r[j] : r[N - 1 - j]; pos.push(this.shear(this.xs[i], q[0]) + cx, q[0], (j < M ? 1 : -1) * q[1]); }
    });
    for (let i = 0; i < rows.length - 1; i++) for (let j = 0; j < N - 1; j++) { const a = i * N + j, b = a + 1, c = a + N, d = c + 1; idx.push(a, c, b, b, c, d); }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setIndex(idx); g.computeVertexNormals();
    const mid = Math.floor(rows.length / 2) * N + M - 1, nn = g.attributes.normal;
    if (nn.getY(mid) < 0) { for (let i = 0; i < idx.length; i += 3) [idx[i], idx[i + 1]] = [idx[i + 1], idx[i]]; g.setIndex(idx); g.computeVertexNormals(); }
    this.p = pos; this.n = g.attributes.normal.array; this.i = idx; this.geometry = g.toNonIndexed(); g.dispose();
    this.maps = {};
  }
  // Which triangles stand under a point, seen from one side. axis 0: from the front or back, 1: from above, 2: from the side.
  map(axis) {
    if (this.maps[axis]) return this.maps[axis];
    const [U, V] = [[2, 1], [0, 2], [0, 1]][axis], cells = new Map(), S = 0.06, key = (a, b) => a * 4096 + b + 2048;
    for (let t = 0; t < this.i.length; t += 3) {
      const q = [0, 1, 2].map((k) => this.i[t + k] * 3), us = q.map((a) => this.p[a + U]), vs = q.map((a) => this.p[a + V]);
      for (let a = Math.floor(Math.min(...us) / S); a <= Math.floor(Math.max(...us) / S); a++) for (let b = Math.floor(Math.min(...vs) / S); b <= Math.floor(Math.max(...vs) / S); b++) {
        const c = key(a, b); if (!cells.has(c)) cells.set(c, []); cells.get(c).push(q);
      }
    }
    return (this.maps[axis] = { U, V, find: (u, v) => cells.get(key(Math.floor(u / S), Math.floor(v / S))) || [] });
  }
  hit(axis, sign, u, v) {
    const { U, V, find } = this.map(axis);
    let best = null, far = -Infinity; // the outside only: never the inner side of the far wall
    for (const [a, b, c] of find(u, v)) {
      const { p, n } = this; if ((n[a + axis] + n[b + axis] + n[c + axis]) * sign <= 0) continue; const ax = p[a + U], ay = p[a + V], bx = p[b + U] - ax, by = p[b + V] - ay, qx = p[c + U] - ax, qy = p[c + V] - ay, det = bx * qy - by * qx;
      if (Math.abs(det) < 1e-12) continue;
      const s = ((u - ax) * qy - (v - ay) * qx) / det, t = ((v - ay) * bx - (u - ax) * by) / det;
      if (s < -1e-4 || t < -1e-4 || s + t > 1.0001) continue;
      const r = 1 - s - t, d = (p[a + axis] * r + p[b + axis] * s + p[c + axis] * t) * sign;
      if (d <= far) continue;
      far = d;
      const N = [0, 1, 2].map((k) => n[a + k] * r + n[b + k] * s + n[c + k] * t), l = Math.hypot(...N) || 1;
      best = { p: [0, 1, 2].map((k) => p[a + k] * r + p[b + k] * s + p[c + k] * t), n: N.map((x) => x / l) };
    }
    return best;
  }
}

// Soft corners for a flat shape.
function soften(poly, r) {
  if (!r) return poly;
  const out = [], n = poly.length;
  for (let i = 0; i < n; i++) {
    const a = poly[(i + n - 1) % n], b = poly[i], c = poly[(i + 1) % n], la = Math.hypot(a[0] - b[0], a[1] - b[1]), lc = Math.hypot(c[0] - b[0], c[1] - b[1]);
    const ka = Math.min(r, la * 0.48) / (la || 1), kc = Math.min(r, lc * 0.48) / (lc || 1), p = [lerp(b[0], a[0], ka), lerp(b[1], a[1], ka)], q = [lerp(b[0], c[0], kc), lerp(b[1], c[1], kc)];
    const n4 = Q > 1 ? 2 : 4; for (let k = 0; k <= n4; k++) { const t = k / n4, s = 1 - t; out.push([s * s * p[0] + 2 * s * t * b[0] + t * t * q[0], s * s * p[1] + 2 * s * t * b[1] + t * t * q[1]]); }
  }
  return out;
}

/** Lays a flat shape onto the skin. sides: 1, -1 or 0 for both (mirrored). */
function lay(b, skin, axis, poly, color, o = {}) {
  const pts = soften(poly, o.r ?? 0), v2 = pts.map(([x, y]) => new THREE.Vector2(x, y)), max = (o.max ?? 0.06) * (axis === 2 ? (Q > 1 ? 3 : skin.o.L > 2.5 ? 2 : 1) : 1);
  if (THREE.ShapeUtils.isClockWise(v2)) { v2.reverse(); }
  const tris = THREE.ShapeUtils.triangulateShape(v2, []).map((t) => t.map((i) => [v2[i].x, v2[i].y])), done = [];
  while (tris.length) {
    const t = tris.pop(), l = [0, 1, 2].map((i) => Math.hypot(t[i][0] - t[(i + 1) % 3][0], t[i][1] - t[(i + 1) % 3][1])), k = l.indexOf(Math.max(...l));
    if (l[k] <= max) { done.push(t); continue; }
    const p = t[k], q = t[(k + 1) % 3], r = t[(k + 2) % 3], m = [(p[0] + q[0]) / 2, (p[1] + q[1]) / 2];
    tris.push([p, m, r], [m, q, r]);
  }
  const cu = v2.reduce((s, p) => s + p.x, 0) / v2.length, cv = v2.reduce((s, p) => s + p.y, 0) / v2.length, off = (o.off ?? 0.003) * (Q > 1 ? 1.9 : 1);
  for (const sign of (o.side ? [o.side] : [1, -1])) {
    const pos = [], nor = [], seen = new Map();
    const at = ([u, v]) => {
      const key = u.toFixed(5) + v.toFixed(5); if (seen.has(key)) return seen.get(key);
      let h = null; for (let i = 0; i < 14 && !h; i++) h = skin.hit(axis, sign, lerp(u, cu, i * 0.03), lerp(v, cv, i * 0.03));
      seen.set(key, h); return h;
    };
    for (const t of done) {
      const h = t.map(at); if (h.some((x) => !x)) continue;
      const P = h.map(({ p, n }) => p.map((x, i) => x + n[i] * off)), e = [0, 1, 2].map((i) => P[1][i] - P[0][i]), f = [0, 1, 2].map((i) => P[2][i] - P[0][i]);
      const c = [e[1] * f[2] - e[2] * f[1], e[2] * f[0] - e[0] * f[2], e[0] * f[1] - e[1] * f[0]], N = h[0].n, turn = c[0] * N[0] + c[1] * N[1] + c[2] * N[2] < 0;
      for (const i of turn ? [0, 2, 1] : [0, 1, 2]) { pos.push(...P[i]); nor.push(...h[i].n); }
    }
    if (!pos.length) continue;
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(nor, 3));
    b.geometry(g, color, 0, 0, 0, { kind: o.kind ?? 'trim' }); g.dispose();
  }
}
/** A thin line on the skin: a door edge, a waist line. */
function seam(b, skin, axis, path, width = 0.0055, color = SEAM, o = {}) {
  for (let i = 0; i < path.length - 1; i++) {
    const [x0, y0] = path[i], [x1, y1] = path[i + 1], l = Math.hypot(x1 - x0, y1 - y0) || 1, a = (-(y1 - y0) / l) * width / 2, c = ((x1 - x0) / l) * width / 2, ex = ((x1 - x0) / l) * width * 0.3, ey = ((y1 - y0) / l) * width * 0.3;
    lay(b, skin, axis, [[x0 + a - ex, y0 + c - ey], [x1 + a + ex, y1 + c + ey], [x1 - a + ex, y1 - c + ey], [x0 - a - ex, y0 - c - ey]], color, { off: 0.0022, ...o });
  }
}
const both = (f) => { f(1); f(-1); };

/** A solid with a side view of its own: [x, y] points, from z0 to z1, with soft edges. */
export function solid(b, pts, z0, z1, color, o = {}) {
  const s = new THREE.Shape(soften(pts, o.r ?? 0).map(([x, y]) => new THREE.Vector2(x, y))), e = o.bevel ?? 0.012;
  const g = new THREE.ExtrudeGeometry(s, { depth: Math.max(0.001, z1 - z0 - e * 2), bevelEnabled: e > 0, bevelSize: e, bevelThickness: e, bevelOffset: -e, bevelSegments: Q > 1 ? 1 : 3, curveSegments: 6 }).translate(0, 0, z0 + e);
  const flat = g.index ? g.toNonIndexed() : g;
  b.geometry(flat, color, 0, 0, 0, { kind: o.kind ?? 'trim' }); flat.dispose(); g.dispose();
}
const lathe = (pts, seg = 28) => { const g = new THREE.LatheGeometry(pts.map(([r, y]) => new THREE.Vector2(Math.max(r, 0.00001), y)), Math.round(Q > 1 ? Math.max(8, seg * 0.55) : seg)), f = g.toNonIndexed(); g.dispose(); return f; };
const turned = (b, pts, color, x, y, z, o = {}) => { const g = lathe(pts, o.seg); b.geometry(g, color, x, y, z, { kind: 'trim', ...o }); g.dispose(); };
const rod = (b, p, q, r, color, o = {}) => {
  const a = new THREE.Vector3(...p), d = new THREE.Vector3(...q).sub(a), l = d.length(), g0 = new THREE.CylinderGeometry(o.r2 ?? r, r, l, Q > 1 ? 5 : o.seg ?? 12, 1, Q > 1).translate(0, l / 2, 0);
  g0.applyQuaternion(new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), d.normalize())); const g = g0.toNonIndexed();
  b.geometry(g, color, a.x, a.y, a.z, { kind: o.kind ?? 'trim' }); g0.dispose(); g.dispose();
};

// ---------- Wheels ----------
function wheelGeometry(r, w, style) {
  const b = new Kit(), h = w / 2, X = { rx: Math.PI / 2, seg: 32 };
  turned(b, [[0.62 * r, -h * 0.92], [0.84 * r, -h], [0.95 * r, -h * 0.93], [0.992 * r, -h * 0.62], [r, -h * 0.2], [r, h * 0.2], [0.992 * r, h * 0.62], [0.95 * r, h * 0.93], [0.84 * r, h], [0.66 * r, h * 0.94], [0.62 * r, h * 0.8]], RUBBER, 0, 0, 0, X);
  turned(b, [[0, -h * 0.5], [0.63 * r, -h * 0.5], [0.63 * r, -h * 0.9]], INK, 0, 0, 0, X);
  if (style === 'truck') {
    turned(b, [[0.645 * r, h * 0.86], [0.6 * r, h * 0.92], [0.55 * r, h * 0.55], [0.36 * r, h * 0.2], [0.3 * r, h * 0.42], [0.2 * r, h * 0.86], [0, h * 0.9]], STEEL, 0, 0, 0, { ...X, kind: 'chrome' });
    for (let i = 0; i < 8; i++) { const a = (i / 8) * Math.PI * 2; b.cyl(0.045 * r, h * 0.2, '#8a9694', Math.cos(a) * 0.4 * r, Math.sin(a) * 0.4 * r, h * 0.3, { rx: Math.PI / 2, seg: 8, kind: 'chrome' }); b.cyl(0.055 * r, 0.004, INK, Math.cos(a + 0.39) * 0.49 * r, Math.sin(a + 0.39) * 0.49 * r, h * 0.47, { rx: Math.PI / 2 - 0.0, seg: 8 }); }
  } else {
    turned(b, [[0.63 * r, h * 0.4], [0.5 * r, h * 0.1], [0, h * 0.1]], '#2a3336', 0, 0, 0, X);
    turned(b, [[0.6 * r, h * 0.5], [0.645 * r, h * 0.8], [0.67 * r, h * 0.95], [0.655 * r, h * 0.98], [0.6 * r, h * 0.82], [0.585 * r, h * 0.5]], STEEL, 0, 0, 0, { ...X, kind: 'chrome' });
    const n = style === 'hatch' ? 7 : 5;
    for (let i = 0; i < n; i++) {
      const a = (i / n) * Math.PI * 2;
      b.push(0, 0, 0); b.matrix.multiply(new THREE.Matrix4().makeRotationZ(a));
      solid(b, style === 'hatch' ? [[0.1 * r, -0.055 * r], [0.62 * r, -0.05 * r], [0.62 * r, 0.05 * r], [0.1 * r, 0.055 * r]] : [[0.08 * r, -0.12 * r], [0.35 * r, -0.075 * r], [0.62 * r, -0.13 * r], [0.62 * r, 0.13 * r], [0.35 * r, 0.075 * r], [0.08 * r, 0.12 * r]], h * 0.5, h * 0.86, STEEL, { bevel: 0.0025, kind: 'chrome' });
      b.pop();
    }
    turned(b, [[0.17 * r, h * 0.4], [0.165 * r, h * 0.86], [0.12 * r, h * 0.95], [0, h * 0.96]], '#e4e9e7', 0, 0, 0, { ...X, kind: 'chrome', seg: 18 });
  }
  return b;
}
// The dark room a wheel stands in: a half disc behind it and a liner over it
function well(b, x, r, zOut, depth = 0.17) {
  const arc = (R, from, to) => [...Array(17)].map((_, i) => { const a = lerp(from, to, i / 16) * Math.PI; return [x + Math.cos(a) * R, r * 0.84 + Math.sin(a) * R]; });
  both((s) => {
    const z = (d) => s * (zOut - d), [a, c] = [z(depth), z(depth - 0.01)].sort((p, q) => p - q), [d, e] = [z(depth), z(0.012)].sort((p, q) => p - q);
    solid(b, arc(r, 0, 1), a, c, INK, { bevel: 0 }); solid(b, [...arc(r * 1.005, 0, 1), ...arc(r * 0.965, 1, 0)], d, e, INK, { bevel: 0 });
  });
}

// ---------- Cars ----------
const CAR = {
  sedan: {
    L: 1.76, W: 0.75, r: 0.146, wheels: [0.555, -0.545], roof: 0.735, glassFrom: -0.53, glassTo: 0.47, pillars: [-0.045], doors: [0.36, -0.05, -0.4],
    top: [[-0.88, 0.3], [-0.865, 0.37], [-0.82, 0.405], [-0.7, 0.42], [-0.57, 0.43], [-0.5, 0.452], [-0.325, 0.565], [-0.2, 0.6], [-0.04, 0.612], [0.09, 0.606], [0.19, 0.58], [0.47, 0.436], [0.54, 0.412], [0.7, 0.383], [0.8, 0.354], [0.855, 0.31], [0.88, 0.25]],
    belt: [[-0.88, 0.39], [-0.4, 0.395], [0.3, 0.378], [0.88, 0.35]], front: [[0.47, 0.25], [0.215, 0.205]], back: [[-0.5, 0.245], [-0.315, 0.2]],
  },
  compact: {
    L: 1.46, W: 0.72, r: 0.142, wheels: [0.46, -0.455], roof: 0.76, glassFrom: -0.535, glassTo: 0.45, pillars: [-0.02], doors: [0.31, -0.02, -0.33], nR: 9, leanR: 0.42,
    top: [[-0.73, 0.33], [-0.715, 0.43], [-0.68, 0.5], [-0.6, 0.585], [-0.45, 0.628], [-0.2, 0.648], [0, 0.645], [0.11, 0.63], [0.2, 0.594], [0.43, 0.45], [0.5, 0.42], [0.6, 0.388], [0.68, 0.342], [0.73, 0.26]],
    belt: [[-0.73, 0.42], [-0.3, 0.405], [0.3, 0.386], [0.73, 0.35]], front: [[0.43, 0.24], [0.195, 0.205]], back: null,
  },
  suv: {
    L: 1.72, W: 0.8, r: 0.17, wheels: [0.54, -0.54], roof: 0.8, glassFrom: -0.655, glassTo: 0.42, pillars: [0.0, -0.39], doors: [0.36, 0.0, -0.36], nR: 9, leanR: 0.3, sill: 0.165, clad: true, rails: true,
    top: [[-0.86, 0.38], [-0.845, 0.5], [-0.81, 0.6], [-0.74, 0.69], [-0.55, 0.722], [-0.2, 0.736], [0.02, 0.732], [0.12, 0.712], [0.2, 0.672], [0.4, 0.52], [0.48, 0.492], [0.66, 0.47], [0.78, 0.436], [0.84, 0.38], [0.86, 0.3]],
    belt: [[-0.86, 0.475], [-0.3, 0.468], [0.3, 0.456], [0.86, 0.43]], front: [[0.4, 0.27], [0.205, 0.235]], back: null,
  },
};
CAR.taxi = { ...CAR.sedan, taxi: true };

function lamps(b, skin, o) {
  const { y, z0, z1, h, bar } = o;
  // Front: a dark housing with the light inside, a grille and a plate
  both((s) => {
    lay(b, skin, 0, [[s * z0, y - h * 0.3], [s * z1, y - h * 0.45], [s * z1, y + h * 0.62], [s * (z0 + 0.03), y + h * 0.42]], '#141c1f', { side: 1, r: 0.02, kind: 'glass', max: 0.03 });
    lay(b, skin, 0, [[s * (z0 + 0.022), y - h * 0.12], [s * (z1 - 0.018), y - h * 0.2], [s * (z1 - 0.018), y + h * 0.4], [s * (z0 + 0.045), y + h * 0.22]], '#fff', { side: 1, r: 0.012, off: 0.0085, kind: 'head', max: 0.03 });
    lay(b, skin, 0, [[s * o.tz0, o.ty - h * 0.42], [s * z1, o.ty - h * 0.5], [s * z1, o.ty + h * 0.55], [s * o.tz0, o.ty + h * 0.42]], '#5c1512', { side: -1, r: 0.018, kind: 'glass', max: 0.03 });
    lay(b, skin, 0, [[s * (o.tz0 + 0.014), o.ty - h * 0.2], [s * (z1 - 0.014), o.ty - h * 0.26], [s * (z1 - 0.014), o.ty + h * 0.32], [s * (o.tz0 + 0.014), o.ty + h * 0.22]], '#fff', { side: -1, r: 0.012, off: 0.0085, kind: 'tail', max: 0.03 });
    lay(b, skin, 0, [[s * (z1 - 0.1), o.low - 0.012], [s * (z1 - 0.03), o.low - 0.012], [s * (z1 - 0.03), o.low + 0.02], [s * (z1 - 0.1), o.low + 0.02]], INK, { side: 1, r: 0.012, off: 0.006 });
  });
  lay(b, skin, 0, [[-z0 + 0.02, y - h * 0.32], [z0 - 0.02, y - h * 0.32], [z0 - 0.03, y + h * 0.26], [-z0 + 0.03, y + h * 0.26]], INK, { side: 1, r: 0.014 });
  if (bar) lay(b, skin, 0, [[-z0 + 0.04, y - 0.004], [z0 - 0.04, y - 0.004], [z0 - 0.04, y + 0.004], [-z0 + 0.04, y + 0.004]], STEEL, { side: 1, off: 0.0055, kind: 'chrome' });
  lay(b, skin, 0, [[-o.mouth, o.low - 0.026], [o.mouth, o.low - 0.026], [o.mouth * 0.93, o.low + 0.026], [-o.mouth * 0.93, o.low + 0.026]], INK, { side: 1, r: 0.018 });
  lay(b, skin, 0, [[-o.mouth * 1.1, o.low - 0.03], [o.mouth * 1.1, o.low - 0.03], [o.mouth, o.low - 0.002], [-o.mouth, o.low - 0.002]], INK, { side: -1, r: 0.012 });
  for (const [side, py] of [[1, o.low + 0.052], [-1, o.plate ?? o.low + 0.062]]) lay(b, skin, 0, [[-0.075, py - 0.017], [0.075, py - 0.017], [0.075, py + 0.017], [-0.075, py + 0.017]], '#eef1ee', { side, r: 0.005, off: 0.007 });
}

function mirrors(b, x, y, z, k = 1) {
  both((s) => {
    b.box(0.03 * k, 0.01, 0.05 * k, INK, x + 0.004, y + 0.002, s * (z + 0.004), {});
    b.box(0.046 * k, 0.046 * k, 0.076 * k, '#fff', x, y + 0.004, s * (z + 0.05 * k), { r: 0.02 * k, ry: s * 0.12, kind: 'paint' });
    b.box(0.004, 0.034 * k, 0.06 * k, GLASS, x - 0.0225 * k, y + 0.01, s * (z + 0.05 * k), { r: 0.0015, ry: s * 0.12, kind: 'glass' });
  });
}

function car(b, name) {
  const c = CAR[name], sill = c.sill ?? 0.118, arch = c.r * 1.19, skin = new Skin({ ...c, sill, arch, wy: c.r * 0.98 });
  const { top, belt } = skin, P = 0.034;
  b.add(skin.geometry, '#fff', b.local(0, 0, 0, 1, 1, 1), { kind: 'paint' });
  // Under the body: floor, and the dark arches
  b.box(c.L * 0.86, 0.1, c.W - 0.28, INK, 0, sill - 0.035, 0, { r: 0.02 }); b.box(c.wheels[0] - c.wheels[1] - arch * 2 + 0.02, 0.05, c.W - 0.07, INK, (c.wheels[0] + c.wheels[1]) / 2, sill - 0.02, 0, { r: 0.015 });
  
  for (const x of c.wheels) well(b, x, arch * 1.02, c.W / 2 - 0.01);
  // Glass: a black frame, then the panes
  const upper = (x) => top(x) - P - 0.006 * (1 - clamp((top(x) - 0.5) * 8, 0, 1)), lower = (x) => belt(x) + 0.013, pane = (from, to, inset) => {
    const up = [], n = 14; for (let i = 0; i <= n; i++) { const x = lerp(from, to, i / n); if (upper(x) - inset > lower(x) + inset + 0.004) up.push([x, upper(x) - inset]); }
    return up.length < 2 ? null : [...up, [Math.min(to, up[up.length - 1][0] + 0.012), lower(to) + inset], [Math.max(from, up[0][0] - 0.012), lower(from) + inset]];
  };
  lay(b, skin, 2, pane(c.glassFrom, c.glassTo, 0), INK, { r: 0.022, off: 0.004 });
  const cuts = [c.glassTo - 0.012, ...c.pillars, c.glassFrom + 0.012];
  for (let i = 0; i < cuts.length - 1; i++) { const p = pane(cuts[i + 1] + 0.011, cuts[i] - 0.011, 0.007); if (p) lay(b, skin, 2, p, GLASS, { r: 0.016, off: 0.0075, kind: 'glass' }); }
  const [[fx, fz], [gx, gz]] = c.front;
  lay(b, skin, 1, [[fx + 0.012, -fz - 0.012], [gx - 0.02, -gz - 0.01], [gx - 0.02, gz + 0.01], [fx + 0.012, fz + 0.012]], INK, { side: 1, r: 0.03, off: 0.004 });
  lay(b, skin, 1, [[fx - 0.012, -fz + 0.004], [gx - 0.005, -gz + 0.004], [gx - 0.005, gz - 0.004], [fx - 0.012, fz - 0.004]], GLASS, { side: 1, r: 0.026, off: 0.0075, kind: 'glass' });
  both((s) => rod(b, [fx - 0.004, top(fx) + 0.018, s * 0.03 + 0.05], [fx - 0.05, top(fx - 0.05) + 0.019, s * 0.03 + 0.19 * s], 0.0035, INK, { seg: 6 }));
  if (c.back) { const [[ax, az], [ex, ez]] = c.back; lay(b, skin, 1, [[ax - 0.008, -az - 0.01], [ex + 0.012, -ez - 0.008], [ex + 0.012, ez + 0.008], [ax - 0.008, az + 0.01]], INK, { side: 1, r: 0.028, off: 0.004 }); lay(b, skin, 1, [[ax + 0.012, -az + 0.006], [ex, -ez + 0.006], [ex, ez - 0.006], [ax + 0.012, az - 0.006]], GLASS, { side: 1, r: 0.024, off: 0.0075, kind: 'glass' }); }
  else {
    const y0 = belt(-c.L / 2) + 0.012, y1 = top(-c.L / 2 + 0.05) - 0.012, w = c.W / 2;
    lay(b, skin, 0, [[-w * 0.77, y0 - 0.01], [w * 0.77, y0 - 0.01], [w * 0.66, y1 + 0.01], [-w * 0.66, y1 + 0.01]], INK, { side: -1, r: 0.03, off: 0.004 });
    lay(b, skin, 0, [[-w * 0.73, y0 + 0.002], [w * 0.73, y0 + 0.002], [w * 0.62, y1 - 0.002], [-w * 0.62, y1 - 0.002]], GLASS, { side: -1, r: 0.026, off: 0.0075, kind: 'glass' });
  }
  // Doors, handles, waist line, sills
  const [d0, d1, d2] = c.doors, yb = sill + 0.03;
  seam(b, skin, 2, [[d0 - 0.01, belt(d0) + 0.004], [d0 + 0.012, 0.3], [d0 - 0.012, yb + 0.03], [d0 - 0.035, yb], [d1, yb]]); seam(b, skin, 2, [[d1, yb], [d1, belt(d1) + 0.008]]);
  seam(b, skin, 2, [[d1, yb], [d2 + 0.08, yb], [d2 + 0.05, yb + 0.05], [d2 + 0.015, 0.29], [d2 - 0.01, belt(d2) + 0.004]]);
  for (const x of [d1 + 0.05, d2 + 0.06]) { const y = belt(x) - 0.038, h = skin.hit(2, 1, x, y); if (h) both((s) => b.box(0.066, 0.011, 0.014, '#fff', x, y, s * (h.p[2] + 0.001), { r: 0.005, kind: 'paint' })); }
  seam(b, skin, 1, [[c.front[0][0] + 0.05, -c.W * 0.36], [c.L / 2 - 0.09, -c.W * 0.31]], 0.0055, SEAM, { side: 1 }); seam(b, skin, 1, [[c.front[0][0] + 0.05, c.W * 0.36], [c.L / 2 - 0.09, c.W * 0.31]], 0.0055, SEAM, { side: 1 });
  seam(b, skin, 0, [[-c.W * 0.36, belt(-c.L / 2) - 0.145], [c.W * 0.36, belt(-c.L / 2) - 0.145]], 0.006, SEAM, { side: -1 });
  const kx = c.wheels[0] - arch, qx = c.wheels[1] + arch;
  lay(b, skin, 2, [[qx + 0.004, sill + 0.004], [kx - 0.004, sill + 0.004], [kx - 0.004, sill + (c.clad ? 0.045 : 0.022)], [qx + 0.004, sill + (c.clad ? 0.045 : 0.022)]], INK, {});
  if (c.clad) for (const x of c.wheels) { const ring = []; for (let i = 0; i <= 18; i++) { const a = (i / 18) * Math.PI; ring.push([x + Math.cos(a) * (arch + 0.016), c.r * 0.98 + Math.sin(a) * (arch + 0.016)]); } seam(b, skin, 2, ring, 0.03, INK, { off: 0.004 }); }
  if (c.rails) both((s) => { const y = top(-0.2); rod(b, [-0.56, y - 0.012, s * 0.255], [0.0, y + 0.008, s * 0.255], 0.0085, STEEL, { kind: 'chrome' }); for (const x of [-0.56, 0.0]) rod(b, [x, y - 0.045, s * 0.25], [x, y + 0.0, s * 0.255], 0.009, INK); });
  mirrors(b, c.glassTo - 0.1, belt(c.glassTo) + 0.018, c.W / 2 - 0.028);
  const fy = top(c.L / 2 - 0.05);
  lamps(b, skin, { y: fy - (c.clad ? 0.055 : 0.042), z0: c.W * 0.26, z1: c.W * 0.455, h: 0.062, bar: name !== 'compact', tz0: c.W * (c.back ? 0.24 : 0.33), ty: belt(-c.L / 2) - (c.back ? 0.05 : 0.035), low: sill + 0.045, mouth: c.W * 0.27, plate: c.back ? belt(-c.L / 2) - 0.105 : sill + 0.13 });
  if (c.taxi) {
    // Yellow, with a roof sign and the round door badge of Jordan's city taxis
    const ry = top(-0.03); b.box(0.09, 0.012, 0.22, INK, -0.03, ry, 0, { r: 0.005 }); solid(b, [[-0.066, ry + 0.01], [0.006, ry + 0.01], [-0.008, ry + 0.066], [-0.052, ry + 0.066]], -0.1, 0.1, '#fffbe9', { bevel: 0.01 });
    const word = [[[-3.4, 1], [-1.9, 1]], [[-2.65, 1], [-2.65, -1]], [[-1.5, -1], [-0.8, 1], [-0.1, -1]], [[-1.25, -0.3], [-0.35, -0.3]], [[0.4, 1], [1.8, -1]], [[1.8, 1], [0.4, -1]], [[2.6, 1], [2.6, -1]]];
    both((s) => { for (const l of word) for (let i = 0; i < l.length - 1; i++) { const at = ([u, v]) => [s > 0 ? 0.0005 - v * 0.0035 : -0.0605 + v * 0.0035, ry + 0.037 + v * 0.014, -s * u * 0.024]; rod(b, at(l[i]), at(l[i + 1]), 0.0035, INK, { seg: 5 }); } });
    const disc = (r) => [...Array(20)].map((_, i) => [0.16 + Math.cos((i / 20) * Math.PI * 2) * r, 0.285 + Math.sin((i / 20) * Math.PI * 2) * r]);
    lay(b, skin, 2, disc(0.046), '#f7faf7', { off: 0.003 }); lay(b, skin, 2, disc(0.036), '#2c8a5b', { off: 0.0045 }); seam(b, skin, 2, [[0.14, 0.285], [0.18, 0.285]], 0.012, '#f7faf7', { off: 0.006 });
  } else { const x = c.glassFrom + 0.26, y = top(x) + 0.004; solid(b, [[x - 0.022, y], [x + 0.034, y], [x - 0.012, y + 0.024], [x - 0.02, y + 0.024]], -0.005, 0.005, '#fff', { bevel: 0.002, kind: 'paint' }); }
  return { len: c.L, wid: c.W, wheels: c.wheels.flatMap((x) => [1, -1].map((s) => ({ x, z: s * (c.W / 2 - 0.066), s }))), r: c.r, width: 0.115, style: name === 'compact' ? 'hatch' : 'alloy' };
}

// ---------- The crew van and the small city bus ----------
function van(b, bus) {
  const L = bus ? 3.1 : 1.92, W = bus ? 0.9 : 0.82, H = bus ? 1.02 : 0.86, r = bus ? 0.185 : 0.155, h = L / 2, wheels = bus ? [1.02, -0.92] : [0.62, -0.56], sill = bus ? 0.16 : 0.13, arch = r * 1.17;
  const T = bus ? [[-h, 0.5], [-h + 0.012, 0.8], [-h + 0.05, 0.95], [-h + 0.15, 1.005], [0, H], [h - 0.35, 1.01], [h - 0.17, 0.965], [h - 0.06, 0.82], [h - 0.012, 0.58], [h, 0.42]]
    : [[-h, 0.45], [-h + 0.012, 0.7], [-h + 0.045, 0.81], [-h + 0.12, 0.848], [-0.2, H], [0.2, 0.855], [0.36, 0.82], [0.66, 0.565], [0.74, 0.515], [0.87, 0.455], [0.94, 0.39], [h, 0.3]];
  const skin = new Skin({ L, W, top: T, belt: bus ? [[-h, 0.53], [h, 0.51]] : [[-h, 0.5], [0.4, 0.485], [h, 0.42]], nF: bus ? 6 : 6, nR: 14, sill, roof: bus ? 0.9 : 0.86, round: 0.075, crown: 0.01, wheels, arch, wy: r * 0.98, leanF: bus ? 0.0 : 0.3, leanR: 0.03, hips: 0.012, step: 0.05 });
  b.add(skin.geometry, '#fff', b.local(0, 0, 0, 1, 1, 1), { kind: 'paint' });
  b.box(L * 0.88, 0.12, W - 0.3, INK, 0, sill - 0.03, 0); b.box(wheels[0] - wheels[1] - arch * 2, 0.06, W - 0.06, INK, (wheels[0] + wheels[1]) / 2, sill - 0.025, 0, { r: 0.015 });
  for (const x of wheels) well(b, x, arch * 1.02, W / 2 - 0.01);
  const g = (poly, o = {}) => { lay(b, skin, o.axis ?? 2, poly, INK, { side: o.side, r: 0.03, off: 0.004 }); const cx = poly.reduce((s, p) => s + p[0], 0) / poly.length, cy = poly.reduce((s, p) => s + p[1], 0) / poly.length, k = o.k ?? 0.012; lay(b, skin, o.axis ?? 2, poly.map(([x, y]) => [x - Math.sign(x - cx) * k, y - Math.sign(y - cy) * k]), GLASS, { side: o.side, r: 0.024, off: 0.0075, kind: 'glass' }); };
  if (bus) {
    // One dark band of windows with thin posts, and a two-leaf door on the right side
    lay(b, skin, 2, [[-1.4, 0.55], [1.27, 0.55], [1.23, 0.9], [-1.39, 0.9]], INK, { r: 0.05, off: 0.004 });
    for (const [a, c] of [[-1.37, -0.98], [-0.95, -0.5], [-0.47, -0.02], [0.01, 0.46], [0.49, 0.88], [0.91, 1.23]]) lay(b, skin, 2, [[a, 0.57], [c, 0.57], [c - (c > 1.2 ? 0.03 : 0), 0.88], [a, 0.88]], GLASS, { r: 0.022, off: 0.0075, kind: 'glass' });
    lay(b, skin, 0, [[-0.36, 0.5], [0.36, 0.5], [0.335, 0.92], [-0.335, 0.92]], INK, { side: 1, r: 0.05, off: 0.004 }); lay(b, skin, 0, [[-0.34, 0.52], [0.34, 0.52], [0.32, 0.83], [-0.32, 0.83]], GLASS, { side: 1, r: 0.045, off: 0.0075, kind: 'glass' }); lay(b, skin, 0, [[-0.26, 0.848], [0.26, 0.848], [0.25, 0.902], [-0.25, 0.902]], '#ffcf6b', { side: 1, r: 0.012, off: 0.006 });
    g([[-0.34, 0.56], [0.34, 0.56], [0.31, 0.88], [-0.31, 0.88]], { axis: 0, side: -1, k: 0.02 });
    lay(b, skin, 2, [[0.52, 0.21], [0.86, 0.21], [0.86, 0.87], [0.52, 0.87]], INK, { side: 1, r: 0.02, off: 0.0056 }); for (const x of [0.535, 0.698]) lay(b, skin, 2, [[x, 0.235], [x + 0.147, 0.235], [x + 0.147, 0.85], [x, 0.85]], GLASS, { side: 1, r: 0.012, off: 0.0075, kind: 'glass' });
    lay(b, skin, 2, [[-1.41, 0.42], [1.36, 0.42], [1.36, 0.46], [-1.41, 0.46]], '#f7faf8', { off: 0.003 }); lay(b, skin, 2, [[-1.41, 0.392], [1.36, 0.392], [1.36, 0.407], [-1.41, 0.407]], C.orange, { off: 0.003 });
    b.box(0.72, 0.07, 0.56, '#eef1ef', -0.55, H, 0, { r: 0.03 }); for (let i = 0; i < 6; i++) b.box(0.015, 0.006, 0.42, '#b9c4c1', -0.74 + i * 0.075, H + 0.068, 0);
    both((s) => { rod(b, [1.42, 0.9, s * 0.4], [1.56, 0.84, s * 0.5], 0.009, INK); b.box(0.035, 0.12, 0.05, INK, 1.565, 0.735, s * 0.505, { r: 0.014 }); });
    lamps(b, skin, { y: 0.35, z0: 0.24, z1: 0.42, h: 0.075, bar: true, tz0: 0.32, ty: 0.42, low: sill + 0.05, mouth: 0.25, plate: 0.32 });
  } else {
    g([[0.3, 0.5], [0.6, 0.495], [0.56, 0.585], [0.4, 0.735], [0.3, 0.755]], { k: 0.01 }); g([[-0.24, 0.51], [0.26, 0.505], [0.26, 0.755], [-0.24, 0.76]], { side: 1 });
    lay(b, skin, 1, [[0.665, -0.3], [0.375, -0.255], [0.375, 0.255], [0.665, 0.3]], INK, { side: 1, r: 0.035, off: 0.004 }); lay(b, skin, 1, [[0.642, -0.278], [0.392, -0.238], [0.392, 0.238], [0.642, 0.278]], GLASS, { side: 1, r: 0.03, off: 0.0075, kind: 'glass' });
    both((s) => g([[s * 0.02, 0.53], [s * 0.33, 0.53], [s * 0.31, 0.75], [s * 0.02, 0.75]], { axis: 0, side: -1 }));
    seam(b, skin, 0, [[0, 0.17], [0, 0.8]], 0.007, SEAM, { side: -1 });
    for (const x of [0.62 - arch - 0.03, 0.275, -0.26]) seam(b, skin, 2, [[x, sill + 0.03], [x, 0.49]]); seam(b, skin, 2, [[-0.9, 0.47], [-0.27, 0.47]], 0.008, SEAM);
    // City colours: a teal band that rises to the back, an amber line, and the RoadNa tile
    lay(b, skin, 2, [[-0.89, 0.3], [0.38, 0.3], [0.33, 0.35], [-0.5, 0.35], [-0.75, 0.47], [-0.89, 0.47]], C.teal, { off: 0.0028 }); lay(b, skin, 2, [[-0.36, 0.278], [0.4, 0.278], [0.4, 0.292], [-0.36, 0.292]], C.orange, { off: 0.0028 });
    badge(b, skin, -0.62, 0.62, 0.1);
    both((s) => { rod(b, [-0.75, H + 0.028, s * 0.27], [0.16, H + 0.03, s * 0.27], 0.01, STEEL, { kind: 'chrome' }); for (const x of [-0.7, -0.3, 0.1]) rod(b, [x, H - 0.02, s * 0.27], [x, H + 0.028, s * 0.27], 0.009, INK); });
    for (const x of [-0.7, -0.3, 0.1]) rod(b, [x, H + 0.03, -0.27], [x, H + 0.03, 0.27], 0.008, STEEL, { kind: 'chrome' });
    ladder(b, [-0.78, H + 0.045, 0.1], [0.12, H + 0.047, 0.1], 0.13);
    beaconBar(b, 0.24, H - 0.012, 0.42);
    mirrors(b, 0.5, 0.5, W / 2 - 0.02, 1.25);
    lamps(b, skin, { y: 0.375, z0: 0.21, z1: 0.375, h: 0.075, bar: true, tz0: 0.34, ty: 0.44, low: sill + 0.045, mouth: 0.23, plate: 0.24 });
  }
  return { len: L, wid: W, wheels: wheels.flatMap((x) => [1, -1].map((s) => ({ x, z: s * (W / 2 - 0.075), s }))), r, width: 0.13, style: bus ? 'truck' : 'hatch' };
}

// The RoadNa tile: the R of the logo on teal
const LETTER = [[[-0.24, -0.34], [-0.24, 0.32]], [[-0.24, 0.32], [0.08, 0.32], [0.23, 0.23], [0.25, 0.12], [0.18, 0.0], [0.04, -0.05], [-0.1, -0.05]], [[-0.04, -0.05], [0.24, -0.34]]];
function badge(b, skin, x, y, s) {
  const q = s / 2; lay(b, skin, 2, [[x - q, y - q], [x + q, y - q], [x + q, y + q], [x - q, y + q]], C.teal, { r: s * 0.26, off: 0.004 });
  for (const side of [1, -1]) for (const line of LETTER) seam(b, skin, 2, line.map(([u, v]) => [x + u * s * side, y + v * s]), s * 0.13, '#ffffff', { side, off: 0.007 });
}
function flatBadge(b, x, y, z, s, side) {
  b.box(s, s, 0.008, C.teal, x, y - s / 2, side * z, { r: 0.0035 });
  for (const line of LETTER) for (let i = 0; i < line.length - 1; i++) { const [a, c] = [line[i], line[i + 1]].map(([u, v]) => [x + u * s * side, y + v * s, side * (z + 0.005)]); rod(b, a, c, s * 0.06, '#ffffff', { seg: 8 }); }
}
function beaconBar(b, x, y, w) {
  b.box(0.13, 0.022, w, INK, x, y, 0, { r: 0.01 });
  both((s) => b.box(0.105, 0.045, w * 0.3, '#fff', x, y + 0.018, s * w * 0.32, { r: 0.018, kind: 'beacon' })); b.box(0.1, 0.036, w * 0.28, '#e8eeec', x, y + 0.018, 0, { r: 0.012 });
}
function ladder(b, p, q, w) {
  both((s) => rod(b, [p[0], p[1], p[2] + (s * w) / 2], [q[0], q[1], q[2] + (s * w) / 2], 0.008, STEEL, { seg: 8, kind: 'chrome' }));
  const n = Math.max(3, Math.round(Math.hypot(q[0] - p[0], q[1] - p[1]) / 0.085)); for (let i = 1; i < n; i++) { const t = i / n, c = [0, 1, 2].map((k) => lerp(p[k], q[k], t)); rod(b, [c[0], c[1], c[2] - w / 2], [c[0], c[1], c[2] + w / 2], 0.006, STEEL, { seg: 6, kind: 'chrome' }); }
}
// Red and white slanted stripes on the back of a work truck
function chevrons(b, x, y0, y1, w, n = 6) {
  b.box(0.012, y1 - y0, w, '#f6f7f4', x, y0, 0); const h = y1 - y0, dz = w / n;
  for (let i = 0; i < n; i++) { const z = -w / 2 + i * dz, g = new THREE.BufferGeometry(), X = x - 0.0075, q = [[z, y0], [z + dz / 2, y0], [Math.min(w / 2, z + dz / 2 + h * 0.5), y1], [Math.min(w / 2, z + h * 0.5), y1]], T = [0, 1, 2, 0, 2, 3].flatMap((k) => [X, q[k][1], q[k][0]]); g.setAttribute('position', new THREE.Float32BufferAttribute(T, 3)); g.computeVertexNormals(); if (g.attributes.normal.getX(0) > 0) { for (let k = 0; k < T.length; k += 9) for (let j = 0; j < 3; j++) [T[k + j], T[k + 3 + j]] = [T[k + 3 + j], T[k + j]]; g.setAttribute('position', new THREE.Float32BufferAttribute(T, 3)); g.computeVertexNormals(); } b.geometry(g, '#d5463b', 0, 0, 0, { kind: 'trim' }); g.dispose(); }
}

// ---------- The four work trucks: one cab, four bodies ----------
function truck(b, name, arm = b, basket = b) {
  const six = name === 'compactor', L = six ? 2.36 : 2.24, W = 0.86, h = L / 2, r = 0.178, cabL = 0.62, cx = h - cabL / 2 - 0.012, wf = h - 0.37, wr = six ? [-0.36, -0.75] : [-0.56], arch = r * 1.17;
  const q = cabL / 2, skin = new Skin({ L: cabL, W, cx, nF: 7, nR: 22, sill: 0.2, lift: 0.0, wheels: [wf - cx], arch, wy: r, roof: 0.88, round: 0.055, crown: 0.012, leanF: 0, leanR: 0, hips: 0.006, step: 0.03, nose: 0.4,
    top: [[-q, 0.8], [-q + 0.02, 0.865], [-q + 0.07, 0.895], [0.02, 0.902], [0.12, 0.885], [0.18, 0.84], [q - 0.055, 0.6], [q - 0.02, 0.51], [q, 0.38]], belt: [[-q, 0.545], [q, 0.5]] });
  b.add(skin.geometry, '#fff', b.local(0, 0, 0, 1, 1, 1), { kind: 'paint' });
  const back = cx - q, bed = -h + 0.03, len = back - 0.05 - bed, mx = (back - 0.05 + bed) / 2;
  b.box(0.012, 0.56, W - 0.1, INK, back - 0.001, 0.26, 0); b.box(cabL * 0.8, 0.34, W - 0.4, INK, cx - 0.03, 0.2, 0); well(b, wf, arch * 1.02, W / 2 - 0.01, 0.2);
  // Frame, tanks, steps and mudguards
  both((s) => {
    b.box(L - 0.16, 0.08, 0.055, '#2c363a', -0.05, 0.215, s * 0.17, { r: 0.012 });
    b.box(0.3, 0.15, 0.13, s > 0 ? '#9fabaa' : '#39454a', (wf + wr[0]) / 2 + 0.02, 0.135, s * 0.335, { r: 0.035, kind: s > 0 ? 'chrome' : 'trim' });
    for (const x of wr) { const a = []; for (let i = 0; i <= 10; i++) { const t = (i / 10) * Math.PI; a.push([x + Math.cos(t) * (r + 0.028), r + Math.sin(t) * (r + 0.028)]); } for (let i = 10; i >= 0; i--) { const t = (i / 10) * Math.PI; a.push([x + Math.cos(t) * (r + 0.014), r + Math.sin(t) * (r + 0.014)]); } solid(b, a, s > 0 ? W / 2 - 0.16 : -W / 2, s > 0 ? W / 2 : -W / 2 + 0.16, INK, { bevel: 0.002 }); }
  });
  // Cab: glass, doors, lamps, mirrors, light bar
  const X = (x) => cx + x, G = (axis, poly, o = {}) => { const k = o.k ?? 0.011, a = poly.reduce((s, p) => s + p[0], 0) / poly.length, c = poly.reduce((s, p) => s + p[1], 0) / poly.length; lay(b, skin, axis, poly, INK, { side: o.side, r: 0.028, off: 0.004 }); lay(b, skin, axis, poly.map(([x, y]) => [x - Math.sign(x - a) * k, y - Math.sign(y - c) * k]), GLASS, { side: o.side, r: 0.022, off: 0.0075, kind: 'glass' }); };
  G(0, [[-0.355, 0.535], [0.355, 0.535], [0.32, 0.825], [-0.32, 0.825]], { side: 1, k: 0.016 });
  G(2, [[X(-0.19), 0.55], [X(0.19), 0.54], [X(0.175), 0.6], [X(0.075), 0.8], [X(-0.19), 0.815]]);
  seam(b, skin, 2, [[X(-0.215), 0.25], [X(-0.215), 0.83]]); seam(b, skin, 2, [[X(0.225), 0.42], [X(0.222), 0.55]]); both((s) => b.box(0.07, 0.014, 0.016, INK, X(-0.13), 0.485, s * (W / 2 + 0.001), { r: 0.005 }));
  lay(b, skin, 2, [[X(-0.24), 0.41], [X(0.2), 0.41], [X(0.2), 0.45], [X(-0.24), 0.45]], C.teal, { off: 0.003 });
  lay(b, skin, 0, [[-0.27, 0.4], [0.27, 0.4], [0.27, 0.485], [-0.27, 0.485]], INK, { side: 1, r: 0.02, off: 0.003 }); for (const y of [0.42, 0.443, 0.466]) lay(b, skin, 0, [[-0.25, y - 0.004], [0.25, y - 0.004], [0.25, y + 0.004], [-0.25, y + 0.004]], '#59666a', { side: 1, off: 0.006 });
  both((s) => rod(b, [X(q) - 0.035, 0.548, s * 0.05], [X(q) - 0.075, 0.67, s * 0.05 + s * 0.17], 0.005, INK, { seg: 6 }));
  solid(b, [[X(q) - 0.05, 0.19], [X(q) + 0.012, 0.2], [X(q) + 0.02, 0.33], [X(q) - 0.02, 0.36], [X(q) - 0.05, 0.36]], -W / 2 + 0.006, W / 2 - 0.006, '#dfe5e3', { bevel: 0.014, r: 0.012 });
  b.box(0.01, 0.05, 0.34, INK, X(q) + 0.017, 0.215, 0, { r: 0.004 }); b.box(0.006, 0.038, 0.17, '#f1f4f1', X(q) + 0.024, 0.275, 0);
  both((s) => {
    b.box(0.02, 0.075, 0.13, '#141c1f', X(q) + 0.012, 0.25, s * 0.325, { r: 0.008, kind: 'glass' }); b.box(0.02, 0.05, 0.095, '#fff', X(q) + 0.017, 0.262, s * 0.325, { r: 0.008, kind: 'head' });
    rod(b, [X(q) - 0.16, 0.775, s * (W / 2 - 0.045)], [X(q) + 0.012, 0.77, s * (W / 2 + 0.05)], 0.008, INK); rod(b, [X(q) + 0.012, 0.77, s * (W / 2 + 0.05)], [X(q) + 0.012, 0.6, s * (W / 2 + 0.05)], 0.007, INK);
    b.box(0.03, 0.15, 0.06, INK, X(q) + 0.008, 0.6, s * (W / 2 + 0.056), { r: 0.013 }); b.box(0.004, 0.125, 0.046, GLASS, X(q) - 0.0095, 0.612, s * (W / 2 + 0.056), { kind: 'glass' });
  });
  beaconBar(b, X(-0.02), 0.905, 0.5);
  // Back: lamps, stripes, bumper
  both((s) => { b.box(0.022, 0.055, 0.12, '#4a1412', -h + 0.012, 0.245, s * 0.33, { r: 0.008 }); b.box(0.012, 0.036, 0.095, '#fff', -h - 0.001, 0.254, s * 0.33, { r: 0.005, kind: 'tail' }); });
  chevrons(b, -h + 0.02, 0.15, 0.235, W - 0.06, 8);

  if (name === 'patch') {
    // Asphalt patcher: a heated box with ribs, a lid of two halves, a chute, a roller and hand tools
    b.box(len, 0.06, W - 0.06, '#39454a', mx, 0.295, 0, { r: 0.012 });
    solid(b, [[bed + 0.02, 0.35], [back - 0.07, 0.35], [back - 0.07, 0.72], [back - 0.12, 0.8], [bed + 0.16, 0.8], [bed + 0.02, 0.6]], -W / 2 + 0.05, W / 2 - 0.05, C.orange, { bevel: 0.022, r: 0.02 });
    for (let i = 0; i < 6; i++) { const x = lerp(bed + 0.22, back - 0.14, i / 5); both((s) => b.box(0.035, 0.36, 0.022, '#d98524', x, 0.36, s * (W / 2 - 0.045), { r: 0.008 })); }
    both((s) => b.box(len - 0.05, 0.04, 0.03, '#d98524', mx, 0.735, s * (W / 2 - 0.052), { r: 0.01 }));
    b.box(len * 0.66, 0.035, W - 0.2, '#434f54', mx + 0.06, 0.8, 0, { r: 0.015 }); b.box(len * 0.66, 0.01, 0.018, '#6c7a7f', mx + 0.06, 0.832, 0); both((s) => { for (const k of [-0.25, 0.25]) rod(b, [mx + 0.06 + k - 0.05, 0.852, s * 0.17], [mx + 0.06 + k + 0.05, 0.852, s * 0.17], 0.008, STEEL, { kind: 'chrome' }); });
    solid(b, [[bed - 0.075, 0.33], [bed + 0.05, 0.42], [bed + 0.05, 0.56], [bed + 0.0, 0.56], [bed - 0.1, 0.36]], -0.17, 0.17, '#434f54', { bevel: 0.01 });
    turned(b, [[0, 0], [0.028, 0], [0.028, 0.32], [0, 0.32]], '#a7b2b0', back - 0.09, 0.8, 0.31, { kind: 'chrome', seg: 14 });
    both((s) => { if (s < 0) return; rod(b, [bed + 0.1, 0.44, W / 2 - 0.005], [back - 0.2, 0.44, W / 2 - 0.005], 0.009, '#a9784d'); b.box(0.09, 0.075, 0.012, '#9aa6a4', back - 0.16, 0.403, W / 2 - 0.004, { r: 0.005, kind: 'chrome' }); rod(b, [bed + 0.16, 0.51, W / 2 - 0.005], [back - 0.24, 0.51, W / 2 - 0.005], 0.009, '#a9784d'); });
    flatBadge(b, mx - 0.02, 0.6, W / 2 - 0.03, 0.17, 1); flatBadge(b, mx - 0.02, 0.6, W / 2 - 0.03, 0.17, -1);
  } else if (name === 'bucket') {
    // Lift: tool lockers, a turning base, a folded arm with its cylinder, and a basket over the cab
    b.box(len, 0.06, W - 0.02, '#e6ebe9', mx, 0.295, 0, { r: 0.012 });
    both((s) => { b.box(len - 0.05, 0.25, 0.2, '#f3f5f3', mx, 0.35, s * (W / 2 - 0.115), { r: 0.022 }); const n = 4, w = (len - 0.12) / n; for (let i = 0; i < n; i++) { const x = bed + 0.06 + w * (i + 0.5); b.box(w - 0.025, 0.19, 0.01, '#ffffff', x, 0.38, s * (W / 2 - 0.013), { r: 0.0045, kind: 'paint' }); b.box(0.05, 0.014, 0.012, INK, x, 0.52, s * (W / 2 - 0.007), { r: 0.004 }); } b.box(len - 0.04, 0.022, 0.012, C.teal, mx, 0.332, s * (W / 2 - 0.008)); });
    const tx = bed + 0.33; turned(b, [[0, 0], [0.155, 0], [0.155, 0.06], [0.12, 0.08], [0.11, 0.27], [0, 0.27]], '#39454a', tx, 0.35, 0);
    both((s) => solid(b, [[tx - 0.1, 0.6], [tx + 0.1, 0.6], [tx + 0.07, 0.83], [tx - 0.03, 0.86], [tx - 0.09, 0.8]], s > 0 ? 0.075 : -0.095, s > 0 ? 0.095 : -0.075, '#ffffff', { kind: 'paint', bevel: 0.006 }));
    const beam = (x0, y0, x1, y1, a, c, z, o = {}) => { const l = Math.hypot(x1 - x0, y1 - y0), ux = (x1 - x0) / l, uy = (y1 - y0) / l; solid(arm, [[x0 + uy * a, y0 - ux * a], [x1 + uy * c, y1 - ux * c], [x1 - uy * c, y1 + ux * c], [x0 - uy * a, y0 + ux * a]], -z, z, '#ffffff', { kind: 'paint', bevel: 0.01, ...o }); };
    beam(tx - 0.0, 0.8, 0.52, 1.06, 0.062, 0.048, 0.062); beam(0.3, 1.0, h - 0.24, 1.2, 0.036, 0.03, 0.04, { color: '#fff' });
    rod(arm, [tx + 0.07, 0.64, 0], [-0.24, 0.84, 0], 0.032, '#39454a'); rod(arm, [-0.24, 0.84, 0], [-0.02, 0.945, 0], 0.017, STEEL, { kind: 'chrome' });
    for (const [x, y, z] of [[tx, 0.8, 0.1], [0.52, 1.06, 0.07]]) arm.cyl(0.036, z * 2, INK, x, y, -z, { rx: Math.PI / 2, seg: 20 });
    both((s) => rod(arm, [tx + 0.06, 0.875, s * 0.055], [0.45, 1.095, s * 0.045], 0.006, INK, { seg: 6 }));
    const bx = h - 0.17, by = 1.14; basket.box(0.25, 0.02, 0.32, INK, bx, by, 0, { r: 0.008 }); basket.box(0.25, 0.17, 0.32, '#f6f8f6', bx, by + 0.012, 0, { r: 0.03 }); basket.box(0.21, 0.01, 0.28, '#2c363a', bx, by + 0.176, 0); basket.box(0.256, 0.025, 0.326, C.orange, bx, by + 0.08, 0, { r: 0.011 });
    for (const x of [-1, 1]) both((s) => rod(basket, [bx + x * 0.11, by + 0.18, s * 0.145], [bx + x * 0.11, by + 0.3, s * 0.145], 0.008, STEEL, { kind: 'chrome' })); both((s) => rod(basket, [bx - 0.11, by + 0.3, s * 0.145], [bx + 0.11, by + 0.3, s * 0.145], 0.009, STEEL, { kind: 'chrome' })); both((s) => rod(basket, [bx + s * 0.11, by + 0.3, -0.145], [bx + s * 0.11, by + 0.3, 0.145], 0.009, STEEL, { kind: 'chrome' }));
    both((s) => { b.box(0.06, 0.2, 0.06, '#39454a', bed + 0.03, 0.12, s * (W / 2 - 0.04), { r: 0.01 }); b.box(0.11, 0.02, 0.1, INK, bed + 0.03, 0.105, s * (W / 2 - 0.04), { r: 0.008 }); });
  } else if (name === 'compactor') {
    // Refuse truck: a curved, ribbed body and a tailgate with its rams
    b.box(len, 0.05, W - 0.1, '#2c363a', mx, 0.295, 0);
    const f = back - 0.06, e = bed + 0.42; const sec = []; const z = W / 2 - 0.012;
    for (const [y, k] of [[0.34, 0.95], [0.38, 0.99], [0.6, 1.0], [0.82, 0.985], [0.94, 0.94], [1.02, 0.84], [1.06, 0.68], [1.072, 0.4], [1.076, 0]]) sec.push([y, z * k]);
    const ring = [...sec, ...sec.slice(0, -1).reverse().map(([y, w]) => [y, -w])], pos = [], quad = (A, B, D, E) => pos.push(...A, ...B, ...D, ...A, ...D, ...E);
    for (let i = 0; i < ring.length - 1; i++) quad([f, ...ring[i]], [f, ...ring[i + 1]], [e, ...ring[i + 1]], [e, ...ring[i]]);
    const g0 = new THREE.BufferGeometry(); g0.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g0.computeVertexNormals(); if (g0.attributes.normal.getZ(0) < 0) { for (let i = 0; i < pos.length; i += 9) for (let j = 0; j < 3; j++) [pos[i + j], pos[i + 3 + j]] = [pos[i + 3 + j], pos[i + j]]; g0.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g0.computeVertexNormals(); }
    // soften the light across the bends
    { const P0 = g0.attributes.position, N0 = g0.attributes.normal, m = new Map(), k = (i) => P0.getY(i).toFixed(4) + P0.getZ(i).toFixed(4); for (let i = 0; i < P0.count; i++) { const v = m.get(k(i)) || [0, 0]; v[0] += N0.getY(i); v[1] += N0.getZ(i); m.set(k(i), v); } for (let i = 0; i < P0.count; i++) { const v = m.get(k(i)), l = Math.hypot(...v); N0.setXYZ(i, 0, v[0] / l, v[1] / l); } }
    b.geometry(g0, '#ffffff', 0, 0, 0, { kind: 'paint' }); g0.dispose();
    for (const x of [f, e + 0.03]) wall(b, x, 0.03, () => solid(b, ring.map(([y, w]) => [w, y]), 0, 0.03, '#ffffff', { bevel: 0.006, kind: 'paint' }));
    for (let i = 1; i < 5; i++) { const x = lerp(f, e, i / 5); both((s) => b.box(0.03, 0.56, 0.022, '#ffffff', x, 0.36, s * (z + 0.004), { r: 0.009, kind: 'paint' })); }
    both((s) => { b.box(f - e, 0.03, 0.02, '#ffffff', (f + e) / 2, 0.34, s * (z + 0.002), { r: 0.008, kind: 'paint' }); b.box(f - e - 0.02, 0.05, 0.012, C.teal, (f + e) / 2, 0.625, s * (z + 0.008), { r: 0.004 }); });
    solid(b, [[e - 0.01, 0.34], [e - 0.01, 1.06], [e - 0.1, 1.05], [bed - 0.05, 0.7], [bed - 0.07, 0.42], [bed + 0.02, 0.27], [e - 0.12, 0.27]], -z + 0.01, z - 0.01, '#ffffff', { kind: 'paint', bevel: 0.02, r: 0.03 });
    solid(b, [[bed - 0.056, 0.66], [bed + 0.015, 0.79], [bed + 0.0, 0.8], [bed - 0.085, 0.67], [bed - 0.095, 0.45], [bed - 0.07, 0.44]], -z + 0.08, z - 0.08, '#2c363a', { bevel: 0.008 });
    both((s) => { rod(b, [e - 0.02, 0.92, s * (z + 0.012)], [bed + 0.14, 0.66, s * (z + 0.012)], 0.024, '#39454a'); rod(b, [bed + 0.14, 0.66, s * (z + 0.012)], [bed + 0.03, 0.55, s * (z + 0.012)], 0.013, STEEL, { kind: 'chrome' }); b.box(0.1, 0.018, 0.12, STEEL, bed - 0.05, 0.19, s * (z - 0.07), { r: 0.006, kind: 'chrome' }); rod(b, [bed - 0.07, 0.36, s * (z - 0.02)], [bed - 0.075, 0.62, s * (z - 0.02)], 0.009, '#f0c14b'); });
    flatBadge(b, (f + e) / 2 + 0.04, 0.8, z + 0.006, 0.17, 1); flatBadge(b, (f + e) / 2 + 0.04, 0.8, z + 0.006, 0.17, -1);
  } else {
    // Drain jetter: a tank with round ends, straps, a walkway, a hose reel and the suction hose
    b.box(len, 0.06, W - 0.06, '#39454a', mx, 0.295, 0, { r: 0.012 });
    const R = 0.315, f = back - 0.07, e = bed + 0.27, ty = 0.7, l = f - e; turned(b, [[0, 0], [0.12, 0.004], [0.21, 0.022], [0.275, 0.05], [0.305, 0.08], [R, 0.12], [R, l - 0.12], [0.305, l - 0.08], [0.275, l - 0.05], [0.21, l - 0.022], [0.12, l - 0.004], [0, l]], '#ffffff', f, ty, 0, { rz: Math.PI / 2, kind: 'paint', seg: 44 });
    for (const t of [0.14, 0.5, 0.86]) { const x = lerp(f, e, t); turned(b, [[R + 0.001, -0.02], [R + 0.008, -0.018], [R + 0.008, 0.018], [R + 0.001, 0.02]], '#c3ccca', x, ty, 0, { rz: Math.PI / 2, kind: 'chrome', seg: 44 }); b.box(0.06, 0.16, W - 0.3, '#2c363a', x, 0.33, 0, { r: 0.01 }); }
    b.box(l * 0.7, 0.014, 0.2, '#6b787c', (f + e) / 2, ty + R - 0.004, 0); both((s) => { rod(b, [f - 0.12, ty + R + 0.085, s * 0.11], [e + 0.12, ty + R + 0.085, s * 0.11], 0.007, STEEL, { kind: 'chrome' }); for (const t of [0.14, 0.5, 0.86]) rod(b, [lerp(f, e, t), ty + R - 0.02, s * 0.11], [lerp(f, e, t), ty + R + 0.085, s * 0.11], 0.006, STEEL, { kind: 'chrome' }); });
    for (const t of [0.33, 0.68]) turned(b, [[0, 0.05], [0.045, 0.045], [0.06, 0.03], [0.06, 0]], '#dfe5e3', lerp(f, e, t), ty + R - 0.008, 0, { seg: 22 });
    both((s) => b.box(l * 0.62, 0.05, 0.006, C.teal, (f + e) / 2, ty - 0.025, s * (R + 0.002)));
    const hx = bed + 0.115, hy = 0.6; both((s) => turned(b, [[0, -0.008], [0.19, -0.008], [0.2, 0], [0.19, 0.008], [0, 0.008]], '#e8a33a', hx, hy, s * 0.24, { rx: Math.PI / 2, seg: 32 })); for (let i = 0; i < 9; i++) turned(b, torusRow(0.135, 0.025), i % 2 ? '#263034' : '#303c41', hx, hy, -0.2 + i * 0.05, { rx: Math.PI / 2, seg: 30 });
    both((s) => solid(b, [[hx - 0.1, 0.35], [hx + 0.1, 0.35], [hx + 0.03, 0.62], [hx - 0.03, 0.62]], s > 0 ? 0.255 : -0.275, s > 0 ? 0.275 : -0.255, '#39454a', { bevel: 0.004 })); b.cyl(0.03, 0.56, STEEL, hx, hy, -0.28, { rx: Math.PI / 2, seg: 18, kind: 'chrome' });
    const hose = new THREE.TubeGeometry(new THREE.CatmullRomCurve3([[f - 0.02, 0.53, W / 2 - 0.03], [mx + 0.1, 0.47, W / 2 - 0.005], [mx - 0.2, 0.44, W / 2 - 0.005], [bed + 0.12, 0.5, W / 2 - 0.04], [bed + 0.02, 0.66, W / 2 - 0.12]].map((p) => new THREE.Vector3(...p))), 40, 0.034, 12).toNonIndexed(); b.geometry(hose, '#263034', 0, 0, 0, { kind: 'trim' });
  }
  const all = [[wf, 1], ...wr.map((x) => [x, 0])];
  return { len: L, wid: W, wheels: all.flatMap(([x]) => [1, -1].map((s) => ({ x, z: s * (W / 2 - 0.085), s }))), r, width: 0.145, style: 'truck' };
}
const torusRow = (R, t) => [...Array(13)].map((_, i) => { const a = (i / 12) * Math.PI * 2; return [R + 0.015 + Math.cos(a) * t, Math.sin(a) * t]; });
// A wall across the vehicle: drawn in the z, y plane, then turned to stand at x.
function wall(b, x, thick, draw) {
  const k = b.bucket('paint'), from = k.pos.length; draw();
  for (let i = from; i < k.pos.length; i += 3) { const z = k.pos[i], d = k.pos[i + 2]; k.pos[i] = x - thick + d; k.pos[i + 2] = -z; const nz = k.nor[i], nd = k.nor[i + 2]; k.nor[i] = nd; k.nor[i + 2] = -nz; }
}

export const WORK_TRUCKS = ['patch', 'bucket', 'compactor', 'jetter'];
export const PAINT = {
  compact: ['#f2f3f0', '#b8433b', '#8fb0bd', '#d8d2c4', '#94b3a5'], sedan: ['#e7e9e6', '#3d4a52', '#aeb9be', '#4f718c'], suv: ['#36444c', '#ece7dc', '#6f8169'],
  taxi: ['#f3bf3c'], van: ['#f7f8f6'], bus: ['#2b8a86'], patch: ['#f7f8f6'], bucket: ['#f3bf3c'], compactor: ['#3b8a61'], jetter: ['#4a78ab'],
};
/** The hero car of the home film and the scripted cars can ask for any colour; these are the lengths the traffic needs. */
export const SIZE = { compact: { len: 1.46, wid: 0.72 }, sedan: { len: 1.76, wid: 0.75 }, taxi: { len: 1.76, wid: 0.75 }, suv: { len: 1.72, wid: 0.8 }, van: { len: 1.92, wid: 0.82 }, bus: { len: 3.1, wid: 0.9 }, patch: { len: 2.24, wid: 0.86 }, bucket: { len: 2.24, wid: 0.86 }, compactor: { len: 2.36, wid: 0.86 }, jetter: { len: 2.24, wid: 0.86 } };

const made = new Map();
/** { parts: { paint, fit, head, tail, beacon }, wheel, wheels: [{ x, z, s }], r, len, wid }. fit is glass, trim and chrome in one. */
export function vehicle(name, detail = 1, apart = false) {
  const key = name + detail + apart; if (made.has(key)) return made.get(key);
  Q = detail;
  const b = new Kit(), arm = apart ? new Kit() : b, basket = apart ? new Kit() : b, info = CAR[name] ? car(b, name) : name === 'van' || name === 'bus' ? van(b, name === 'bus') : truck(b, name, arm, basket), w = wheelGeometry(info.r, info.width, info.style);
  Q = 1;
  const v = { ...info, parts: Object.fromEntries(['paint', 'head', 'tail', 'beacon'].map((k) => [k, one(b, [k])]).filter(([, g]) => g)), wheel: one(w, FIT) };
  v.parts.fit = one(b, FIT);
  if (apart) v.lift = [[arm, 'arm'], [basket, 'basket']].map(([k]) => ({ paint: one(k, ['paint']), fit: one(k, FIT) }));
  made.set(key, v);
  return v;
}
const FIT = ['trim', 'chrome', 'glass'];
// One geometry out of several kinds; aExt says which kind each corner is (0 trim, 1 chrome, 2 glass).
function one(b, kinds) {
  kinds.forEach((k, i) => b.buckets.get(k)?.ext.fill(i));
  const { geometry, kinds: found } = b.toGeometry(kinds); geometry.clearGroups(); geometry.deleteAttribute('uv');
  return found.length ? geometry : (geometry.dispose(), null);
}

/** The materials of the vehicles. A scene without a sky picture asks for plain ones: chrome would be black there. */
// light: a simpler paint, for weak screens and for the Live map, whose camera has no place of its own.
export function carMaterials(o = {}) {
  const fit = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.62, metalness: 0.05, envMapIntensity: 1.2 }), metal = o.plain ? 0.12 : 0.72;
  fit.onBeforeCompile = (s) => {
    s.vertexShader = 'attribute float aExt;\nvarying float vFit;\n' + s.vertexShader.replace('#include <begin_vertex>', '#include <begin_vertex>\n vFit = aExt;');
    s.fragmentShader = 'varying float vFit;\n' + s.fragmentShader.replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\n roughnessFactor = vFit > 1.5 ? .07 : vFit > .5 ? .3 : .62;').replace('#include <metalnessmap_fragment>', `#include <metalnessmap_fragment>\n metalnessFactor = vFit > 1.5 ? ${o.plain ? '.1' : '.35'} : vFit > .5 ? ${metal} : .05;`);
  };
  fit.customProgramCacheKey = () => 'roadna-fit' + (o.plain ? 1 : 0);
  const paint = o.light ? new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.34, metalness: 0.1, side: THREE.DoubleSide }) : new THREE.MeshPhysicalMaterial({ vertexColors: true, roughness: 0.38, metalness: 0.06, clearcoat: 1, clearcoatRoughness: 0.12, envMapIntensity: 0.9, side: THREE.DoubleSide });
  return { paint, fit };
}

/** One vehicle as a normal group, for the Live map and for pictures. Its wheels roll with roll(metres). */
export function vehicleGroup(name, color, mats = carMaterials(), detail = 1) {
  const v = vehicle(name, detail, name === 'bucket'), group = new THREE.Group(), paint = mats.paint.clone(), flat = (c) => new THREE.MeshBasicMaterial({ color: c, toneMapped: false }); paint.color.set(color ?? PAINT[name][0]);
  const lights = { head: flat('#fff3d2'), tail: flat('#c8342a'), beacon: flat('#ffab2e') }, turns = [];
  for (const [k, g] of Object.entries(v.parts)) { const m = new THREE.Mesh(g, k === 'paint' ? paint : lights[k] ?? mats.fit); m.castShadow = m.receiveShadow = true; m.name = k; group.add(m); }
  for (const w of v.wheels) { const side = new THREE.Group(), turn = new THREE.Mesh(v.wheel, mats.fit); side.position.set(w.x, v.r, w.z); side.rotation.y = w.s > 0 ? 0 : Math.PI; turn.castShadow = true; turn.userData.s = w.s; side.add(turn); group.add(side); turns.push(turn); }
  let lift = null;
  if (v.lift) {
    // The arm turns on its base and the basket stays level. lift(0) rests, lift(1) is up at a street light.
    const at = [-0.76, 0.8, 0], end = [0.95, 1.14, 0], arm = new THREE.Group(), basket = new THREE.Group(), fill = (g, p, o) => { for (const [k, geo] of Object.entries(p)) if (geo) { const m = new THREE.Mesh(geo, k === 'paint' ? paint : mats.fit); m.position.set(-o[0], -o[1], 0); m.castShadow = true; g.add(m); } };
    fill(arm, v.lift[0], at); fill(basket, v.lift[1], end); arm.position.set(...at); basket.position.set(end[0] - at[0], end[1] - at[1], 0); arm.add(basket); group.add(arm);
    lift = (t) => { arm.rotation.z = t * 0.5; basket.rotation.z = -t * 0.5; };
  }
  group.userData = { lights, paint, info: v, lift, roll: (d) => { for (const t of turns) t.rotation.z -= (d / v.r) * t.userData.s; } };
  return group;
}
