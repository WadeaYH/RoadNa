/* RoadNa JO: the small road R while the next page opens. It shows only after half a second. After 8 seconds it says what is
   happening; a link can be tried again, a sent form cannot (sending it twice could save it twice). */
(() => {
  "use strict";
  const box = document.getElementById("page-loader");
  if (!box) return;
  const text = box.querySelector("[data-loader-text]"), slow = box.querySelector("[data-loader-slow]");
  const why = box.querySelector("[data-loader-why]"), retry = box.querySelector("[data-loader-retry]");
  let timers = [], target = null;

  function stop() { timers.forEach(clearTimeout); timers = []; box.hidden = true; slow.hidden = true; }
  function start(label, url) {
    stop();
    target = url;
    timers.push(setTimeout(() => { text.textContent = label; box.hidden = false; }, 500));
    timers.push(setTimeout(() => {
      why.textContent = url ? "This is taking longer than usual. Your connection may be slow." : "This is taking longer than usual. Please wait, it is still being sent.";
      retry.hidden = !url;
      slow.hidden = false;
    }, 8000));
  }

  // On window, after every page script: a click or a form that a script handled itself is not a page change.
  addEventListener("click", (e) => {
    const a = e.target.closest?.("a[href]");
    if (!a || e.defaultPrevented || e.button || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
    if ((a.target && a.target !== "_self") || a.hasAttribute("download") || a.origin !== location.origin) return;
    if (a.hash && a.pathname === location.pathname && a.search === location.search) return;
    start("Opening the page", a.href);
  });
  addEventListener("submit", (e) => {
    if (e.defaultPrevented || e.target.method === "dialog" || (e.target.target && e.target.target !== "_self")) return;
    start("Sending", null);
  });
  retry.addEventListener("click", () => { const url = target; stop(); if (url) { start("Opening the page", url); location.assign(url); } });
  addEventListener("pageshow", stop);   // the Back button brought this page back
  addEventListener("pagehide", stop);
})();
