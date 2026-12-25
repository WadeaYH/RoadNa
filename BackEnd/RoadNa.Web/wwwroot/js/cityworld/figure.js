import * as THREE from './three.js';
import { clamp, lerp, smooth } from './kit.js';

// The people of RoadNa, drawn once and used everywhere: the 3D city, the Live map, the home film and the pictures.
// Every body part is a smooth shape, shared by the whole crowd, so sixty people cost a few dozen drawings.
// A person faces +x, y is up and +z is the right hand. One unit is one person and a third: 0.75 is the full height.

const H = { ankle: 0.041, shin: 0.163, thigh: 0.173, arm: 0.124, fore: 0.112, neck: 0.205, head: 0.291, hipZ: 0.035 };
const HIP = H.ankle + H.shin + H.thigh;

// ---------- Shapes ----------
const col = new THREE.Color();
class Shape {
  constructor() { this.pos = []; this.nor = []; this.col = []; }
  /** A tube through rings [y, x, rx, rz, z?]; a ring with no size closes the end. n is how square a ring is (2 is round). */
  tube(rings, color, seg, o = {}) {
    const N = seg, P = [], n = 2 / (o.n ?? 2);
    for (const [y, x, rx, rz, z = 0] of rings) for (let i = 0; i <= N; i++) { const a = (i / N) * Math.PI * 2, c = Math.cos(a), s = Math.sin(a); P.push([x + Math.sign(c) * Math.abs(c) ** n * rx, y, z + Math.sign(s) * Math.abs(s) ** n * rz]); }
    return this.grid(P, rings.length, N + 1, color, true, o);
  }
  /** A ball that f may bend: f(direction) gives the point. */
  ball(f, color, seg, o = {}) {
    const N = seg, M = Math.max(5, Math.round(seg * 0.62)), P = [];
    for (let j = 0; j <= M; j++) for (let i = 0; i <= N; i++) { const t = (j / M) * Math.PI, a = (i / N) * Math.PI * 2; P.push(f([Math.cos(a) * Math.sin(t), Math.cos(t), Math.sin(a) * Math.sin(t)])); }
    return this.grid(P, M + 1, N + 1, color, true, o);
  }
  egg(x, y, z, rx, ry, rz, color, seg, tilt = 0) { const c = Math.cos(tilt), s = Math.sin(tilt); return this.ball(([a, b, d]) => { const u = a * rx, v = b * ry; return [x + u * c - v * s, y + u * s + v * c, z + d * rz]; }, color, seg); }
  grid(P, rows, cols, color, closed, o = {}) {
    const N = P.map(() => [0, 0, 0]), T = [];
    for (let r = 0; r < rows - 1; r++) for (let c = 0; c < cols - 1; c++) { const a = r * cols + c, b = a + 1, d = a + cols, e = d + 1; T.push([a, b, d], [b, e, d]); }
    for (const t of T) {
      const [p, q, s] = t.map((i) => P[i]), u = [q[0] - p[0], q[1] - p[1], q[2] - p[2]], v = [s[0] - p[0], s[1] - p[1], s[2] - p[2]], n = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]];
      for (const i of t) for (let k = 0; k < 3; k++) N[i][k] += n[k];
    }
    if (closed) for (let r = 0; r < rows; r++) { const a = N[r * cols], b = N[r * cols + cols - 1]; for (let k = 0; k < 3; k++) a[k] = b[k] = a[k] + b[k]; }
    // one normal for each closed end
    for (const r of [0, rows - 1]) { const p = P[r * cols]; if (!P.slice(r * cols, r * cols + cols).every((q) => Math.hypot(q[0] - p[0], q[1] - p[1], q[2] - p[2]) < 1e-5)) continue; const s = [0, 0, 0]; for (let c = 0; c < cols; c++) for (let k = 0; k < 3; k++) s[k] += N[r * cols + c][k]; for (let c = 0; c < cols; c++) N[r * cols + c] = [...s]; }
    let cx = 0, cy = 0, cz = 0; for (const p of P) { cx += p[0]; cy += p[1]; cz += p[2]; } cx /= P.length; cy /= P.length; cz /= P.length;
    let turn = 0; P.forEach((p, i) => { turn += N[i][0] * (p[0] - cx) + N[i][1] * (p[1] - cy) + N[i][2] * (p[2] - cz); });
    const sign = (o.flip ? -1 : 1) * (turn < 0 ? -1 : 1);
    for (const t of T) for (const i of sign < 0 ? [t[0], t[2], t[1]] : t) {
      const n = N[i], l = (Math.hypot(...n) || 1) * sign; this.pos.push(...P[i]); this.nor.push(n[0] / l, n[1] / l, n[2] / l);
      col.set(typeof color === 'function' ? color(P[i]) : color); this.col.push(col.r, col.g, col.b);
    }
    return this;
  }
  mirror(f) { f(1); f(-1); return this; }
  geometry() {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(this.pos, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(this.nor, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(this.col, 3));
    g.computeBoundingSphere(); return g;
  }
}
const W = '#ffffff', SHADE = '#d9d9d9', DARK = '#9a9a9a';
const capsule = (l, r0, r1, bulge = 0, at = 0.35) => { const out = [[r0, 0, 0, 0]]; for (const a of [0.35, 0.7, 1.05, 1.4]) out.push([Math.cos(a) * r0, 0, Math.sin(a) * r0, Math.sin(a) * r0]); for (let i = 1; i <= 7; i++) { const t = i / 8, r = lerp(r0, r1, t) + bulge * Math.exp(-(((t - at) / 0.26) ** 2)); out.push([-l * t, 0, r, r]); } for (const a of [1.57, 1.2, 0.8, 0.4]) out.push([-l - Math.cos(a) * r1, 0, Math.sin(a) * r1, Math.sin(a) * r1]); out.push([-l - r1, 0, 0, 0]); return out; };

