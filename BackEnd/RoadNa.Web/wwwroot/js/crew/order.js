"use strict";

// Today and My tasks: says in one quiet line when the order of the jobs changed while the page is open. It never moves a job by itself:
// the new order comes when the crew presses Show, or with the next page. It reads this same page again, so there is no other address.
(() => {
  const here = document.querySelector("[data-crew-order]");
  if (!here) return;
  const EVERY = 60000, SOON = 1500;
  const read = (text) => text.split(" ").filter(Boolean).map((part) => { const [id, why, due] = part.split(":"); return { id, why, due }; });
  const shown = read(here.dataset.crewOrder);
  let said = "", asking = false, timer = 0;

  const box = document.createElement("div");
  box.className = "order-news";
  box.hidden = true;
  box.innerHTML = '<p class="order-news__text" role="status"></p><button type="button" class="btn btn--secondary">Show</button>';
  box.querySelector("button").addEventListener("click", () => window.location.reload());
  document.body.append(box);

  // What happened, in the words of the crew. Null when the list still stands as it is drawn.
  const what = (now) => {
    const old = new Map(shown.map((job) => [job.id, job]));
    const ids = new Set(now.map((job) => job.id));
    const fresh = now.filter((job) => !old.has(job.id));
    const turned = (why) => now.some((job) => job.why === why && old.has(job.id) && old.get(job.id).why !== why);
    if (fresh.some((job) => job.why === "emergency") || turned("emergency")) return "a new emergency";
    if (fresh.some((job) => job.why === "sentback") || turned("sentback")) return "a job was sent back";
    if (fresh.length) return fresh.length === 1 ? "a new job" : `${fresh.length} new jobs`;
    if (shown.some((job) => !ids.has(job.id))) return "a job left the list";
    if (now.every((job, i) => job.id === shown[i].id)) return null;
    if (now.some((job) => job.due !== old.get(job.id).due)) return "a deadline changed";
    if (turned("late")) return "a job is late now";
    if (turned("soon")) return "a job has under 3 h left";
    return "the crew started or ended a job";
  };

  const look = async () => {
    if (asking || document.hidden) return;
    asking = true;
    try {
      const reply = await fetch(window.location.pathname, { credentials: "same-origin", cache: "no-store" });
      if (reply.ok && !reply.redirected) {
        const next = new DOMParser().parseFromString(await reply.text(), "text/html").querySelector("[data-crew-order]");
        const news = what(next ? read(next.dataset.crewOrder) : []);
        const text = news ? `The order changed: ${news}` : "";
        if (text !== said) {
          said = text;
          box.hidden = !text;
          box.querySelector("p").textContent = text;
        }
      }
    } catch { /* no signal: the next look has it */ }
    asking = false;
  };

  setInterval(look, EVERY);
  document.addEventListener("visibilitychange", () => { if (!document.hidden) look(); });
  // A new job, a check or more time also rings the bell: then it is not a minute's wait.
  document.querySelectorAll("[data-bell]").forEach((bell) => new MutationObserver(() => { clearTimeout(timer); timer = setTimeout(look, SOON); })
    .observe(bell, { attributes: true, attributeFilter: ["data-bell"] }));
})();
