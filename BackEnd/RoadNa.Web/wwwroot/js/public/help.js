"use strict";

// Help: the search keeps only the questions that contain every word, and a link such as #privacy opens its answer.
(() => {
  const answers = document.getElementById("answers");
  const items = [...answers.querySelectorAll("details")];
  const search = document.getElementById("help-search");
  const opened = new Set(items.filter((d) => d.open));
  const words = (text) => text.toLowerCase().replace(/[^\p{L}\p{N}]+/gu, " ").trim().split(" ").filter(Boolean);
  const texts = new Map(items.map((d) => [d, ` ${words(d.textContent).join(" ")}`]));

  search.addEventListener("input", () => {
    const wanted = words(search.value).map((w) => (w.length > 3 ? w.replace(/s$/, "") : w));
    const found = items.filter((d) => wanted.every((w) => texts.get(d).includes(` ${w}`)));
    items.forEach((d) => { d.hidden = !found.includes(d); d.open = wanted.length ? found.length <= 3 && found.includes(d) : opened.has(d); });
    answers.querySelectorAll("section").forEach((s) => { s.hidden = !s.querySelector("details:not([hidden])"); });
    document.getElementById("help-none").hidden = found.length > 0;
    document.getElementById("help-count").textContent = wanted.length ? `${found.length} ${found.length === 1 ? "question" : "questions"} found` : "";
  });

  const openTarget = () => {
    const target = document.getElementById(location.hash.slice(1));
    if (!target?.closest(".hp-grid")) return;
    if (search.value) { search.value = ""; search.dispatchEvent(new Event("input")); }
    const box = target.matches("details") ? target : answers.contains(target) ? target.querySelector("details") : null;
    if (box) box.open = true;
    const focus = box?.querySelector("summary") ?? target;
    if (!box) target.tabIndex = -1;
    target.scrollIntoView();
    focus.focus({ preventScroll: true });
  };
  addEventListener("hashchange", openTarget);
  openTarget();
})();