// The head: an egg with a jaw. k is the size of a shell around it (hair, scarf, helmet).
const HEAD = { x: 0.066, y: 0.079, z: 0.06 };
function skull([a, b, c], k = 1) {
  const low = clamp(-b, 0, 1), jaw = 1 - 0.3 * low ** 1.6, chin = a > 0 ? 0.012 * low * a : -0.018 * low * -a * -1;
  return [a * HEAD.x * (1 - 0.12 * low ** 2) * k + chin + (a < 0 ? -0.004 : 0) * k, b * HEAD.y * k, c * HEAD.z * jaw * k];
}
// A shell that covers a part of the head: cover(direction) is above 0 where it lies on the head, below 0 where it is hidden inside.
const shell = (cover, thick, soft = 0.12) => (d) => { const t = smooth(clamp(cover(d) / soft, 0, 1)); return skull(d, lerp(0.93, 1 + (typeof thick === 'function' ? thick(d) : thick), t)); };

const torso = (f) => (f
  ? [[-0.018, 0, 0.0535, 0.0725], [-0.02, 0, 0.061, 0.0775], [-0.016, 0, 0.062, 0.0785], [0.012, 0, 0.0545, 0.0705], [0.05, 0, 0.044, 0.056], [0.085, 0.001, 0.046, 0.06], [0.12, 0.006, 0.055, 0.069], [0.145, 0.004, 0.053, 0.074], [0.17, 0, 0.044, 0.074], [0.19, -0.002, 0.036, 0.058], [0.204, -0.002, 0.029, 0.036], [0.213, -0.002, 0.024, 0.026], [0.214, -0.002, 0, 0]]
  : [[-0.02, 0, 0.052, 0.0715], [-0.022, 0, 0.061, 0.0765], [-0.018, 0, 0.062, 0.0775], [0.018, 0, 0.0535, 0.0715], [0.06, 0, 0.05, 0.07], [0.1, 0.001, 0.053, 0.078], [0.138, 0.003, 0.056, 0.084], [0.162, 0.001, 0.05, 0.083], [0.183, -0.002, 0.041, 0.067], [0.203, -0.003, 0.031, 0.042], [0.213, -0.003, 0.026, 0.029], [0.214, -0.003, 0, 0]]);
const wider = (rings, k, from, to) => rings.filter(([y, , a]) => y >= from - 1e-6 && y <= to + 1e-6 && a > 0).map(([y, x, a, c]) => [y, x, a + k, c + k]);
// The rings between two heights, with one exactly on each edge
function band(rings, from, to, k) {
  const at = (y) => { for (let i = 0; i < rings.length - 1; i++) { const p = rings[i], q = rings[i + 1]; if (y >= p[0] && y <= q[0]) { const t = (y - p[0]) / (q[0] - p[0]); return p.map((v, j) => lerp(v, q[j], t)); } } return rings[0]; };
  const inner = rings.filter((r) => r[0] > from + 0.002 && r[0] < to - 0.002); return [at(from), ...inner, at(to)].map(([, x, a, c], i, l) => [i === 0 ? from : i === l.length - 1 ? to : inner[i - 1][0], x, a + k, c + k]);
}

