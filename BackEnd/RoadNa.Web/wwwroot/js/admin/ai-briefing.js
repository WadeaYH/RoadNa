"use strict";

// The daily AI card. "Why?" opens the saved record behind a step, and a step that was finished since your last look ticks itself off once.
(() => {
  const card = document.querySelector("[data-ai-card]");
  if (!card) return;

  card.addEventListener("click", (event) => {
    const button = event.target.closest("[data-why]");
    if (!button) return;
    const open = button.getAttribute("aria-expanded") !== "true";
    button.setAttribute("aria-expanded", String(open));
    document.getElementById(button.getAttribute("aria-controls")).hidden = !open;
  });

  // "Refresh": the new analysis is written in the background, so this asks how it goes and then draws the page again.
  const again = card.querySelector("[data-again]");
  if (again) {
    const ADDRESS = "/admin/dashboard/refresh-ai", EVERY = 4000;
    const button = again.querySelector("button"), says = again.querySelector("p"), word = button.querySelector("span");
    let mine = false, ready = false;                     // mine: pressed here, so this page shows the new one by itself
    const look = () => window.setTimeout(async () => {
      if (document.hidden) { look(); return; }
      let now = null;
      try { const reply = await fetch(ADDRESS, { credentials: "same-origin" }); if (reply.ok) now = await reply.json(); } catch { /* the site was away for a moment */ }
      if (!now || now.state === "writing") { look(); return; }
      if (now.state === "ready" && mine && !document.querySelector("dialog[open]")) { window.RoadNa.reload("The analysis is new."); return; }
      ready = now.state === "ready";
      says.textContent = ready ? "The new analysis is ready." : now.text;
      word.textContent = ready ? "Show it" : "Refresh";
      button.hidden = !ready && now.left === 0;
    }, EVERY);

    button.addEventListener("click", async () => {
      if (ready) { location.reload(); return; }
      const reply = await window.RoadNa.post(ADDRESS, {}, { quiet: true });
      if (!reply.ok) { says.textContent = reply.error; return; }
      mine = true;
      button.hidden = true;
      says.textContent = "RoadNa AI is writing a new one. You can go on working.";
      look();
    });
    if (again.dataset.again === "writing") look();
  }

  // This browser remembers which steps of this analysis it already showed as done.
  const key = `roadna-ai-${card.dataset.aiCard}`;
  const title = (step) => step.querySelector("strong").textContent;
  const done = [...card.querySelectorAll(".brief__item.is-done")];
  let seen = [];
  try {
    const last = JSON.parse(localStorage.getItem(key));
    if (last?.written === card.dataset.written) seen = last.done;
    localStorage.setItem(key, JSON.stringify({ written: card.dataset.written, done: done.map(title) }));
  } catch { /* without storage every done step counts as new */ }

  const fresh = done.filter((step) => !seen.includes(title(step)));
  if (fresh.length === 0) return;
  fresh.forEach((step) => step.classList.add("is-new"));
  const bar = card.querySelector(".brief__progress");
  const today = [...(bar?.nextElementSibling.querySelectorAll(".is-done") ?? [])];
  const before = today.filter((step) => !fresh.includes(step)).length;
  if (before < today.length) {
    bar.style.setProperty("--from", before / today.length);
    bar.classList.add("is-new");
  }
  const watch = new IntersectionObserver((entries) => { if (entries.some((e) => e.isIntersecting)) { card.classList.add("is-seen"); watch.disconnect(); } }, { threshold: .4 });
  watch.observe(bar ?? card);
})();
