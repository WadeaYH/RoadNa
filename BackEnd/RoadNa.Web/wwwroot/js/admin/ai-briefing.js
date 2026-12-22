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