const PARTS = {
  // Clothes and skin that take a colour of their own (white here)
  torsoM: (s, q) => s.tube(torso(false), (p) => (p[1] > 0.2 ? SHADE : W), q, { n: 2.35 }),
  torsoF: (s, q) => s.tube(torso(true), (p) => (p[1] > 0.2 ? SHADE : W), q, { n: 2.2 }),
  upper: (s, q) => s.tube(capsule(H.arm, 0.0275, 0.0225, 0.002), W, q * 0.7 | 0),
  fore: (s, q) => s.tube([...capsule(H.fore, 0.0222, 0.0168, 0.002, 0.2).slice(0, -5), [-H.fore + 0.004, 0, 0.0185, 0.0185], [-H.fore - 0.002, 0, 0.018, 0.018], [-H.fore - 0.002, 0, 0, 0]], (p) => (p[1] < -H.fore + 0.006 ? SHADE : W), q * 0.7 | 0),
  bare: (s, q) => s.tube(capsule(H.fore, 0.0205, 0.0135, 0.0022, 0.2), W, q * 0.7 | 0),
  sleeve: (s, q) => s.tube([[0.028, 0, 0, 0], [0.0235, 0, 0.0115, 0.0115], [0.015, 0, 0.0205, 0.0205], [0.002, 0, 0.0268, 0.0268], [-0.03, 0, 0.0278, 0.0278], [-0.07, 0, 0.0278, 0.0278], [-0.072, 0, 0.026, 0.026], [-0.066, 0, 0.018, 0.018]], (p) => (p[1] < -0.064 ? SHADE : W), q * 0.7 | 0),
  arm: (s, q) => s.tube(capsule(H.arm, 0.0235, 0.0205, 0.0025), W, q * 0.7 | 0),
  hand: (s, q) => { const n = q * 0.6 | 0; s.tube([[0.006, 0, 0.0128, 0.0128], [-0.006, 0, 0.0122, 0.0135], [-0.018, 0.001, 0.0105, 0.0175], [-0.03, 0.003, 0.0098, 0.0172], [-0.041, 0.007, 0.0085, 0.0148], [-0.049, 0.011, 0.006, 0.0105], [-0.053, 0.013, 0, 0]], W, n, { n: 2.6 }); s.egg(0.0125, -0.021, 0, 0.0062, 0.0155, 0.0066, W, n, 0.55); },
  hips: (s, q) => s.tube([[0.03, 0, 0, 0], [0.03, 0, 0.044, 0.06], [0.01, 0, 0.05, 0.067], [-0.015, 0, 0.051, 0.07], [-0.036, 0, 0.044, 0.064], [-0.05, 0, 0.028, 0.046], [-0.054, 0, 0, 0]], W, q, { n: 2.3 }),
  thigh: (s, q) => s.tube(capsule(H.thigh, 0.036, 0.0285, 0.0035, 0.3), W, q * 0.8 | 0),
  shin: (s, q) => s.tube([...capsule(H.shin, 0.0285, 0.0235, 0.0025, 0.22).slice(0, -5), [-H.shin + 0.012, 0, 0.0242, 0.0242], [-H.shin - 0.004, 0, 0.0246, 0.0246], [-H.shin - 0.006, 0, 0.0235, 0.0235], [-H.shin + 0.006, 0, 0.016, 0.016]], (p) => (p[1] < -H.shin + 0.008 ? SHADE : W), q * 0.8 | 0),
  shoe: (s, q) => {
    const last = (h0, h1, k) => { const P = [], rows = 12, cols = q, len = [-0.03, 0.068]; for (let j = 0; j <= rows; j++) { const t = j / rows, x = lerp(len[0], len[1], t), w = 0.0235 * k * Math.pow(Math.max(0, 1 - Math.abs(t * 2 - 1) ** 3.2), 0.5) * (0.86 + 0.2 * smooth(clamp(t * 1.4, 0, 1))), top = Math.min(h1, lerp(h1, h0 + 0.014, smooth(clamp((t - 0.36) / 0.5, 0, 1)))); for (let i = 0; i <= cols; i++) { const a = (i / cols) * Math.PI * 2, c = Math.cos(a), b = Math.sin(a), e = 0.62; P.push([x, h0 + (Math.sign(b) * Math.abs(b) ** e + 1) / 2 * (top - h0) * (w < 0.003 ? 0.6 : 1), Math.sign(c) * Math.abs(c) ** e * w]); } } return [P, rows + 1, cols + 1]; };
    const g0 = -H.ankle; s.grid(...last(g0 + 0.008, 0.002, 1), W, true); s.grid(...last(g0, g0 + 0.011, 1.07), '#efefec', true);
  },
  skirt: (s, q) => s.tube([[0.03, 0, 0, 0], [0.03, 0, 0.045, 0.058], [0, 0, 0.0565, 0.0735], [-0.08, 0.001, 0.063, 0.078], [-0.18, 0.002, 0.071, 0.085], [-0.27, 0.002, 0.08, 0.092], [-0.318, 0.002, 0.085, 0.096], [-0.322, 0.002, 0.083, 0.094], [-0.3, 0.002, 0.06, 0.07]], (p) => (p[1] < -0.312 ? SHADE : W), q),
  head: (s, q) => { s.ball((d) => skull(d), W, q * 1.5 | 0); s.tube([[-0.04, -0.012, 0.0265, 0.0265], [-0.065, -0.013, 0.0245, 0.0245], [-0.1, -0.012, 0.0265, 0.0275]], SHADE, q * 0.8 | 0); s.egg(0.0655, -0.013, 0, 0.0088, 0.0118, 0.0068, W, q * 0.6 | 0, 0.2); s.mirror((k) => { s.egg(-0.004, -0.007, k * 0.0595, 0.0115, 0.0165, 0.006, W, q * 0.6 | 0, -0.15); s.egg(-0.002, -0.007, k * 0.0645, 0.0062, 0.0105, 0.0024, DARK, q * 0.5 | 0, -0.15); }); },
  // Eyes, brows and mouth: colours of their own
  face: (s, q) => {
    const n = q * 0.6 | 0; s.mirror((k) => { s.egg(0.0585, 0.002, k * 0.0232, 0.0042, 0.0082, 0.0058, '#241b18', n); s.egg(0.0622, 0.0054, k * 0.0216, 0.0012, 0.002, 0.0017, '#ffffff', 6); });
    const line = (pts, r, color) => { for (let i = 0; i < pts.length - 1; i++) { const a = pts[i], b = pts[i + 1], m = a.map((v, j) => (v + b[j]) / 2), l = Math.hypot(b[1] - a[1], b[2] - a[2]) / 2 + r * 0.6, t = Math.atan2(b[1] - a[1], b[2] - a[2]); s.ball(([x, y, z]) => { const u = z * l, v = y * r; return [m[0] + x * r * 0.8, m[1] + u * Math.sin(t) + v * Math.cos(t), m[2] + u * Math.cos(t) - v * Math.sin(t)]; }, color, Math.max(6, n * 0.7 | 0)); } };
    line([[0.0575, -0.0365, -0.0135], [0.0605, -0.0395, -0.005], [0.0605, -0.0395, 0.005], [0.0575, -0.0365, 0.0135]], 0.0019, '#8a3f38');
  },
  brows: (s, q) => { const n = Math.max(6, q * 0.5 | 0); s.mirror((k) => { for (const [z, y, x, t] of [[0.0165, 0.0185, 0.0622, 0.12], [0.0275, 0.0188, 0.058, -0.22]]) s.ball(([a, b, c]) => { const u = c * 0.0078, v = b * 0.0026; return [x + a * 0.003, y + u * Math.sin(t) + v, k * (z + u)]; }, W, n); }); },
  // Hair, one shape for each cut
  short: (s, q) => s.ball(shell(([a, b, c]) => b - (a > 0.25 ? 0.42 + 0.16 * c : a > -0.15 ? lerp(-0.12, 0.42, smooth((a + 0.15) / 0.4)) : lerp(-0.5, -0.12, smooth((a + 1) / 0.85))), ([a, b, c]) => 0.1 + 0.075 * clamp(b, 0, 1) * (0.7 + 0.5 * clamp(a, 0, 1)) + 0.012 * Math.sin(c * 9 + a * 6)), W, q * 1.8 | 0),
  crop: (s, q) => s.ball(shell(([a, b]) => b - (a > 0.2 ? 0.5 : a > -0.15 ? lerp(0.0, 0.5, smooth((a + 0.15) / 0.35)) : lerp(-0.35, 0, smooth((a + 1) / 0.85))), 0.055), W, q * 1.8 | 0),
  long: (s, q) => { s.ball(shell(([a, b, c]) => b - (a > 0.1 ? 0.5 - 0.55 * Math.abs(c) ** 1.5 : a > -0.1 ? -0.55 : -1.2), ([a, b, c]) => 0.1 + 0.05 * clamp(b, 0, 1) + 0.1 * Math.abs(c) ** 5), W, q * 1.8 | 0); s.tube([[0.01, -0.03, 0.045, 0.062], [-0.03, -0.038, 0.04, 0.066], [-0.075, -0.044, 0.035, 0.066], [-0.115, -0.046, 0.03, 0.06], [-0.14, -0.046, 0.022, 0.046], [-0.152, -0.046, 0, 0]], W, q); },
  bun: (s, q) => { s.ball(shell(([a, b, c]) => b - (a > 0.1 ? 0.52 - 0.3 * Math.abs(c) : a > -0.15 ? 0 : -0.45), 0.075), W, q * 1.8 | 0); s.egg(-0.066, 0.036, 0, 0.026, 0.026, 0.028, W, q); },
  beard: (s, q) => s.ball(shell(([a, b, c]) => (a > -0.05 ? -b - (0.4 - 0.42 * Math.abs(c) ** 1.6) : -1), 0.03, 0.12), W, q * 1.8 | 0),
  hijab: (s, q) => {
    s.ball(shell(([a, b, c]) => (a < 0.1 ? 1 : Math.hypot((b + 0.06) / 0.62, c / 0.66) - 1 + (a < 0.35 ? (0.35 - a) * 2 : 0)), ([a, b, c]) => 0.13 + 0.03 * clamp(b, 0, 1) + 0.075 * Math.abs(c) ** 4, 0.2), W, q * 2 | 0);
    s.tube([[-0.028, -0.004, 0.056, 0.053], [-0.05, 0.0, 0.054, 0.052], [-0.072, 0.0, 0.052, 0.056], [-0.093, 0.0, 0.058, 0.074], [-0.112, 0.001, 0.062, 0.088], [-0.135, 0.004, 0.066, 0.09], [-0.158, 0.007, 0.067, 0.082], [-0.17, 0.009, 0.064, 0.074], [-0.168, 0.008, 0.05, 0.06]], (p) => (p[1] < -0.166 ? SHADE : W), q * 1.2 | 0);
    s.tube([[-0.05, 0.028, 0.034, 0.04], [-0.066, 0.03, 0.037, 0.045], [-0.082, 0.028, 0.036, 0.05], [-0.094, 0.024, 0.03, 0.05]], SHADE, q);
  },
  helmet: (s, q) => {
    s.ball(shell(([, b]) => b - 0.24, ([, b, c]) => 0.17 + 0.05 * clamp(b, 0, 1) + (Math.abs(c) < 0.16 && b > 0.3 ? 0.025 : 0), 0.1), W, q * 2 | 0);
    s.tube([[0.022, 0.006, 0.078, 0.07], [0.0195, 0.008, 0.088, 0.0775], [0.0165, 0.009, 0.0895, 0.0785], [0.0145, 0.007, 0.082, 0.073], [0.02, 0.004, 0.07, 0.064]], (p) => (p[1] < 0.0155 ? SHADE : W), q * 1.4 | 0);
  },
  cap: (s, q) => { s.ball(shell(([, b]) => b - 0.2, 0.12, 0.1), W, q * 1.8 | 0); const P = [], rows = 7, cols = q; for (let j = 0; j <= rows; j++) for (let i = 0; i <= cols; i++) { const a = lerp(-1.15, 1.15, i / cols), r = j < 4 ? lerp(0.9, 1.75, j / 3) : lerp(1.75, 0.9, (j - 4) / 3), y = 0.026 - (r - 0.9) * 0.012 - (j < 4 ? 0 : 0.004) - Math.abs(a) * 0.006; P.push([Math.cos(a) * HEAD.x * r * (r > 1 ? 1 - 0.1 * Math.abs(a) : 1), y, Math.sin(a) * HEAD.z * Math.min(r, 1.16)]); } s.grid(P, rows + 1, cols + 1, W, false); s.egg(0, 0.0915, 0, 0.007, 0.004, 0.007, W, 8); },
  glasses: (s, q) => { const n = q; s.mirror((k) => { const P = [], R = 0.0135, t = 0.0014; for (let j = 0; j <= n; j++) for (let i = 0; i <= 6; i++) { const a = (j / n) * 6.2832, b = (i / 6) * 6.2832; P.push([0.0675 + Math.cos(b) * t - 0.0025 * Math.cos(a) * k * 1, 0.003 + Math.sin(a) * (R + Math.sin(b) * t) * 0.92, k * 0.0232 + Math.cos(a) * (R + Math.sin(b) * t)]); } s.grid(P, n + 1, 7, '#2b3438', false); s.tube([[-0.036, 0, 0.0012, 0.0012], [0.034, 0, 0.0012, 0.0012]].map(([y, , a]) => [y, 0, a, a]), '#2b3438', 5); }); s.egg(0.0685, 0.0055, 0, 0.0014, 0.0014, 0.0105, '#2b3438', 6); },
  // The work vest: high visibility orange with grey bands and a zip
  vest: (s, q) => {
    const R = torso(false); s.tube([...band(R, -0.0179, 0.182, 0.0065)], '#f4792b', q, { n: 2.35 });
    for (const [a, b] of [[0.014, 0.029], [0.066, 0.081]]) { s.tube(band(R, a - 0.004, b + 0.004, 0.0085), '#d9e65a', q, { n: 2.35 }); s.tube(band(R, a, b, 0.0098), '#eef2ef', q, { n: 2.35 }); }
    s.mirror((k) => { for (const f of [1, -1]) { const P = []; for (let j = 0; j <= 10; j++) { const t = j / 10, y = lerp(0.075, 0.196, t), r = band(R, y - 0.001, y + 0.001, 0.0105)[0], a = lerp(0.62, 0.86, t); for (let i = 0; i <= 1; i++) { const w = a + (i - 0.5) * 0.2; const c = Math.cos(w), z = Math.sin(w), n = 2 / 2.35; P.push([r[1] + f * c ** n * r[2], y, k * z ** n * r[3]]); } } s.grid(P, 11, 2, '#eef2ef', false, { flip: false }); } });
    s.tube([[-0.018, 0.0645, 0.002, 0.003], [0.02, 0.0605, 0.002, 0.003], [0.09, 0.0625, 0.002, 0.003], [0.14, 0.0655, 0.002, 0.003]], '#7c3d17', 6);
  },
  // Things to hold or wear
  phone: (s) => { s.tube([[-0.036, 0, 0, 0], [-0.036, 0, 0.0034, 0.017], [0.036, 0, 0.0034, 0.017], [0.036, 0, 0, 0]], '#222c30', 24, { n: 9 }); s.tube([[-0.032, -0.0028, 0, 0], [-0.032, -0.0028, 0.0014, 0.0148], [0.032, -0.0028, 0.0014, 0.0148], [0.032, -0.0028, 0, 0]], '#9fe0da', 24, { n: 9 }); s.egg(0.0034, 0.027, 0.0095, 0.0016, 0.0042, 0.0042, '#55666b', 8); },
  shovel: (s, q) => { s.tube([[0.0, 0, 0.0052, 0.0052], [-0.4, 0, 0.0052, 0.0052]], '#b98a58', 8); s.ball(([a, b, c]) => [a * 0.006, 0.004 + b * 0.007, c * 0.026], '#39454a', 10); s.tube([[-0.39, 0, 0.0075, 0.0085], [-0.42, 0.003, 0.0055, 0.024], [-0.43, 0.004, 0.0038, 0.036], [-0.47, 0.004, 0.003, 0.037], [-0.505, 0.0, 0.0025, 0.03], [-0.52, -0.002, 0.001, 0.01]], '#8b979a', q, { n: 3 }); },
  sign: (s) => { s.tube([[-0.05, 0, 0.007, 0.007], [0.24, 0, 0.007, 0.007]], '#b98a58', 8); s.tube([[0.17, 0, 0, 0], [0.17, 0, 0.007, 0.15], [0.375, 0, 0.007, 0.15], [0.375, 0, 0, 0]], W, 28, { n: 12 }); },
  bag: (s, q) => { s.tube([[-0.075, 0, 0, 0], [-0.073, 0, 0.016, 0.026], [-0.06, 0, 0.022, 0.034], [-0.01, 0, 0.022, 0.034], [0.004, 0, 0.018, 0.029], [0.006, 0, 0, 0]], W, q, { n: 3.6 }); s.tube([[-0.018, 0.0225, 0.002, 0.03], [-0.028, 0.0235, 0.002, 0.03]], DARK, 12, { n: 5 }); },
  backpack: (s, q) => { s.tube([[-0.0, -0.075, 0, 0], [0.004, -0.075, 0.024, 0.046], [0.02, -0.078, 0.032, 0.056], [0.1, -0.077, 0.032, 0.056], [0.14, -0.072, 0.026, 0.048], [0.152, -0.068, 0.014, 0.03], [0.154, -0.066, 0, 0]], W, q, { n: 3 }); s.tube([[0.022, -0.1, 0.014, 0.036], [0.07, -0.1, 0.014, 0.036], [0.074, -0.098, 0, 0]], SHADE, q, { n: 3.4 }); s.mirror((k) => { const P = []; for (let i = 0; i <= 14; i++) { const a = lerp(-0.5, 3.5, i / 14), x = -0.005 - Math.cos(a) * 0.063, y = 0.095 + Math.sin(a) * 0.092; for (const [w, d] of [[-1, 0], [-1, 1], [1, 1], [1, 0]]) P.push([x + Math.cos(a) * d * -0.005, y + Math.sin(a) * d * 0.005, k * (0.046 + w * 0.0095)]); } s.grid(P, 15, 4, DARK, false); }); },
};

