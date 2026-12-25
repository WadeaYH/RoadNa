import * as THREE from './three.js';
import { clamp, lerp, ease, easeOutBack } from './kit.js';
import { buildWorld } from './world.js';
import { createTraffic } from './vehicles.js';
import { createPeople } from './people.js';
import { createFx, createGlows } from './fx.js';
import { createIssues } from './issues.js';
import { createRig } from './camera.js';
import { createLand } from './land.js';

// The shared CityWorld engine. Pages add their own story or simulation through hooks.
export async function createEngine(canvas, opts = {}) {
  const small = Math.min(window.innerWidth, window.innerHeight) < 620 || /Android|iPhone|iPad|Mobi/i.test(navigator.userAgent);
  const quality = opts.quality ?? (small ? 'low' : 'high');
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true, powerPreference: 'high-performance', preserveDrawingBuffer: !!opts.preserve });
  renderer.setClearColor(0x000000, 0);
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.NeutralToneMapping;
  renderer.toneMappingExposure = 1.02;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  let maxRatio = quality === 'low' ? 1.5 : 2;
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, maxRatio));

  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(30, 1, 0.5, 300);

  // Image-based light from a soft gradient sky keeps materials gentle and warm.
  const pmrem = new THREE.PMREMGenerator(renderer);
  const envTex = pmrem.fromScene(envScene(), 0.04).texture;
  scene.environment = envTex;
  scene.environmentIntensity = 0.75;
  pmrem.dispose();

  const hemi = new THREE.HemisphereLight('#fff7ea', '#b8c9b0', 1.0);
  const sun = new THREE.DirectionalLight('#fff0d8', 2.7);
  sun.position.set(-26, 52, 30);
  sun.castShadow = true;
  const sm = quality === 'low' ? 1024 : 3072;
  sun.shadow.mapSize.set(sm, sm);
  sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.035;
  const fill = new THREE.DirectionalLight('#dfe8ff', 0.4);
  fill.position.set(34, 18, -24);
  scene.add(hemi, sun, sun.target, fill);
  scene.fog = new THREE.Fog('#e3eee8', 100, 300);

  const world = await buildWorld(scene, opts);
  const land = createLand(world.root, world.mats, { small: quality === 'low' });
  if (opts.storyLanes) for (const id of opts.storyLanes) { const l = world.net.byId.get(id); if (l) l.reserved = true; }
  const traffic = createTraffic(world, { ...opts, quality });
  const people = createPeople(world, { count: opts.people ?? (quality === 'low' ? 16 : 28), detail: opts.detail });
  const fx = createFx(world.root);
  const glows = createGlows(world.root, world.lamps);
  const issues = createIssues(world, traffic, people, fx);
  const obstacles = world.places.map((p) => ({ x0: p.box[0], z0: p.box[1], x1: p.box[2], z1: p.box[3], top: p.top + 0.2 }));
  const rig = createRig(camera, { ...opts.camera, obstacles, bounds: world.bounds });

  // --- Daylight -----------------------------------------------------------------------------
  const SKY = {
    day: { sun: '#fff0d8', sunI: 2.5, sky: '#f6f7f4', ground: '#b4bfae', hemiI: 0.86, env: 0.66, top: '#f6f4ec', bottom: '#e3eee8' },
    dusk: { sun: '#ff9d4d', sunI: 4.4, sky: '#e2c6da', ground: '#ad917c', hemiI: 0.86, env: 0.46, top: '#f6d3b0', bottom: '#eec3b4' },
    night: { sun: '#8fb0f0', sunI: 0.42, sky: '#3a5596', ground: '#1b2b38', hemiI: 0.68, env: 0.08, top: '#172235', bottom: '#2a3b50' },
  };
  const ca = new THREE.Color(), cb = new THREE.Color(), cc = new THREE.Color();
  const mix3 = (key, n, w) => { ca.set(SKY.day[key]).lerp(cc.set(SKY.dusk[key]), w); cb.set(SKY.night[key]); return ca.lerp(cb, n); };
  const daylight = { alt: 40, az: 180, homes: 1, night: 0, warm: 0, lamps: 0 };
  const sunDir = new THREE.Vector3(), MOON = new THREE.Vector3(-0.5, 0.78, 0.38).normalize();
  let skyListener = null;
  // The light of the city for a sun at alt degrees over the horizon and az degrees from north. homes: how many people are awake, 0 to 1.
  function setSun(alt, az, homes = 1) {
    const n = 0.96 * ease(-alt, -2, 10), w = ease(alt, -9, -1) * (1 - ease(alt, 5, 21)) * (1 - n * 0.55);
    Object.assign(daylight, { alt, az, homes, night: n, warm: w, lamps: ease(-alt, -1.5, 3.5) });
    const moon = alt < -4, high = Math.max(alt, 15) * Math.PI / 180, a = az * Math.PI / 180;      // the lowest sun still leaves shadows that can be read
    if (moon) sunDir.copy(MOON); else sunDir.set(Math.sin(a) * Math.cos(high), Math.sin(high), -Math.cos(a) * Math.cos(high));
    sun.color.copy(mix3('sun', n, w));
    sun.intensity = moon ? 0.6 * ease(-alt, 4, 11) : lerp(SKY.day.sunI, SKY.dusk.sunI, w) * ease(alt, -3, 4);
    hemi.color.copy(mix3('sky', n, w)); hemi.groundColor.copy(mix3('ground', n, w)); hemi.intensity = lerp(lerp(SKY.day.hemiI, SKY.dusk.hemiI, w), SKY.night.hemiI, n);
    fill.intensity = 0.4 * (1 - n * 0.6);
    scene.environmentIntensity = lerp(lerp(SKY.day.env, SKY.dusk.env, w), SKY.night.env, n);
    const sky = { top: cssMix('top', n, w), bottom: cssMix('bottom', n, w), night: n, warm: w };
    scene.fog.color.set(sky.bottom);
    skyListener?.(sky);
  }
  // Shadows are drawn for what the camera looks at: sharp when it is near, wide when it is far. The box moves in whole pixels, so edges do not shimmer.
  const sx = new THREE.Vector3(), sy = new THREE.Vector3(), aim = new THREE.Vector3();
  function placeSun() {
    const r = Math.ceil(clamp(rig.cur.dist * 0.5, 16, 84) / 4) * 4, cam = sun.shadow.camera, px = 2 * r / sm;
    if (cam.right !== r) { Object.assign(cam, { left: -r, right: r, top: r, bottom: -r, near: 10, far: 300 }); cam.updateProjectionMatrix(); }
    sx.set(sunDir.z, 0, -sunDir.x).normalize(); sy.crossVectors(sunDir, sx);
    aim.copy(rig.cur.target); aim.y = 0;
    const u = aim.dot(sx), v = aim.dot(sy);
    aim.addScaledVector(sx, Math.round(u / px) * px - u).addScaledVector(sy, Math.round(v / px) * px - v);
    sun.target.position.copy(aim); sun.target.updateMatrixWorld(); sun.position.copy(aim).addScaledVector(sunDir, 140);
    // A little air between the camera and the far hills, more of it around sunrise.
    const mist = daylight.az < 180 ? ease(daylight.alt, -6, 2) * (1 - ease(daylight.alt, 4, 16)) : 0;
    scene.fog.near = rig.cur.dist * lerp(1.15, 0.95, mist) + 12; scene.fog.far = rig.cur.dist * 1.25 + lerp(165, 100, mist);
  }
  // Page backgrounds blend in sRGB so dusk passes through rich blues, not grey.
  const hex = (h) => [1, 3, 5].map((i) => parseInt(h.slice(i, i + 2), 16));
  function cssMix(key, n, w) {
    const a = hex(SKY.day[key]), b = hex(SKY.dusk[key]), c = hex(SKY.night[key]);
    return '#' + a.map((v, i) => Math.round(lerp(lerp(v, b[i], w), c[i], n)).toString(16).padStart(2, '0')).join('');
  }
  // --- Assembly: the city builds itself when it first appears ------------------------------------
  let assembleStart = -1;
  const items = world.assembly;
  function setAssembly(t) {
    for (const it of items) {
      const k = clamp((t - it.delay) / (it.type === 'grow' ? 0.75 : 0.6), 0, 1);
      if (it.type === 'grow') { const e = k <= 0 ? 0.001 : easeOutBack(k); it.object.scale.set(1, Math.max(0.001, e), 1); it.object.visible = k > 0; }
      else { const e = 1 - Math.pow(1 - k, 3); it.object.position.y = (1 - e) * -2.4; it.object.visible = k > 0; }
      it.object.updateMatrix();
    }
    traffic.group.visible = t > 1.6;
  }
  function assemble(instant = false) { if (instant) { assembleStart = -1; setAssembly(99); } else { assembleStart = time; setAssembly(0); } }

  // --- Sizing, quality and picking ----------------------------------------------------------
  let size = { w: 1, h: 1 };
  function resize() {
    const w = canvas.clientWidth || 1, h = canvas.clientHeight || 1;
    size = { w, h };
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, maxRatio));
    renderer.setSize(w, h, false);
    rig.resize(w, h);
    fx.setScale(h * renderer.getPixelRatio(), camera.fov);
  }
  const ray = new THREE.Raycaster(), ndc = new THREE.Vector2(), plane = new THREE.Plane(new THREE.Vector3(0, 1, 0), -0.06), hitPoint = new THREE.Vector3();
  function toNdc(cx, cy) { const r = canvas.getBoundingClientRect(); ndc.set(((cx - r.left) / r.width) * 2 - 1, -((cy - r.top) / r.height) * 2 + 1); ray.setFromCamera(ndc, camera); }
  function pickPlace(cx, cy) { toNdc(cx, cy); const hit = ray.intersectObjects(world.places.map((p) => p.proxy), false)[0]; return hit ? world.places.find((p) => p.proxy === hit.object) : null; }
  function groundPoint(cx, cy) { toNdc(cx, cy); return ray.ray.intersectPlane(plane, hitPoint) ? hitPoint.clone() : null; }
  const pv = new THREE.Vector3();
  function project(v, out = {}) { pv.copy(v).project(camera); out.x = (pv.x * 0.5 + 0.5) * size.w; out.y = (-pv.y * 0.5 + 0.5) * size.h; out.visible = pv.z < 1 && pv.z > -1; return out; }

  // --- Loop ------------------------------------------------------------------------------------
  const before = new Set(), after = new Set();
  let raf = 0, running = false, last = 0, time = 0, frames = 0, slow = 0, visible = true, onscreen = true;
  const api = {
    renderer, scene, camera, rig, world, traffic, people, fx, glows, issues, quality, small,
    simScale: 1, motion: true, frameCap: quality === 'low' ? 45 : 60, frozen: false,
    get time() { return time; }, get size() { return size; }, get frames() { return frames; }, get daylight() { return daylight; },
    onFrame(fn) { before.add(fn); return () => before.delete(fn); },
    afterFrame(fn) { after.add(fn); return () => after.delete(fn); },
    onSky(fn) { skyListener = fn; setSun(daylight.alt, daylight.az, daylight.homes); },
    setSun, assemble, resize, pickPlace, groundPoint, project,
    start() { if (running) return; running = true; last = 0; raf = requestAnimationFrame(frame); },
    stop() { running = false; cancelAnimationFrame(raf); raf = 0; },
    renderOnce() { step(1 / 60); },
    // Advance the world without waiting for animation frames (hidden tabs, tests, snapshots).
    advance(seconds, fps = 30) { const n = Math.max(1, Math.round(seconds * fps)); for (let i = 0; i < n; i++) step(1 / fps, i === n - 1); },
    dispose,
  };
  function step(dt, draw = true) {
    if (api.motion && !api.frozen) time += dt;
    const sdt = api.motion && !api.frozen ? dt * api.simScale : 0;
    for (const fn of before) fn(dt, time, sdt);
    if (assembleStart >= 0) { const t = time - assembleStart; setAssembly(t); if (t > 3.2) assembleStart = -1; }
    world.update(time, dt, { night: daylight.night, lamps: daylight.lamps, homes: daylight.homes, clock: api.clock });
    traffic.update(sdt, time, daylight.lamps);
    people.update(sdt, time);
    issues.update(sdt, time);
    fx.update(api.motion ? dt : 0);
    for (const g of [glows, land.glows]) g.update(time, daylight.lamps, size.h * renderer.getPixelRatio(), camera.fov);
    rig.update(dt, api.motion);
    placeSun();
    fx.setScale(size.h * renderer.getPixelRatio(), camera.fov);
    if (draw) { renderer.render(scene, camera); frames++; }
    for (const fn of after) fn(dt, time);
  }
  function frame(now) {
    if (!running) return;
    raf = requestAnimationFrame(frame);
    if (!visible || !onscreen) { last = 0; return; }
    const interval = 1000 / api.frameCap;
    if (last && now - last < interval - 1.5) return;
    const dt = last ? Math.min(0.05, (now - last) / 1000) : 1 / 60;
    // Adaptive resolution: if frames stay slow, render fewer pixels.
    if (last) { const ms = now - last; slow = ms > 1000 / api.frameCap * 1.55 ? slow + 1 : Math.max(0, slow - 2); if (slow > 90 && maxRatio > 1) { maxRatio = Math.max(1, maxRatio - 0.25); slow = 0; resize(); } }
    last = now;
    step(dt);
  }
  const onVisibility = () => { visible = !document.hidden; last = 0; };
  document.addEventListener('visibilitychange', onVisibility);
  const io = new IntersectionObserver((e) => { onscreen = e[0].isIntersecting; last = 0; }, { threshold: 0 });
  io.observe(canvas);
  const ro = new ResizeObserver(() => resize());
  ro.observe(canvas);
  function dispose() {
    api.stop(); io.disconnect(); ro.disconnect(); document.removeEventListener('visibilitychange', onVisibility);
    issues.dispose(); traffic.dispose(); people.dispose(); fx.dispose(); glows.dispose(); land.dispose(); world.dispose();
    envTex.dispose(); renderer.dispose();
  }
  resize();
  setSun(40, 180);
  return api;
}

