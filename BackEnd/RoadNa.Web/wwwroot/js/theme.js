/* RoadNa JO: the look (dark, light or glass). Loaded in <head> without defer, so the right look is on <html> before the first paint.
   No saved choice: dark for staff and crews, light for everyone else. A saved choice always wins.
   The [data-theme-toggle] button goes light, dark, glass and light again, and its icon is the look that comes next.
   The [data-look] radio buttons on the profile pick one directly.
   Glass only exists on staff screens (meta roadna-glass); a public page shows dark instead.
   Changing the look floods the screen with bubbles of the new one. */
(() => {
  "use strict";
  const KEY = "roadna-theme", LOOKS = ["dark", "light", "glass"], PAGE = { light: "#e6ecec", dark: "#0b0e0f", glass: "#0d1516" };
  const root = document.documentElement;
  const meta = (name) => document.querySelector(`meta[name="${name}"]`);
  const role = meta("roadna-role")?.content ?? "", glassPage = !!meta("roadna-glass");
  if (!role) { try { sessionStorage.removeItem("roadna-ai"); } catch { /* nothing was kept */ } }   // signed out: this tab forgets the AI chat (ai-chat.js)
  const read = () => { try { return localStorage.getItem(KEY); } catch { return null; } };
  const save = (theme) => { try { localStorage.setItem(KEY, theme); } catch { /* private window: the choice lasts for this page */ } };
  const current = () => root.dataset.theme;
  function resolve(saved) {
    const look = LOOKS.includes(saved) ? saved : role && role !== "resident" ? "dark" : "light";
    return look === "glass" && !glassPage ? "dark" : look;
  }

  const next = (theme) => (theme === "light" ? "dark" : theme === "dark" && glassPage ? "glass" : "light");
  function paint(theme) { root.dataset.theme = theme; root.dataset.themeNext = next(theme); }   // the css picks the button's icon from themeNext

  function apply(theme) {
    paint(theme);
    document.querySelectorAll("[data-theme-toggle]").forEach((b) => {
      b.title = `Switch to the ${next(theme)} look`;
      b.setAttribute("aria-label", `${b.title}. Now: ${theme}`);
    });
    document.querySelectorAll("[data-look]").forEach((r) => { r.checked = r.value === theme; });
    const bar = meta("theme-color");   // the phone's status bar follows the page, except on pages with their own colour
    if (bar && Object.values(PAGE).includes(bar.content)) bar.content = PAGE[theme];
    dispatchEvent(new CustomEvent("roadna:theme", { detail: theme }));
  }

  /* ---------- The transition (same as the NopCommerce store theme) ----------
     Bubbles of the new theme burst out of the switch, grow, merge and flood the screen. The browser keeps a picture of
     the old page underneath (View Transitions) and the new page shows through a clip path that grows frame by frame. */
  const DURATION = 1300, STEPS = 40, BUBBLES = 34;
  const rnd = (a, b) => a + Math.random() * (b - a);
  const ease = (t) => (t <= 0 ? 0 : t >= 1 ? 1 : 1 - Math.pow(1 - t, 3));
  function circle(cx, cy, r) {
    r = Math.max(r, 0.01);
    const n = r.toFixed(1), d = (2 * r).toFixed(1);
    return `M${(cx - r).toFixed(1)} ${cy.toFixed(1)}a${n} ${n} 0 1 0 ${d} 0a${n} ${n} 0 1 0 -${d} 0z`;
  }

  function bubbleFrames(x, y) {
    const w = innerWidth, h = innerHeight, reach = Math.hypot(Math.max(x, w - x), Math.max(y, h - y)) + 40;
    const bubbles = [];
    for (let i = 0; i < BUBBLES; i++) {
      // The first ten cluster close to the switch, the rest end anywhere on the screen.
      const tx = i < 10 ? x + rnd(-260, 260) : rnd(-40, w + 40);
      const ty = i < 10 ? y + rnd(-60, 240) : rnd(-40, h + 40);
      const dist = Math.hypot(tx - x, ty - y);
      bubbles.push({ tx, ty, delay: Math.min(0.55, (dist / reach) * 0.5) + rnd(0, 0.08), length: rnd(0.3, 0.5), size: rnd(24, 70) + dist * rnd(0.06, 0.16) });
    }
    const frames = [];
    for (let f = 0; f <= STEPS; f++) {
      const t = f / STEPS;
      // The blob on the switch wobbles first, then swallows everything at the end.
      const wobble = 1 + 0.12 * Math.sin(t * 18);
      let path = circle(x, y, (18 + 70 * ease(t / 0.4)) * wobble + reach * Math.pow(Math.max(0, (t - 0.45) / 0.55), 2.2));
      for (const b of bubbles) {
        const k = ease((t - b.delay) / b.length), grow = ease((t - b.delay) / (b.length * 1.4));
        path += circle(x + (b.tx - x) * k, y + (b.ty - y) * k, b.size * grow * (1 + 0.08 * Math.sin(t * 22 + b.tx)));
      }
      frames.push({ clipPath: `path('${path}')` });
    }
    return frames;
  }

  let busy = false;
  function floodBubbles(theme, button) {
    const box = button.getBoundingClientRect();
    const frames = bubbleFrames(box.left + box.width / 2, box.top + box.height / 2);
    busy = true;
    const transition = document.startViewTransition(() => apply(theme));
    // A skipped transition (hidden tab) still applies the theme; only the bubbles are left out.
    transition.ready
      .then(() => root.animate(frames, { duration: DURATION, easing: "linear", pseudoElement: "::view-transition-new(root)" }))
      .catch(() => {});
    transition.finished.finally(() => { busy = false; });
  }

  function change(theme, button) {
    save(theme);
    if (!document.startViewTransition || matchMedia("(prefers-reduced-motion: reduce)").matches) apply(theme);
    else floodBubbles(theme, button);
  }

  paint(resolve(read()));
  document.addEventListener("DOMContentLoaded", () => apply(current()));
  document.addEventListener("click", (e) => {
    const button = e.target.closest("[data-theme-toggle]");
    if (button && !busy) change(next(current()), button);
  });
  document.addEventListener("change", (e) => {
    if (!e.target.matches("[data-look]")) return;
    if (busy) { save(e.target.value); apply(e.target.value); } else change(e.target.value, e.target.closest("label"));
  });
  // Another tab changed it, or the Back button brought back an old page.
  addEventListener("storage", (e) => { if (e.key === KEY) apply(resolve(e.newValue)); });
  addEventListener("pageshow", (e) => { if (e.persisted) apply(resolve(read())); });
})();