const cache = new Map();
const partGeometry = (name, detail) => { const k = name + detail; if (!cache.has(k)) { const s = new Shape(); PARTS[name](s, detail > 1 ? 12 : detail < 1 ? 44 : 26); cache.set(k, s.geometry()); } return cache.get(k); };
const PAIRS = new Set(['upper', 'fore', 'bare', 'sleeve', 'arm', 'hand', 'thigh', 'shin', 'shoe']);

// ---------- Who a person is ----------
export const SKIN = ['#f0cda8', '#e2b48a', '#d29d70', '#b97f55', '#9a6642'];
const TOPS = ['#1f7f7c', '#eef0ec', '#e3a04d', '#b9634b', '#7f9a7c', '#46698f', '#d9d2c0', '#8dc0b6', '#c65a4e', '#5d5575', '#34454d'], PANTS = ['#3a464e', '#55656a', '#b7a688', '#2c383d', '#445868', '#6f5f4d'];
const HAIRS = ['#2a221d', '#3b2c22', '#1d1a19', '#5b4331', '#77726c'], SCARF = ['#d3a0ad', '#7ba0ad', '#e8e1d2', '#a95a55', '#4a6f96', '#e5cfab', '#88a184', '#39494f'], SHOES = ['#f2f1ec', '#33393c', '#6d5140', '#c9ccc9', '#2f5c74'], ABAYA = ['#2f383d', '#4b5a66', '#6b4f55', '#3f5a52', '#8c7a66'];

