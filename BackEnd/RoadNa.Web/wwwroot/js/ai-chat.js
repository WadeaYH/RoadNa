"use strict";

// RoadNa AI: the staff members' floating assistant (never shown to residents; the server refuses them too).
// The question goes to POST /ai/ask, which asks the Python AI service. The service answers from the city's own
// documents, filtered by the signed-in person's city and role on the server. Nothing is answered in the browser.
// Look: the RoadNa roundabout (a car circling it) is the button, the avatar and the "thinking" sign;
// behaviour: what people expect from any chat assistant (starters, follow-ups, sources, copy, retry, new chat).
(() => {
  const role = document.querySelector('meta[name="roadna-role"]')?.content;
  const csrf = document.querySelector('meta[name="roadna-csrf"]')?.content;
  if (!role || role === "resident" || !csrf) return;

  const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const MAX = 500;
  // Starter questions: [question, what it is about]
  const STARTERS = [
    ["How does a report move through RoadNa?", "From the resident's photo to the closed job"],
    ["How are priorities decided?", "Critical, high, medium and low"],
    ["What is the volunteer policy?", "Who can help and how offers are handled"],
  ];
  const FOLLOW = ["When is a job overdue?", "Who approves finished work?", "How are priorities decided?", "What is the volunteer policy?", "How does a report move through RoadNa?"];

  // ---------- The roundabout: launcher, avatar and thinking sign ----------
  const ROUNDABOUT = (cls) => `<svg class="ai-orb__svg ${cls}" viewBox="0 0 72 72" aria-hidden="true" focusable="false">
      <circle class="ai-orb__halo" cx="36" cy="36" r="34"/>
      <circle cx="36" cy="36" r="31" fill="#3f454c"/>
      <circle class="ai-orb__lane" cx="36" cy="36" r="25" fill="none" stroke="#f3eedb" stroke-width="2" stroke-dasharray="5 6"/>
      <circle cx="36" cy="36" r="19" fill="#00626a"/>
      <circle cx="36" cy="36" r="19" fill="none" stroke="#ffffff" stroke-width="2" opacity=".9"/>
      <path class="ai-orb__spark" d="M36 26c.9 4.4 3 6.6 7.4 7.5-4.4.9-6.5 3-7.4 7.5-.9-4.5-3.1-6.6-7.5-7.5 4.4-.9 6.6-3.1 7.5-7.5z" fill="#ffffff"/>
      <circle class="ai-orb__spark2" cx="44.5" cy="27.5" r="1.8" fill="#f2a33a"/>
      <g class="ai-orb__car"><rect x="33" y="2.5" width="9" height="5.5" rx="2" fill="#f2a33a"/><rect x="38.4" y="3.4" width="2.2" height="3.7" rx=".6" fill="#7a4a07"/></g>
    </svg>`;

  // A few small line icons, all on the same 24px grid
  const ICON = {
    x: '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 6l12 12M18 6L6 18" stroke="currentColor" stroke-width="2.4" stroke-linecap="round"/></svg>',
    down: '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 9.5l6 6 6-6" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    fresh: '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M12 5v14M5 12h14" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round"/></svg>',
    send: '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M3.4 20.4l17.4-7.5c.8-.3.8-1.5 0-1.8L3.4 3.6c-.7-.3-1.4.2-1.4.9V9c0 .5.4.9.9 1l12.1 2-12.1 2c-.5.1-.9.5-.9 1v4.5c0 .7.7 1.2 1.4.9z" fill="currentColor"/></svg>',
    copy: '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><rect x="9" y="9" width="11" height="11" rx="2.5" fill="none" stroke="currentColor" stroke-width="2"/><path d="M15 9V6.5A2.5 2.5 0 0 0 12.5 4h-6A2.5 2.5 0 0 0 4 6.5v6A2.5 2.5 0 0 0 6.5 15H9" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"/></svg>',
    check: '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M5 12.5l4.5 4.5L19 7.5" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    retry: '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M4.5 12a7.5 7.5 0 1 0 2.2-5.3M4.5 4v4.5H9" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    doc: '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M7 3.5h7l4 4V19a1.5 1.5 0 0 1-1.5 1.5h-9.5A1.5 1.5 0 0 1 5.5 19V5A1.5 1.5 0 0 1 7 3.5zM13.5 3.5V8h4.5" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round"/></svg>',
    arrow: '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M5 12h14M13 6l6 6-6 6" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></svg>',
  };

  const root = document.createElement("div");
  root.className = "ai-chat";
  root.innerHTML = `
    <button class="ai-orb" type="button" aria-expanded="false" aria-controls="ai-panel"><span class="sr-only">Ask RoadNa AI</span>${ROUNDABOUT("")}<span class="ai-orb__x">${ICON.x}</span></button>
    <span class="ai-hint" aria-hidden="true">Ask RoadNa AI</span>
    <section class="ai-panel" id="ai-panel" role="dialog" aria-labelledby="ai-panel-title" hidden>
      <header class="rai-head">
        <span class="rai-head__mark" aria-hidden="true">${ROUNDABOUT("ai-orb__svg--mini")}</span>
        <div class="rai-head__text">
          <h2 id="ai-panel-title">RoadNa AI</h2>
          <p><span class="rai-live" aria-hidden="true"></span>Online · your city's rules</p>
        </div>
        <button class="rai-icon-btn" type="button" data-act="fresh" aria-label="Start a new chat" title="New chat">${ICON.fresh}</button>
        <button class="rai-icon-btn" type="button" data-act="close" aria-label="Minimise the chat" title="Minimise">${ICON.down}</button>
        <span class="rai-road" aria-hidden="true"><i></i></span>
      </header>
      <div class="rai-stage">
        <div class="rai-log" id="ai-log" role="log" aria-live="polite" aria-relevant="additions"></div>
        <button class="rai-jump" type="button" aria-label="Jump to the latest message" hidden>${ICON.down}</button>
      </div>
      <div class="rai-chips" id="ai-chips"></div>
      <form class="rai-form" id="ai-form">
        <label class="sr-only" for="ai-q">Ask about rules, priorities or policies</label>
        <div class="rai-box">
          <textarea id="ai-q" rows="1" maxlength="${MAX}" placeholder="Ask about rules, priorities or policies" autocomplete="off"></textarea>
          <button type="submit" class="rai-send" aria-label="Send" disabled>${ICON.send}</button>
        </div>
        <p class="rai-note"><span>AI can make mistakes. Check important details with your supervisor.</span><span class="rai-count" aria-live="polite"></span></p>
      </form>
    </section>`;
  document.body.append(root);
  document.documentElement.classList.add("has-ai-dock"); // app.css keeps room at the bottom of the page for the button

  const orb = root.querySelector(".ai-orb"), panel = root.querySelector(".ai-panel"), log = root.querySelector("#ai-log");
  const chipsBox = root.querySelector("#ai-chips"), form = root.querySelector("#ai-form"), input = root.querySelector("#ai-q");
  const sendBtn = root.querySelector(".rai-send"), jump = root.querySelector(".rai-jump"), count = root.querySelector(".rai-count");

  // ---------- Scrolling: follow new text unless the person scrolled up to read ----------
  const nearBottom = () => log.scrollHeight - log.scrollTop - log.clientHeight < 60;
  let follow = true;
  const toBottom = (force) => { if (force || follow) log.scrollTop = log.scrollHeight; };
  log.addEventListener("scroll", () => { follow = nearBottom(); jump.hidden = follow; }, { passive: true });
  jump.addEventListener("click", () => { follow = true; jump.hidden = true; log.scrollTo({ top: log.scrollHeight, behavior: reduce ? "auto" : "smooth" }); });

  // **bold** and line breaks are all the answers use
  const rich = (text) => esc(text).replace(/\*\*(.+?)\*\*/g, "<b>$1</b>");

  const setChips = (list) => {
    chipsBox.innerHTML = (list || []).map((c) => `<button type="button" class="rai-chip">${esc(c)}</button>`).join("");
  };

  // ---------- The first screen of a chat ----------
  const welcome = () => {
    log.innerHTML = `
      <div class="rai-welcome">
        <span class="rai-welcome__mark" aria-hidden="true">${ROUNDABOUT("ai-orb__svg--hero")}</span>
        <h3>How can I help today?</h3>
        <p>I answer from your city's own rules: response times, priorities, how a report moves, budgets and the volunteer policy.</p>
        <div class="rai-starters">${STARTERS.map(([q, about]) => `<button type="button" class="rai-starter" data-q="${esc(q)}"><span class="rai-starter__text"><b>${esc(q)}</b><small>${esc(about)}</small></span>${ICON.arrow}</button>`).join("")}</div>
      </div>`;
    setChips([]);
    follow = true;
    jump.hidden = true;
  };

  // ---------- Messages ----------
  const addMe = (text) => {
    const row = document.createElement("div");
    row.className = "rai-row rai-row--me";
    row.innerHTML = `<div class="rai-bubble">${esc(text)}</div>`;
    log.append(row);
    toBottom(true);
    return row;
  };
  const addAi = () => {
    const row = document.createElement("div");
    row.className = "rai-row rai-row--ai is-thinking";
    row.innerHTML = `<span class="rai-av" aria-hidden="true">${ROUNDABOUT("ai-orb__svg--av")}</span>
      <div class="rai-body"><div class="rai-bubble"><span class="rai-think" role="status"><span class="rai-think__road" aria-hidden="true"><i></i></span><span>Looking it up in your documents</span></span></div></div>`;
    log.append(row);
    toBottom(true);
    return row;
  };

  // The service ends an answer with a "Sources:" line; it is shown as chips under the answer.
  // Numbered sources ("[1] Budget rules, Greater Irbid; [2] ...") are split on ";" only, so a title with a comma stays whole.
  const split = (text) => {
    const m = text.match(/\n*Sources?:\s*([^\n]+)\s*$/i);
    if (!m) return { body: text.trim(), sources: [] };
    const line = m[1].trim();
    const parts = line.startsWith("[") || line.includes(";") ? line.split(/;\s*/) : line.split(/,\s*/);
    return { body: text.slice(0, m.index).trim(), sources: parts.map((s) => s.trim()).filter(Boolean) };
  };

  // Words appear a few at a time, like the answer is being written
  const stream = (el, text) => new Promise((done) => {
    if (reduce) { el.innerHTML = rich(text); done(); return; }
    const parts = text.split(/(\s+)/);
    el.textContent = "";
    let i = 0;
    const tick = () => {
      const chunk = parts.slice(i, i + 4).join("");
      i += 4;
      const w = document.createElement("span");
      w.className = "rai-word";
      w.innerHTML = rich(chunk);
      el.append(w);
      toBottom();
      if (i < parts.length) window.setTimeout(tick, 24); else { el.innerHTML = rich(text); done(); }
    };
    tick();
  });

  const tools = (row, body, sources) => {
    const bar = document.createElement("div");
    bar.className = "rai-meta";
    bar.innerHTML = (sources.length
      ? `<ul class="rai-sources" aria-label="Sources">${sources.map((s) => `<li title="${esc(s)}">${ICON.doc}<span>${esc(s)}</span></li>`).join("")}</ul>` : "")
      + `<button type="button" class="rai-tool" data-tool="copy" aria-label="Copy the answer">${ICON.copy}<span>Copy</span></button>`;
    bar.querySelector('[data-tool="copy"]').addEventListener("click", async (e) => {
      const btn = e.currentTarget;
      try {
        await navigator.clipboard.writeText(body);
        btn.classList.add("is-done");
        btn.innerHTML = `${ICON.check}<span>Copied</span>`;
        window.setTimeout(() => { btn.classList.remove("is-done"); btn.innerHTML = `${ICON.copy}<span>Copy</span>`; }, 1800);
      } catch { btn.querySelector("span").textContent = "Press Ctrl+C"; }
    });
    row.querySelector(".rai-body").append(bar);
  };

  // When the assistant cannot answer, say so plainly and offer to try again
  const failed = (row, mine, message, question) => {
    row.classList.add("rai-row--error");
    const bubble = row.querySelector(".rai-bubble");
    bubble.textContent = message;
    const bar = document.createElement("div");
    bar.className = "rai-meta";
    bar.innerHTML = `<button type="button" class="rai-tool rai-tool--retry">${ICON.retry}<span>Try again</span></button>`;
    bar.querySelector("button").addEventListener("click", () => { row.remove(); mine.remove(); ask(question); });
    row.querySelector(".rai-body").append(bar);
  };

  let busy = false;
  const update = () => {
    const n = input.value.length;
    sendBtn.disabled = busy || !input.value.trim();
    count.textContent = n > MAX - 80 ? `${n} / ${MAX}` : "";
  };
  const grow = () => { input.style.height = "auto"; input.style.height = `${Math.min(input.scrollHeight, 128)}px`; };

  const ask = async (q) => {
    q = q.trim();
    if (!q || busy) return;
    busy = true;
    update();
    log.querySelector(".rai-welcome")?.remove();
    setChips([]);
    const mine = addMe(q);
    const row = addAi();
    let text = "", ok = false;
    try {
      const response = await fetch("/ai/ask", { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/x-www-form-urlencoded", RequestVerificationToken: csrf }, body: new URLSearchParams({ question: q }) });
      const result = await response.json();
      ok = !!result.ok;
      text = ok ? result.text : result.error || "The assistant could not answer this time.";
    } catch {
      text = "We could not reach the server. Check your connection and try again.";
    }
    row.classList.remove("is-thinking");
    if (ok) {
      const { body, sources } = split(text);
      const bubble = row.querySelector(".rai-bubble");
      bubble.textContent = "";
      await stream(bubble, body);
      tools(row, body, sources);
      setChips(FOLLOW.filter((s) => s.toLowerCase() !== q.toLowerCase()).slice(0, 3));
    } else {
      failed(row, mine, text, q);
    }
    toBottom();
    busy = false;
    update();
    input.focus({ preventScroll: true });
  };

  // ---------- Open and close ----------
  let opened = false;
  const open = (question) => {
    if (panel.hidden) {
      panel.hidden = false;
      root.classList.add("is-open");
      orb.setAttribute("aria-expanded", "true");
      root.querySelector(".ai-hint").classList.remove("is-shown");
    }
    if (!opened) { opened = true; welcome(); }
    if (question) window.setTimeout(() => ask(question), reduce ? 0 : 300);
    window.setTimeout(() => input.focus({ preventScroll: true }), reduce ? 0 : 320);
  };
  const close = () => {
    if (panel.hidden) return;
    root.classList.remove("is-open");
    root.classList.add("is-closing");
    orb.setAttribute("aria-expanded", "false");
    window.setTimeout(() => { panel.hidden = true; root.classList.remove("is-closing"); }, reduce ? 0 : 300);
    orb.focus({ preventScroll: true });
  };

  orb.addEventListener("click", () => (panel.hidden ? open() : close()));
  root.querySelector('[data-act="close"]').addEventListener("click", close);
  root.querySelector('[data-act="fresh"]').addEventListener("click", () => { if (busy) return; welcome(); input.value = ""; grow(); update(); input.focus({ preventScroll: true }); });
  document.addEventListener("keydown", (e) => { if (e.key === "Escape" && !panel.hidden) close(); });
  log.addEventListener("click", (e) => { const b = e.target.closest(".rai-starter"); if (b) ask(b.dataset.q); });
  chipsBox.addEventListener("click", (e) => { const b = e.target.closest(".rai-chip"); if (b) ask(b.textContent); });
  input.addEventListener("input", () => { grow(); update(); });
  // Enter sends, Shift+Enter makes a new line
  input.addEventListener("keydown", (e) => { if (e.key === "Enter" && !e.shiftKey && !e.isComposing) { e.preventDefault(); form.requestSubmit(); } });
  form.addEventListener("submit", (e) => { e.preventDefault(); const q = input.value; input.value = ""; grow(); update(); ask(q); });

  // Once per page, the label slides out to say what the roundabout is
  if (!reduce) {
    const hint = root.querySelector(".ai-hint");
    window.setTimeout(() => { if (panel.hidden) hint.classList.add("is-shown"); }, 1400);
    window.setTimeout(() => hint.classList.remove("is-shown"), 5200);
  }
  window.RoadNaAI = { open, ask: (q) => open(q) };
})();
