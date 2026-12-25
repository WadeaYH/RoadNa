"use strict";

// RoadNa AI: the staff members' floating assistant (never shown to residents; the server refuses them too).
// The question goes to POST /ai/ask, which asks the Python AI service. The service answers from the city's own
// documents, filtered by the signed-in person's city and role on the server. Nothing is answered in the browser.
// Look (css/ai-chat.css): the RoadNa R is the button. A car drives along it while an answer is looked up; it never moves by itself;
// behaviour: what people expect from any chat assistant (starters, follow-ups, sources, copy, retry, new chat).
(() => {
  const role = document.querySelector('meta[name="roadna-role"]')?.content;
  const csrf = document.querySelector('meta[name="roadna-csrf"]')?.content;
  if (!role || role === "resident" || !csrf) return;

  const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const MAX = 500;
  // On a phone or tablet the chat opens from a button in the top bar, not from the floating one: it must never lie over the work.
  const opener = document.querySelector("[data-ai-open]");
  const crew = role.startsWith("team_");
  // Starter questions: [question, what it is about]. Crews do not get the volunteer policy, so they are not offered it.
  const STARTERS = crew ? [
    ["What do we need before we start work?", "Arriving, photos and the start"],
    ["Who checks our work when it is finished?", "What happens after you send it"],
    ["How fast must a critical job be fixed?", "Response times in your city"],
  ] : [
    ["How does a report move through RoadNa?", "From the resident's photo to the closed job"],
    ["How are priorities decided?", "Critical, high, medium and low"],
    ["What is the volunteer policy?", "Who can help and how offers are handled"],
  ];
  const FOLLOW = crew ? ["What happens when a job is sent back?", "When is a job overdue?", "What if we cannot finish a job?", "Who checks our work when it is finished?"] : ["When is a job overdue?", "Who approves finished work?", "How are priorities decided?", "What is the volunteer policy?", "How does a report move through RoadNa?"];

  // ---------- The RoadNa R: launcher, header and thinking sign ----------
  const ROAD = "M15 55V18Q15 9 24 9H36A13.5 13.5 0 0 1 36 36H27Q23 36 25.5 39L40 55";
  const LOGO = `<svg viewBox="1 0 54 64" aria-hidden="true" focusable="false"><g fill="none" stroke-linecap="round" stroke-linejoin="round"><path d="${ROAD}" stroke="currentColor" stroke-width="12"/><path class="rai-r__lane" d="${ROAD}"/></g>
    <g class="rai-r__car"><rect x="-7.5" y="-4.7" width="15" height="9.4" rx="3.4" fill="#0b1718"/><rect x=".8" y="-3.2" width="3.2" height="6.4" rx="1.2" fill="#ffc95c"/><circle cx="6.3" cy="-2.7" r="1.1" fill="#fff"/><circle cx="6.3" cy="2.7" r="1.1" fill="#fff"/></g></svg>`;

  // A few small line icons, all on the same 24px grid
  const icon = (d) => `<svg class="rai-icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false">${d}</svg>`;
  const ICON = {
    x: icon('<path d="M7 7l10 10M17 7 7 17"/>'),
    down: icon('<path d="M6 9.5l6 6 6-6"/>'),
    fresh: icon('<path d="M12 5v14M5 12h14"/>'),
    wide: icon('<path d="M14 5h5v5M19 5l-6 6M10 19H5v-5M5 19l6-6"/>'),
    send: icon('<path d="M12 19V6M6.5 11.5 12 6l5.5 5.5"/>'),
    copy: icon('<rect x="9" y="9" width="10.5" height="10.5" rx="2.5"/><path d="M15 9V6.500A2 2 0 0 0 13 4.500H6.500a2 2 0 0 0-2 2V13a2 2 0 0 0 2 2H9"/>'),
    check: icon('<path d="M5 12.500l4.500 4.500L19 7.500"/>'),
    retry: icon('<path d="M4.500 12a7.500 7.500 0 1 0 2.200-5.300M4.500 4v4.500H9"/>'),
    doc: icon('<path d="M7 3.500h7l4 4V20.500H7zM13.500 3.500V8H18M9.500 12.500h5M9.500 16h5"/>'),
    arrow: icon('<path d="M5 12h14M13 6l6 6-6 6"/>'),
  };

  const root = document.createElement("div");
  root.className = "ai-chat";
  root.innerHTML = `
    <div class="ai-dim" aria-hidden="true"></div>
    <button class="ai-orb" type="button" aria-expanded="false" aria-controls="ai-panel"><span class="sr-only">Ask RoadNa AI</span><span class="rai-r">${LOGO}</span><span class="ai-orb__new" hidden>1<span class="sr-only"> new answer</span></span></button>
    <span class="ai-hint" aria-hidden="true">Ask RoadNa AI</span>
    <section class="ai-panel" id="ai-panel" role="dialog" aria-labelledby="ai-panel-title" hidden>
      <header class="rai-head">
        <span class="rai-r" aria-hidden="true">${LOGO}</span>
        <div class="rai-head__text">
          <h2 id="ai-panel-title">RoadNa AI</h2>
          <p class="rai-state"></p>
        </div>
        <button class="rai-icon-btn" type="button" data-act="fresh" aria-label="Start a new chat" title="New chat">${ICON.fresh}</button>
        <button class="rai-icon-btn" type="button" data-act="wide" aria-pressed="false" aria-label="Wide chat" title="Make the chat wider">${ICON.wide}</button>
        <button class="rai-icon-btn" type="button" data-act="close" aria-label="Close the chat" title="Close">${ICON.x}</button>
      </header>
      <div class="rai-stage">
        <div class="rai-log" id="ai-log" role="log" aria-live="polite" aria-relevant="additions"></div>
        <button class="rai-jump" type="button" aria-label="Jump to the latest message" hidden>${ICON.down}</button>
      </div>
      <div class="rai-chips" id="ai-chips"></div>
      <form class="rai-form" id="ai-form">
        <label class="sr-only" for="ai-q">Ask about rules, priorities or policies</label>
        <div class="rai-box">
          <textarea id="ai-q" rows="1" dir="auto" maxlength="${MAX}" placeholder="${crew ? "Ask in English or Arabic" : "Ask about rules, priorities or policies"}" autocomplete="off"></textarea>
          <button type="submit" class="rai-send" aria-label="Send" disabled>${ICON.send}</button>
        </div>
        <p class="rai-note"><span>${crew ? "It gives advice. You make the decision." : "AI can make mistakes. Check important details with your supervisor."}</span><span class="rai-count" aria-live="polite"></span></p>
      </form>
    </section>`;
  document.body.append(root);

  const orb = root.querySelector(".ai-orb"), panel = root.querySelector(".ai-panel"), log = root.querySelector("#ai-log");
  const chipsBox = root.querySelector("#ai-chips"), form = root.querySelector("#ai-form"), input = root.querySelector("#ai-q");
  if (opener) {
    opener.innerHTML = `<span class="rai-r">${LOGO}</span><span class="ai-orb__new" hidden>1<span class="sr-only"> new answer</span></span>`;
    opener.setAttribute("aria-controls", "ai-panel");
    opener.setAttribute("aria-expanded", "false");
  }
  // A page with its own button (the top bar of a crew or staff screen) uses it up to 1023 px; on a computer the chat has its usual round button,
  // bottom right, like every other page.
  const computer = window.matchMedia("(min-width: 1024px)");
  const inBar = () => root.classList.contains("ai-chat--bar");
  const place = () => {
    root.classList.toggle("ai-chat--bar", Boolean(opener) && !computer.matches);
    document.documentElement.classList.toggle("has-ai-dock", !inBar()); // the page keeps room at its bottom for the button
  };
  place();
  const launchers = opener ? [opener, orb] : [orb];
  const launcher = () => (inBar() ? opener : orb);
  const answered = (yes) => launchers.forEach((l) => { l.querySelector(".ai-orb__new").hidden = !yes; });
  const state = root.querySelector(".rai-state");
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
        <span class="rai-r" aria-hidden="true">${LOGO}</span>
        <h3>How can I help today?</h3>
        <p>I answer from your city's own rules: response times, priorities, how a report moves, ${crew ? "and who does what" : "budgets and the volunteer policy"}.</p>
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
    row.innerHTML = `<div class="rai-bubble" dir="auto">${esc(text)}</div>`;
    log.append(row);
    toBottom(true);
    return row;
  };
  const addAi = () => {
    const row = document.createElement("div");
    row.className = "rai-row rai-row--ai is-thinking";
    row.innerHTML = `<div class="rai-body"><span class="rai-r rai-av" aria-hidden="true">${LOGO}</span><div class="rai-bubble" dir="auto"><span role="status">Looking it up in your documents</span></div></div>`;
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
  // One line under the name says what is going on; the launcher shows it too while the chat is closed
  const showState = () => {
    const offline = !navigator.onLine;
    root.classList.toggle("is-offline", offline);
    root.classList.toggle("is-busy", busy);
    state.textContent = offline ? "No connection" : busy ? "Looking it up" : opener?.dataset.aiFor ? `For ${opener.dataset.aiFor}` : "City rules and policies";
  };
  window.addEventListener("online", showState);
  window.addEventListener("offline", showState);
  showState();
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
    showState();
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
    showState();
    update();
    if (panel.hidden || root.classList.contains("is-closing")) answered(true);   // answered after the chat was closed
    else input.focus({ preventScroll: true });
  };

  // ---------- Open and close ----------
  let opened = false;
  // A chat opened from a top bar fills the screen up to 1279 px, so the page behind it is out of reach; on wide screens it stands beside the page.
  const behind = document.querySelector(".crew, .app-shell"), beside = window.matchMedia("(min-width: 1280px)");
  const open = (question) => {
    if (panel.hidden) {
      panel.hidden = false;
      root.classList.add("is-open");
      launchers.forEach((l) => l.setAttribute("aria-expanded", "true"));
      if (inBar() && !beside.matches && behind) behind.inert = true;
      answered(false);
    }
    if (!opened) { opened = true; welcome(); }
    if (question) window.setTimeout(() => ask(question), reduce ? 0 : 300);
    window.setTimeout(() => input.focus({ preventScroll: true }), reduce ? 0 : 320);
  };
  const close = () => {
    if (panel.hidden) return;
    root.classList.remove("is-open");
    root.classList.add("is-closing");
    launchers.forEach((l) => l.setAttribute("aria-expanded", "false"));
    if (opener && behind) behind.inert = false;
    window.setTimeout(() => { panel.hidden = true; root.classList.remove("is-closing"); }, reduce ? 0 : 200);
    launcher().focus({ preventScroll: true });
  };
  // The window crossed 1024 px: an open chat closes, and the button changes places
  computer.addEventListener("change", () => { close(); place(); });

  launchers.forEach((l) => l.addEventListener("click", () => (panel.hidden ? open() : close())));
  root.querySelector('[data-act="close"]').addEventListener("click", close);
  root.querySelector('[data-act="wide"]').addEventListener("click", (e) => { e.currentTarget.setAttribute("aria-pressed", String(root.classList.toggle("is-wide"))); });
  root.querySelector('[data-act="fresh"]').addEventListener("click", () => { if (busy) return; welcome(); input.value = ""; grow(); update(); input.focus({ preventScroll: true }); });
  document.addEventListener("keydown", (e) => { if (e.key === "Escape" && !panel.hidden) close(); });
  log.addEventListener("click", (e) => { const b = e.target.closest(".rai-starter"); if (b) ask(b.dataset.q); });
  chipsBox.addEventListener("click", (e) => { const b = e.target.closest(".rai-chip"); if (b) ask(b.textContent); });
  input.addEventListener("input", () => { grow(); update(); });
  // Enter sends, Shift+Enter makes a new line
  input.addEventListener("keydown", (e) => { if (e.key === "Enter" && !e.shiftKey && !e.isComposing) { e.preventDefault(); form.requestSubmit(); } });
  form.addEventListener("submit", (e) => { e.preventDefault(); const q = input.value; input.value = ""; grow(); update(); ask(q); });

  window.RoadNaAI = { open, ask: (q) => open(q) };
})();