/** What a person looks like. R is a random source; everything can be given. Colours are THREE.Color. */
export function makeLook(R, o = {}) {
  const c = (v) => new THREE.Color(v), female = o.female ?? R() < 0.5, hijab = o.hijab ?? (female && R() < 0.62), hair = o.hair ?? R.pick(HAIRS), dress = o.dress ?? (female && R() < (hijab ? 0.45 : 0.15));
  return {
    female, hijab, dress, hat: o.hat ?? false, cap: o.cap ?? (!female && R() < 0.14), vest: o.vest ?? false, cut: o.cut ?? (female ? R.pick(['long', 'bun', 'long']) : R.pick(['short', 'short', 'crop'])), beard: o.beard ?? (!female && R() < 0.38), glasses: o.glasses ?? R() < 0.12,
    sleeves: o.sleeves ?? (hijab || dress ? 'long' : R() < 0.5 ? 'long' : 'short'), bag: o.bag ?? (female && R() < 0.4), backpack: o.backpack ?? (R() < 0.18 && !dress), size: o.size ?? (female ? R.range(0.93, 0.99) : R.range(0.98, 1.05)),
    shirt: c(o.shirt ?? (dress ? R.pick(ABAYA) : R.pick(TOPS))), pants: c(o.pants ?? R.pick(PANTS)), skin: c(o.skin ?? R.pick(SKIN)), hairColor: c(hijab ? o.scarf ?? R.pick(SCARF) : hair), brow: c(hair).multiplyScalar(0.8), shoe: c(o.shoe ?? R.pick(SHOES)), extra: c(o.extra ?? R.pick(['#6d5140', '#33424a', '#b9634b', '#1f7f7c'])), capColor: c(o.capColor ?? R.pick(['#1f7f7c', '#33424a', '#b9634b'])), hatColor: c(o.hatColor ?? '#f6c945'),
  };
}

