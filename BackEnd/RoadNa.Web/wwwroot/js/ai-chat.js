"use strict";

// RoadNa AI: the staff members' floating assistant (never shown to residents; the server refuses them too).
// The question goes to POST /ai/ask, which asks the Python AI service. The service answers from the city's own
// documents, filtered by the signed-in person's city and role on the server. Nothing is answered in the browser.
(() => {
  const role = document.querySelector('meta[name="roadna-role"]')?.content;
  const csrf = document.querySelector('meta[name="roadna-csrf"]')?.content;
  if (!role || role === "resident" || !csrf) return;

  const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const SUGGEST = ["How does a report move through RoadNa?", "How are priorities decided?", "What is the volunteer policy?"];

  // ---------- The roundabout launcher ----------
  const LAUNCH = `<svg class="ai-orb__svg" viewBox="0 0 72 72" aria-hidden="true" focusable="false">
      <circle class="ai-orb__halo" cx="36" cy="36" r="34"/>
      <circle cx="36" cy="36" r="31" fill="#3f454c"/>
      <circle class="ai-orb__lane" cx="36" cy="36" r="25" fill="none" stroke="#f3eedb" stroke-width="2" stroke-dasharray="5 6"/>
      <circle cx="36" cy="36" r="19" fill="#00626a"/>
      <circle cx="36" cy="36" r="19" fill="none" stroke="#ffffff" stroke-width="2" opacity=".9"/>
      <path class="ai-orb__spark" d="M36 26c.9 4.4 3 6.6 7.4 7.5-4.4.9-6.5 3-7.4 7.5-.9-4.5-3.1-6.6-7.5-7.5 4.4-.9 6.6-3.1 7.5-7.5z" fill="#ffffff"/>
      <circle class="ai-orb__spark2" cx="44.5" cy="27.5" r="1.8" fill="#f2a33a"/>
      <g class="ai-orb__car"><rect x="33" y="2.5" width="9" height="5.5" rx="2" fill="#f2a33a"/><rect x="38.4" y="3.4" width="2.2" height="3.7" rx=".6" fill="#7a4a07"/></g>
    </svg>
    <svg class="ai-orb__x" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 6l12 12M18 6L6 18" stroke="currentColor" stroke-width="2.6" stroke-linecap="round"/></svg>`;

  const root = document.createElement("div");
  root.className = "ai-chat";
  root.innerHTML = `
    <button class="ai-orb" type="button" aria-expanded="false" aria-controls="ai-panel"><span class="sr-only">Ask RoadNa AI</span>${LAUNCH}</button>
    <span class="ai-hint" aria-hidden="true">Ask RoadNa AI</span>
    <section class="ai-panel" id="ai-panel" role="dialog" aria-labelledby="ai-panel-title" hidden>
      <header class="ai-panel__head">
        <span class="ai-panel__mark" aria-hidden="true">${LAUNCH.split("<svg class=\"ai-orb__x\"")[0].replace("ai-orb__svg", "ai-orb__svg ai-orb__svg--mini")}</span>
        <div><h2 id="ai-panel-title">RoadNa AI</h2><p>Answers from your city's own rules and policies</p></div>
        <button class="ai-panel__close" type="button" aria-label="Close RoadNa AI"><svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" focusable="false"><path d="M6 6l12 12M18 6L6 18" stroke="currentColor" stroke-width="2.4" stroke-linecap="round"/></svg></button>
        <span class="ai-panel__road" aria-hidden="true"><i></i></span>
      </header>
      <div class="ai-log" id="ai-log" role="log" aria-live="polite" aria-relevant="additions"></div>
      <div class="ai-chips" id="ai-chips"></div>
      <form class="ai-form" id="ai-form">
        <label class="sr-only" for="ai-q">Ask about rules, priorities or policies</label>
        <input id="ai-q" type="text" autocomplete="off" placeholder="Ask about rules, priorities or policies" maxlength="200">
        <button type="submit" class="ai-send" aria-label="Send"><svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false"><path d="M3.4 20.4l17.4-7.5c.8-.3.8-1.5 0-1.8L3.4 3.6c-.7-.3-1.4.2-1.4.9V9c0 .5.4.9.9 1l12.1 2-12.1 2c-.5.1-.9.5-.9 1v4.5c0 .7.7 1.2 1.4.9z" fill="currentColor"/></svg></button>
      </form>
    </section>`;
  document.body.append(root);

  const orb = root.querySelector(".ai-orb"), panel = root.querySelector(".ai-panel"), log = root.querySelector("#ai-log");
  const chipsBox = root.querySelector("#ai-chips"), form = root.querySelector("#ai-form"), input = root.querySelector("#ai-q");
  const applyVars = (el) => el.querySelectorAll("[data-w], [data-i]").forEach((n) => { if (n.dataset.w) n.style.setProperty("--w", `${n.dataset.w}%`); if (n.dataset.i) n.style.setProperty("--i", n.dataset.i); });

  const setChips = (list) => {
    chipsBox.innerHTML = (list || []).map((c) => `<button type="button" class="ai-chip">${esc(c)}</button>`).join("");
    chipsBox.querySelectorAll(".ai-chip").forEach((b, i) => b.style.setProperty("--i", i));
  };
  const bubble = (who, html) => {
    const el = document.createElement("div");
    el.className = `ai-msg ai-msg--${who}`;
    el.innerHTML = html;
    log.append(el);
    log.scrollTop = log.scrollHeight;
    return el;
  };
  // Words appear one after another, like the answer is being written
  const stream = (el, text) => new Promise((done) => {
    const words = text.split(" ");
    if (reduce) { el.textContent = text; done(); return; }
    el.textContent = "";
    let i = 0;
    const tick = () => {
      const w = document.createElement("span");
      w.className = "ai-word";
      w.textContent = (i ? " " : "") + words[i];
      el.append(w);
      log.scrollTop = log.scrollHeight;
      i += 1;
      if (i < words.length) window.setTimeout(tick, 26 + Math.random() * 30); else done();
    };
    tick();
  });
  let busy = false;
  const ask = async (q) => {
    q = q.trim();
    if (!q || busy) return;
    busy = true;
    setChips([]);
    bubble("me", esc(q));
    const thinking = bubble("ai", '<span class="ai-think" aria-label="Thinking"><span class="ai-think__road"><i></i></span><span>Looking it up</span></span>');
    let text = "";
    try {
      const response = await fetch("/ai/ask", { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/x-www-form-urlencoded", RequestVerificationToken: csrf }, body: new URLSearchParams({ question: q }) });
      const result = await response.json();
      text = result.ok ? result.text : result.error || "The assistant could not answer.";
    } catch {
      text = "We could not reach the server. Please try again.";
    }
    thinking.innerHTML = '<p class="ai-text"></p>';
    await stream(thinking.querySelector(".ai-text"), text);
    log.scrollTop = log.scrollHeight;
    setChips(SUGGEST.filter((s) => s.toLowerCase() !== q.toLowerCase()).slice(0, 3));
    busy = false;
  };

  let greeted = false;
  const open = (question) => {
    if (panel.hidden) {
      panel.hidden = false;
      root.classList.add("is-open");
      orb.setAttribute("aria-expanded", "true");
      root.querySelector(".ai-hint").classList.remove("is-shown");
    }
    if (!greeted) {
      greeted = true;
      const hello = bubble("ai", '<p class="ai-text"></p>');
      stream(hello.querySelector(".ai-text"), "Hello. I answer from your city's own rules and policies. What would you like to know?")
        .then(() => { if (!question) setChips(SUGGEST.slice(0, 4)); });
    }
    if (question) window.setTimeout(() => ask(question), greeted && !reduce ? 450 : 0);
    window.setTimeout(() => input.focus({ preventScroll: true }), reduce ? 0 : 380);
  };
  const close = () => {
    if (panel.hidden) return;
    root.classList.remove("is-open");
    root.classList.add("is-closing");
    orb.setAttribute("aria-expanded", "false");
    window.setTimeout(() => { panel.hidden = true; root.classList.remove("is-closing"); }, reduce ? 0 : 320);
    orb.focus({ preventScroll: true });
  };
  orb.addEventListener("click", () => (panel.hidden ? open() : close()));
  root.querySelector(".ai-panel__close").addEventListener("click", close);
  document.addEventListener("keydown", (e) => { if (e.key === "Escape" && !panel.hidden) close(); });
  chipsBox.addEventListener("click", (e) => { const b = e.target.closest(".ai-chip"); if (b) ask(b.textContent); });
  form.addEventListener("submit", (e) => { e.preventDefault(); const q = input.value; input.value = ""; ask(q); });

  // Once per page, the label slides out to say what the roundabout is
  if (!reduce) {
    const hint = root.querySelector(".ai-hint");
    window.setTimeout(() => { if (panel.hidden) hint.classList.add("is-shown"); }, 1400);
    window.setTimeout(() => hint.classList.remove("is-shown"), 5200);
  }
  window.RoadNaAI = { open, ask: (q) => open(q) };
})();
