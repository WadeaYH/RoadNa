"use strict";

// The open line to the server (/live): new messages, "read by" and the bell come without loading the page again.
// The server only says that something is new. The page then asks for it at its usual address, with the usual check.
// Without the line nothing is missing: an open job looks every 20 seconds (js/job-talk.js) and the bell is right on the next page.
(() => {
  const role = document.querySelector('meta[name="roadna-role"]')?.content;
  if (!role) return;
  const OFFICE = ["reviewer", "supervisor", "manager", "admin"].includes(role);   // they keep the line in a hidden tab
  const REST = 60000, LONGEST = 120000;
  const talks = new Map();   // job number -> looks for its new messages; ends when they are drawn, and marked read if they were seen
  const pause = (ms) => new Promise((done) => { setTimeout(done, ms); });

  // --- The bell ---
  const bells = [...document.querySelectorAll("[data-bell]")];
  let count = Number(bells[0]?.dataset.bell || 0);
  const voice = document.createElement("div");
  voice.className = "sr-only";
  voice.setAttribute("role", "status");
  document.body.append(voice);
  const title = () => {
    const name = document.title.replace(/^\(\d+\) /, "");
    document.title = count ? `(${count}) ${name}` : name;
  };
  const draw = (now) => {
    if (!bells.length || now === count) return;
    const first = count === 0, more = now > count, many = now === 1 ? "" : "s";
    count = now;
    for (const bell of bells) {
      bell.dataset.bell = now;
      bell.title = now ? `${now} unread notification${many}` : "Notifications";
      bell.setAttribute("aria-label", bell.title);
      const dot = bell.querySelector(".menu-bell__dot, .icon-btn__dot");
      dot.hidden = !now;
      dot.classList.toggle("is-in", first && now > 0);
    }
    title();
    voice.textContent = more ? `${now} new notification${many}` : "";
  };
  if (bells.length) title();

  // Several pieces of news while one answer is on its way make one more question, not many.
  let asking = false, again = false;
  const ask = async () => {
    if (!bells.length) return;
    if (asking) { again = true; return; }
    asking = true;
    do {
      again = false;
      try {
        const reply = await fetch("/live/count", { credentials: "same-origin", cache: "no-store" });
        if (reply.ok && !reply.redirected) draw((await reply.json()).count);
      } catch { /* no signal: the next look or the next page has it */ }
    } while (again);
    asking = false;
  };

  const heard = async ({ jobs = [], bell = false }) => {
    const here = jobs.filter((job) => talks.has(job));
    await Promise.all(here.map((job) => talks.get(job)()));   // first the open job: a message that is read there does not light the bell
    if (!bell) return;
    if (jobs.length && !here.length) await pause(1500);       // it may be read right now in another tab
    ask();
  };
  const lookAtAll = () => { talks.forEach((look) => look()); ask(); };

  // --- The line ---
  let line = null, up = false, over = false, resting = false, tries = 0, openedAt = 0, timer = 0, restTimer = 0, loading = null;
  const library = () => loading ??= new Promise((done, failed) => {
    if (window.signalR) { done(); return; }
    const script = document.createElement("script");
    script.src = "/lib/signalr/signalr.min.js";
    script.onload = done;
    script.onerror = () => { loading = null; script.remove(); failed(new Error("no script")); };
    document.head.append(script);
  });

  // Longer and longer waits, plus a random part, so that not everybody comes back in the same second.
  const later = () => {
    if (over || resting) return;
    const wait = Math.min(LONGEST, 2000 * 2 ** tries);
    tries += 1;
    clearTimeout(timer);
    timer = setTimeout(start, wait / 2 + Math.random() * wait);
  };
  const lost = (mine) => {
    if (line !== mine) return;
    if (up && Date.now() - openedAt > REST) tries = 0;
    line = null;
    up = false;
    later();
  };
  const end = () => {
    clearTimeout(timer);
    const mine = line;
    line = null;
    up = false;
    mine?.hub?.stop().catch(() => {});
  };
  const start = async () => {
    clearTimeout(timer);
    if (over || resting || line) return;
    const mine = line = { hub: null };
    try {
      await library();
      if (line !== mine) return;
      const hub = mine.hub = new window.signalR.HubConnectionBuilder().withUrl("/live").configureLogging(window.signalR.LogLevel.None).build();
      hub.serverTimeoutInMilliseconds = 25000;   // the server says something every 10 seconds
      hub.on("news", heard);
      hub.onclose(() => lost(mine));
      await hub.start();
      if (line !== mine) return;
    } catch (error) {
      if (/\b401\b/.test(String(error))) over = true;   // signed out: this page stops asking
      lost(mine);
      return;
    }
    up = true;
    openedAt = Date.now();
    lookAtAll();   // once, for what came while there was no line
  };

  document.addEventListener("visibilitychange", () => {
    clearTimeout(restTimer);
    if (document.hidden) {
      if (!OFFICE) restTimer = setTimeout(() => { resting = true; end(); }, REST);
      return;
    }
    resting = false;
    if (line) { ask(); return; }
    tries = 0;
    start();
  });
  window.addEventListener("online", () => { tries = 0; if (!line) start(); });
  window.addEventListener("offline", () => { end(); later(); });
  window.addEventListener("pagehide", end);   // a page with an open line cannot be kept for the back button
  window.addEventListener("pageshow", (event) => { if (event.persisted) start(); });

  window.RoadNaLive = {
    get up() { return up; },
    job(number, look) { talks.set(number, look); },
    ask,
  };
  if (document.readyState === "complete") start(); else window.addEventListener("load", () => start(), { once: true });
})();