// ---------- The crowd ----------
const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);
const WHITE = new THREE.Color(1, 1, 1), SIGN = [new THREE.Color('#f7f6f0'), new THREE.Color('#f3ab4c')], GLOVE = new THREE.Color('#4a5559'), ZERO = new THREE.Matrix4().makeScale(0, 0, 0);

/** The drawings of all people under one parent. Use: begin(), add(look, pose, base) for each person, end(). */
export function createFigures(parent, { max = 40, detail = 2, material } = {}) {
  const mat = material ?? new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.78, envMapIntensity: 0.9, side: THREE.DoubleSide }), pools = {}, n = {};
  function pool(name) {
    if (pools[name]) return pools[name];
    const m = new THREE.InstancedMesh(partGeometry(name, detail), mat, max * (PAIRS.has(name) ? 2 : 1)); m.castShadow = m.receiveShadow = true; m.frustumCulled = false; m.instanceMatrix.setUsage(THREE.DynamicDrawUsage); m.setColorAt(0, WHITE); m.count = 0; n[name] = 0; parent.add(m); return (pools[name] = m);
  }
  const put = (name, matrix, color = WHITE) => { const m = pool(name), i = n[name]; if (i >= m.instanceMatrix.count) return; m.setMatrixAt(i, matrix); m.setColorAt(i, color); n[name] = i + 1; };

  const body = new THREE.Matrix4(), chest = new THREE.Matrix4(), head = new THREE.Matrix4(), hip = new THREE.Matrix4(), t = new THREE.Matrix4(), r = new THREE.Matrix4(), m = new THREE.Matrix4(), X = V(), Y = V(), Z = V(), a = V(), b = V(), c = V(), d = V(), e = V(), up = V(0, 1, 0), pole = V(), q = new THREE.Quaternion(), eu = new THREE.Euler();
  // A limb from p to s; front says where its front looks.
  function limb(name, p, s, front, color, scale = 1) {
    Y.copy(p).sub(s).normalize(); Z.crossVectors(front, Y); if (Z.lengthSq() < 1e-6) Z.set(0, 0, 1); Z.normalize(); X.crossVectors(Y, Z);
    m.makeBasis(X, Y, Z).setPosition(p); if (scale !== 1) m.scale(d.set(scale, scale, scale)); put(name, t.multiplyMatrices(body, m), color);
  }
  // Two bones to a point: where the elbow goes.
  function bend2(p, target, l1, l2, toward, joint) {
    e.copy(target).sub(p); let l = e.length(); const L = Math.min(l, (l1 + l2) * 0.998); if (l > L) { target.copy(p).addScaledVector(e.normalize(), L); l = L; } e.copy(target).sub(p).divideScalar(l || 1);
    const k = (l1 * l1 - l2 * l2 + l * l) / (2 * l), h = Math.sqrt(Math.max(0, l1 * l1 - k * k)); d.copy(toward).addScaledVector(e, -toward.dot(e)).normalize(); return joint.copy(p).addScaledVector(e, k).addScaledVector(d, h);
  }
  const hands = [V(), V()], elbows = [V(), V()], shoulders = [V(), V()], fronts = [V(), V()], legs = [0, 1].map(() => ({ hip: V(), knee: V(), foot: V(), pitch: 0 }));

  /** pose: walk 0-1, phase, armL, armR (0 hangs, 3 is up), elbowL, elbowR, openL, openR (away from the body), bend, crouch, yaw, nod, hold, reach. */
  function add(look, pose, base) {
    body.copy(base); if (look.size !== 1) body.scale(d.set(look.size, look.size, look.size));
    const A = 0.44 * (pose.walk ?? 0), ph = pose.phase ?? 0, crouch = pose.crouch ?? 0, bendv = pose.bend ?? 0;
    // Legs first: the lower foot stands on the ground and carries the body.
    let low = 0;
    for (let i = 0; i < 2; i++) {
      const g = legs[i], f = ph + (i ? 0 : Math.PI), th = A * Math.sin(f) + crouch * (i ? 1.0 : 0.55) + (A ? 0 : i ? 0.02 : -0.015), kn = 0.05 + A * (0.3 + 1.9 * Math.max(0, Math.cos(f + 0.35)) ** 1.6) + crouch * (i ? 1.5 : 1.45), z = (i ? 1 : -1) * (H.hipZ + crouch * 0.022);
      g.hip.set(0, 0, z); g.knee.set(Math.sin(th) * H.thigh, -Math.cos(th) * H.thigh, z); g.foot.set(g.knee.x + Math.sin(th - kn) * H.shin, g.knee.y - Math.cos(th - kn) * H.shin, z); g.pitch = clamp((th - kn) * 0.75 + A * 0.55 * Math.max(0, Math.sin(f)), -0.9, 0.35); low = Math.min(low, g.foot.y);
    }
    const hy = -low + H.ankle + (pose.lift ?? 0), hx = -crouch * 0.05 - bendv * 0.03, lean = bendv + 0.05 * (pose.walk ?? 0), twist = -A * 0.3 * Math.sin(ph) + (pose.twist ?? 0);
    for (const g of legs) for (const p of [g.hip, g.knee, g.foot]) { p.y += hy; p.x += hx; }
    hip.makeTranslation(hx, hy, 0);
    q.setFromEuler(eu.set(0, twist, -lean, 'ZYX')); chest.compose(a.set(hx, hy, 0), q, b.set(1, 1, 1));
    const T = look.female ? 'torsoF' : 'torsoM', sz = look.female ? 0.066 : 0.078, long = look.sleeves !== 'short';
    put(T, m.multiplyMatrices(body, chest), look.shirt); if (look.vest) put('vest', m, WHITE); if (look.backpack && !look.vest) put('backpack', m, look.extra);
    // Legs, or a dress over them
    const F = c.set(1, 0, 0);
    if (look.dress) { const s = 1 + A * 0.5 * Math.abs(Math.sin(ph)); r.makeRotationZ(-0.1 * A); t.makeScale(s, 1, 1); m.multiplyMatrices(body, hip).multiply(r).multiply(t); put('skirt', m, look.shirt); }
    else { put('hips', m.multiplyMatrices(body, hip), look.pants); for (const g of legs) { limb('thigh', g.hip, g.knee, F.set(1, 0, 0), look.pants); limb('shin', g.knee, g.foot, F.set(1, 0, 0), look.pants); } }
    legs.forEach((g, i) => { q.setFromEuler(eu.set(0, i ? -0.1 : 0.1, g.pitch, 'YXZ')); m.compose(g.foot, q, b.set(1, 1, 1)); put('shoe', t.multiplyMatrices(body, m), look.shoe); });
    // Head: it keeps looking ahead when the back bends
    a.set(-0.004, H.neck + 0.012, 0).applyMatrix4(chest); q.setFromEuler(eu.set(0, (pose.yaw ?? 0), -(lean * 0.45 + (pose.nod ?? 0)), 'YZX')); head.compose(a, q, b.set(1, 1, 1)); head.multiply(t.makeTranslation(0.006, H.head - H.neck - 0.012, 0)); m.multiplyMatrices(body, head); if (look.female) m.scale(d.set(0.96, 0.96, 0.96));
    put('head', m, look.skin); put('face', m); put('brows', m, look.brow);
    if (look.hijab) put('hijab', m, look.hairColor); else if (!look.hat && !look.cap) put(look.cut, m, look.hairColor); else if (look.cut !== 'bald') put('crop', m, look.hairColor);
    if (look.beard && !look.female) put('beard', m, look.hairColor); if (look.hat) put('helmet', m, look.hatColor); else if (look.cap && !look.hijab) put('cap', m, look.capColor); if (look.glasses) put('glasses', m);
    // Arms
    for (let i = 0; i < 2; i++) shoulders[i].set(-0.002, 0.16, (i ? 1 : -1) * sz).applyMatrix4(chest);
    let shovel = false;
    if (pose.hold === 'shovel') {
      // Both hands on the handle, the blade on the ground
      shovel = true; const k = pose.reach ?? 0; a.set(0.115 - k * 0.02 + hx, 0.44 - k * 0.015, -0.035); b.set(0.36 + k * 0.075, 0.03 + Math.max(0, k) * 0.05, 0.03); e.copy(b).sub(a).normalize();
      hands[0].copy(a).addScaledVector(e, 0.015); hands[1].copy(a).addScaledVector(e, 0.165); X.copy(e).negate(); Z.set(0, 0, 1).addScaledVector(X, -X.z).normalize(); Y.crossVectors(X, Z); m.makeBasis(Y.clone().negate(), X, Z).setPosition(a); put('shovel', t.multiplyMatrices(body, m));
      for (let i = 0; i < 2; i++) bend2(shoulders[i], hands[i], H.arm, H.fore + 0.02, pole.set(-0.5, -0.3, (i ? 1 : -1) * 0.8), elbows[i]);
    } else for (let i = 0; i < 2; i++) {
      const side = i ? 1 : -1, th = (i ? pose.armR : pose.armL) ?? 0, el = (i ? pose.elbowR : pose.elbowL) ?? 0.18, op = (i ? pose.openR : pose.openL) ?? 0.09, inn = (i ? pose.inR : pose.inL) ?? 0;
      const dir = (ang, o, out) => out.set(Math.sin(ang) * Math.cos(o), -Math.cos(ang) * Math.cos(o), Math.sin(o) * side);
      elbows[i].copy(shoulders[i]).addScaledVector(dir(th, op, a), H.arm); hands[i].copy(elbows[i]).addScaledVector(dir(th + el, op * 0.3 - inn, a), H.fore);
    }
    for (let i = 0; i < 2; i++) {
      // the front of an arm is the side the elbow folds to
      const f = fronts[i].copy(hands[i]).sub(elbows[i]).normalize(); d.copy(elbows[i]).sub(shoulders[i]).normalize(); f.addScaledVector(d, -f.dot(d)); if (f.lengthSq() < 1e-4) f.set(1, 0, 0); f.normalize(); const front = pole.copy(f);
      limb(long ? 'upper' : 'arm', shoulders[i], elbows[i], front, long ? look.shirt : look.skin); if (!long) limb('sleeve', shoulders[i], elbows[i], front, look.shirt);
      const wrist = c.copy(hands[i]);
      a.copy(elbows[i]).sub(wrist).normalize(); b.copy(front).addScaledVector(d, -0.6); limb(long ? 'fore' : 'bare', elbows[i], wrist, b, long ? look.shirt : look.skin);
      // hands turn their thumb to the front
      const tip = Z.clone().copy(wrist).addScaledVector(a, -0.05); const palm = b.set(0.8, 0.1, 0).addScaledVector(up, 0); if (pose.hold && i) palm.set(0, 0.2, -1); limb('hand', wrist.clone(), tip, palm.clone(), look.vest ? GLOVE : look.skin);
      if (i && pose.hold === 'phone') { m.copy(head).setPosition(0, 0, 0); m.setPosition(tip.x + 0.004, tip.y + 0.018, tip.z - 0.004); r.makeRotationZ(0.12); m.multiply(r); put('phone', t.multiplyMatrices(body, m)); }
      if (i && pose.hold === 'sign') { r.makeRotationZ((pose.tilt ?? 0)); m.makeTranslation(tip.x, tip.y + 0.005, tip.z).multiply(r); put('sign', t.multiplyMatrices(body, m), SIGN[(pose.id ?? 0) % 2]); }
    }
    if (look.bag && !look.vest) { m.makeTranslation(0.0, 0.0, 0.092); t.multiplyMatrices(body, hip).multiply(m); put('bag', t, look.extra); }
  }
  return {
    pools, material: mat, add,
    begin() { for (const k in n) n[k] = 0; },
    end() { for (const k in pools) { const p = pools[k]; p.count = n[k]; p.visible = n[k] > 0; if (!n[k]) continue; p.instanceMatrix.needsUpdate = true; p.instanceColor.needsUpdate = true; } },
    dispose() { for (const p of Object.values(pools)) { parent.remove(p); p.dispose(); } mat.dispose(); },
  };
}