function envScene() {
  const s = new THREE.Scene();
  const mat = new THREE.ShaderMaterial({
    side: THREE.BackSide,
    uniforms: { top: { value: new THREE.Color('#fdf7ea') }, mid: { value: new THREE.Color('#e7efe9') }, bottom: { value: new THREE.Color('#9fb39a') } },
    vertexShader: 'varying vec3 vP; void main(){ vP = normalize(position); gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
    fragmentShader: 'uniform vec3 top; uniform vec3 mid; uniform vec3 bottom; varying vec3 vP; void main(){ float h = vP.y; vec3 c = h > 0.0 ? mix(mid, top, pow(h, 0.6)) : mix(mid, bottom, pow(-h, 0.5)); gl_FragColor = vec4(c, 1.0); }',
  });
  s.add(new THREE.Mesh(new THREE.SphereGeometry(50, 32, 16), mat));
  const key = new THREE.Mesh(new THREE.PlaneGeometry(26, 26), new THREE.MeshBasicMaterial({ color: new THREE.Color(3.4, 3.2, 2.9), side: THREE.DoubleSide }));
  key.position.set(-22, 36, 24); key.lookAt(0, 0, 0); s.add(key);
  const rim = new THREE.Mesh(new THREE.PlaneGeometry(30, 12), new THREE.MeshBasicMaterial({ color: new THREE.Color(1.4, 1.6, 1.8), side: THREE.DoubleSide }));
  rim.position.set(30, 14, -26); rim.lookAt(0, 0, 0); s.add(rim);
  return s;
}
