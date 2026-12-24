/* RoadNa JO: the splash, once per browser. Loaded in <head> without defer, so it is there from the first paint.
   The page keeps loading underneath. It leaves after 2.3 seconds, or at once on a tap or a key. With reduced motion
   the finished logo shows for a moment and moves on (css/base.css turns the drawing off). */
(() => {
  "use strict";
  const KEY = "roadna-splash", root = document.documentElement;
  try {
    if (localStorage.getItem(KEY)) return;
    localStorage.setItem(KEY, "seen");
  } catch { return; }   // storage is blocked: showing it on every page would be worse than never
  root.classList.add("is-splash");
  let done = false;
  const leave = () => {
    if (done) return;
    done = true;
    root.classList.add("is-splash-out");
    dispatchEvent(new Event("roadna:splash-gone"));   // the home page film waits for it
    setTimeout(() => root.classList.remove("is-splash", "is-splash-out"), 380);
  };
  setTimeout(leave, matchMedia("(prefers-reduced-motion: reduce)").matches ? 900 : 2300);
  addEventListener("pointerdown", leave, { once: true });
  addEventListener("keydown", leave, { once: true });
})();