// ---------- Poses ----------
/** The way people in the city move, made from what they are doing. time in seconds. */
export function poseOf(p, time) {
  const w = p.stride ?? 0, s = Math.sin(p.phase ?? 0), o = { walk: w, phase: p.phase ?? 0, id: p.id ?? 0, armL: 0.04 + s * 0.5 * w, armR: 0.04 - s * 0.5 * w, elbowL: 0.2 + 0.18 * w + s * 0.14 * w, elbowR: 0.2 + 0.18 * w - s * 0.14 * w };
  if (p.mode === 'worker') { const k = Math.sin(time * 3.2 + o.id); Object.assign(o, { walk: 0, hold: 'shovel', bend: 0.42 + k * 0.06, crouch: 0.2 + k * 0.03, reach: k, nod: -0.02 }); }
  else if (p.mode === 'protest') { const k = Math.sin(time * 4 + o.id); Object.assign(o, { hold: 'sign', armR: 2.35 + k * 0.1, elbowR: 0.6, armL: 0.3 + Math.max(0, Math.sin(time * 3 + o.id * 2)) * 2.1, elbowL: 0.7, tilt: k * 0.08, lift: Math.max(0, k) * 0.02, nod: -0.08 }); }
  else if (p.mode === 'cheer') { const k = Math.sin(time * 9 + o.id); Object.assign(o, { armR: 2.7 + k * 0.18, armL: 2.7 - k * 0.18, elbowR: 0.35, elbowL: 0.35, openL: 0.4, openR: 0.4, lift: Math.abs(k) * 0.02, nod: -0.12 }); }
  else if (p.phone) Object.assign(o, { hold: 'phone', armR: 0.82, elbowR: 1.45, openR: 0.12, inR: 0.32, nod: 0.1 });
  return o;
}

/** Some people as a normal group, for the Live map and for pictures: people is [{ look, pose, x, z, h, scale }]. */
export function figureGroup(people, { detail = 1, material } = {}) {
  const group = new THREE.Group(), f = createFigures(group, { max: people.length, detail, material }), q = new THREE.Quaternion(), m = new THREE.Matrix4();
  group.userData.update = () => { f.begin(); for (const p of people) { if (p.hidden) continue; q.setFromAxisAngle(V(0, 1, 0), p.h ?? 0); m.compose(V(p.x ?? 0, p.y ?? 0, p.z ?? 0), q, V(1, 1, 1).multiplyScalar(p.scale ?? 1)); f.add(p.look, p.pose ?? {}, m); } f.end(); };
  group.userData.figures = f; group.userData.update();
  return group;
}
