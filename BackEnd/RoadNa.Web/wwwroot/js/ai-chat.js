"use strict";

// RoadNa AI: the staff members' assistant (never shown to residents; the server refuses them too).
// Two shapes of one thing: the small window on every staff screen, and the full page (/admin/ai, /team/ai: an element with id "ai-page").
// Chats are saved on the server under /ai/chats, for this person only. A question is saved first and answered in the background,
// so this script only asks "is it there yet?". The person can leave the page: the answer is saved anyway.
// This tab remembers the open window, the open chat and the text that is not sent yet, so they are still there on the next page.
// Look (css/ai-chat.css): the RoadNa R is the button. A car drives along it while an answer is looked up; it never moves by itself.
(() => {
  const meta = (name) => document.querySelector(`meta[name="${name}"]`)?.content;
  const role = meta("roadna-role"), who = meta("roadna-user");
  if (!role || role === "resident" || !meta("roadna-csrf")) return;

  const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const esc = (s) => String(s ?? "").replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const MAX = 500, UNDO_MS = 8000;
  const page = document.getElementById("ai-page"), full = Boolean(page);
  const crew = role.startsWith("team_");
  const PAGE = crew ? "/team/ai" : "/admin/ai";
  // On a phone or tablet the chat opens from a button in the top bar, not from the floating one: it must never lie over the work.
  const opener = full ? null : document.querySelector("[data-ai-open]");
  // Starter questions: [question, what it is about]. What is true now comes from the live records of the city, the rules from its documents.
  // Every role is offered only what it may ask (Services/LiveRecords/LiveLists.cs decides); crews do not get the volunteer policy.
  const NOW = "From the live records";
  const manager = ["manager", "admin"].includes(role), reviewer = role === "reviewer";
  const STARTERS = crew ? [
    ["Which job is next for our crew?", NOW],
    ["When do we work this week?", "The shift plan of your crew"],
    ["What do we need before we start work?", "Arriving, photos and the start"],
  ] : [
    reviewer ? ["How many reports wait for a review?", NOW] : ["How many jobs are late now?", NOW],
    role === "supervisor" ? ["Which jobs wait for my check?", NOW] : ["Which crews are free now?", NOW],
    ["How are priorities decided?", "Critical, high, medium and low"],
  ];
  // Questions about what this person asks and opens most (/ai/chats/starters answers with names of subjects)
  const ABOUT = crew ? {
    late: ["Which of our jobs are late?", NOW],
    check: ["Which of our jobs wait for a check?", NOW],
    fixed: ["How many jobs did we hand in today?", NOW],
  } : {
    late: reviewer ? ["How fast must a critical job be fixed?", "Response times in your city"] : ["How many jobs are late now?", NOW],
    check: reviewer ? ["What happens when work is sent back?", "And who hears about it the second time"] : ["Which jobs wait for a check?", NOW],
    review: ["How many reports wait for a review?", NOW],
    crews: ["Which crews are free now?", NOW],
    fixed: ["How many reports were closed today?", NOW],
    areas: manager ? ["Which area has the most reports?", NOW] : ["Can I see the reports of another city?", "What stays inside each city"],
    offers: manager ? ["Which volunteer offers wait for an answer?", NOW] : ["How do we answer an offer to help?", "Accepting it, or declining it with a reason"],
    ...(manager ? { votes: ["Which votes wait for a decision?", NOW], money: ["How much of the budget is left?", NOW] } : {}),
  };
  const FOLLOW = crew ? ["Which of our jobs are late?", "What happens when a job is sent back?", "What if we cannot finish a job?", "Who checks our work when it is finished?"]
    : reviewer ? ["Which reports wait for a crew?", "Which crews are free now?", "How are priorities decided?", "What are the volunteer rules?"]
    : manager ? ["Which jobs are close to the deadline?", "What waits for my decision?", "How much of the budget is left?", "Who works today?", "Who approves finished work?"]
    : ["Which jobs are close to the deadline?", "Which crews are free now?", "Who works today?", "When is a job overdue?"];

  // ---------- What this tab remembers ----------
  const KEY = "roadna-ai";
  const remembered = (() => { try { const s = JSON.parse(sessionStorage.getItem(KEY)); return s?.who === who ? s : {}; } catch { return {}; } })();

  // ---------- The RoadNa R: launcher, header and thinking sign ----------
  const ROAD = "M15 55V18Q15 9 24 9H36A13.5 13.5 0 0 1 36 36H27Q23 36 25.5 39L40 55";
  const LOGO = `<svg viewBox="1 0 54 64" aria-hidden="true" focusable="false"><g fill="none" stroke-linecap="round" stroke-linejoin="round"><path d="${ROAD}" stroke="currentColor" stroke-width="12"/><path class="rai-r__lane" d="${ROAD}"/></g>
    <g class="rai-r__car"><rect x="-7.5" y="-4.7" width="15" height="9.4" rx="3.4" fill="#0b1718"/><rect x=".8" y="-3.2" width="3.2" height="6.4" rx="1.2" fill="#ffc95c"/><circle cx="6.3" cy="-2.7" r="1.1" fill="#fff"/><circle cx="6.3" cy="2.7" r="1.1" fill="#fff"/></g></svg>`;

  // A few small line icons, all on the same 24px grid; the others come from the icons every page has (Views/Shared/_Icons.cshtml)
  const icon = (d) => `<svg class="rai-icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false">${d}</svg>`;
  const shared = (id) => `<svg class="rai-shared" aria-hidden="true" focusable="false"><use href="#i-${id}"/></svg>`;
  const ICON = {
    x: icon('<path d="M7 7l10 10M17 7 7 17"/>'),
    down: icon('<path d="M6 9.5l6 6 6-6"/>'),
    fresh: icon('<path d="M12 5v14M5 12h14"/>'),
    wide: icon('<path d="M14 5h5v5M19 5l-6 6M10 19H5v-5M5 19l6-6"/>'),
    send: icon('<path d="M12 19V6M6.5 11.5 12 6l5.5 5.5"/>'),
    stop: icon('<rect x="7" y="7" width="10" height="10" rx="2" fill="currentColor"/>'),
    copy: icon('<rect x="9" y="9" width="10.5" height="10.5" rx="2.5"/><path d="M15 9V6.500A2 2 0 0 0 13 4.500H6.500a2 2 0 0 0-2 2V13a2 2 0 0 0 2 2H9"/>'),
    check: icon('<path d="M5 12.500l4.500 4.500L19 7.500"/>'),
    retry: icon('<path d="M4.500 12a7.500 7.500 0 1 0 2.200-5.300M4.500 4v4.500H9"/>'),
    doc: icon('<path d="M7 3.500h7l4 4V20.500H7zM13.500 3.500V8H18M9.500 12.500h5M9.500 16h5"/>'),
    live: icon('<circle cx="12" cy="12" r="8.500"/><path d="M12 7.500V12l3 2"/>'),
    arrow: icon('<path d="M5 12h14M13 6l6 6-6 6"/>'),
    chats: shared("history"), back: shared("arrow-back"), find: shared("search"), edit: shared("edit"), bin: shared("delete"),
  };

  // ---------- The parts, the same in the window and on the page ----------
  const LIST = `
      <div class="rai-list">
        <label class="rai-find">${ICON.find}<span class="sr-only">Search your chats</span><input type="search" maxlength="80" placeholder="Search your chats" autocomplete="off" dir="auto"></label>
        <div class="rai-rows" tabindex="-1"></div>
        <div class="rai-undo" role="status"></div>
        <p class="rai-private"><span>Only you can see your chats.</span><button type="button" class="rai-link" data-act="clear" hidden>Delete all</button></p>
      </div>`;
  const TALK = `
      <div class="rai-talk">
        <div class="rai-stage">
          <div class="rai-log" id="ai-log" role="log" aria-live="polite" aria-relevant="additions"></div>
          <button class="rai-jump" type="button" aria-label="Jump to the latest message" hidden>${ICON.down}</button>
        </div>
        <div class="rai-chips" id="ai-chips"></div>
      </div>
      <form class="rai-form" id="ai-form">
        <p class="rai-error" role="alert" hidden></p>
        <label class="sr-only" for="ai-q">Your question for RoadNa AI</label>
        <div class="rai-box">
          <textarea id="ai-q" rows="1" dir="auto" maxlength="${MAX}" placeholder="Ask in English or Arabic" autocomplete="off"></textarea>
          <button type="submit" class="rai-send" aria-label="Send" disabled>${ICON.send}</button>
        </div>
        <p class="rai-note"><span>AI can make mistakes. Open the source when it matters.</span><span class="rai-count" aria-live="polite"></span></p>
      </form>`;
  const listButton = `<button class="rai-icon-btn" type="button" data-act="list" aria-label="Your chats" title="Your chats">${ICON.chats}</button>`;
  const freshButton = `<button class="rai-icon-btn" type="button" data-act="fresh" aria-label="New chat" title="New chat">${ICON.fresh}</button>`;

  const root = full ? page : document.createElement("div");
  root.classList.add("ai-chat");
  if (full) {
    root.classList.add("ai-chat--page");
    root.innerHTML = `
      <aside class="rai-side" aria-label="Your chats">
        <div class="rai-side__top"><button class="btn btn--primary" type="button" data-act="fresh">${ICON.fresh}New chat</button><button class="rai-icon-btn" type="button" data-act="list" aria-label="Back to the chat" title="Back to the chat">${ICON.back}</button></div>${LIST}
      </aside>
      <section class="rai-main" aria-label="Chat">
        <header class="rai-title">${listButton}<h1 dir="auto">New chat</h1>${freshButton}</header>${TALK}
      </section>`;
  } else {
    root.innerHTML = `
    <div class="ai-dim" aria-hidden="true"></div>
    <button class="ai-orb" type="button" aria-expanded="false" aria-controls="ai-panel"><span class="sr-only">Ask RoadNa AI</span><span class="rai-r">${LOGO}</span><span class="ai-orb__new" hidden>1<span class="sr-only"> new answer</span></span></button>
    <span class="ai-hint" aria-hidden="true">Ask RoadNa AI</span>
    <section class="ai-panel" id="ai-panel" role="dialog" aria-labelledby="ai-panel-title" hidden>
      <header class="rai-head">
        <span class="rai-r" aria-hidden="true">${LOGO}</span>
        <div class="rai-head__text">
          <h2 id="ai-panel-title">RoadNa AI</h2>
          <p class="rai-state" dir="auto"></p>
        </div>
        ${listButton}${freshButton}
        <a class="rai-icon-btn" data-act="wide" href="${PAGE}" aria-label="Open this chat on its own page" title="Open on its own page">${ICON.wide}</a>
        <button class="rai-icon-btn" type="button" data-act="close" aria-label="Close the chat" title="Close">${ICON.x}</button>
      </header>${LIST}${TALK}
    </section>`;
    document.body.append(root);
  }

  const $ = (s) => root.querySelector(s);
  const orb = $(".ai-orb"), panel = $(".ai-panel"), log = $("#ai-log"), chipsBox = $("#ai-chips"), form = $("#ai-form"), input = $("#ai-q");
  const state = $(".rai-state"), sendBtn = $(".rai-send"), jump = $(".rai-jump"), count = $(".rai-count"), errorLine = $(".rai-error");
  const rowsBox = $(".rai-rows"), findBox = $(".rai-find input"), undoBox = $(".rai-undo"), clearBtn = $('[data-act="clear"]');
  const fail = "We could not reach the server. Check your connection and try again.";
  const post = (url, data) => window.RoadNa.post(url, data, { quiet: true });
  const get = async (url) => {
    try { return await (await fetch(url, { credentials: "same-origin", headers: { Accept: "application/json" } })).json(); }
    catch { return { ok: false, error: fail }; }
  };

  // ---------- The open chat ----------
  // A message: { id, question, state: writing | done | stopped | failed, answer, sources: [{ number, title, live }], card }
  // card: what stands under a live answer (Services/LiveRecords/LiveCard.cs). Answers from before the cards have none and look as they did.
  let chat = { id: null, title: "", messages: [] };
  let writing = remembered.writing ?? null;    // { chatId, messageId }: the one answer that is on its way
  let sending = false, drawn = "";             // drawn: what the log shows, so the same chat is not drawn twice
  const busy = () => sending || (writing !== null && writing.chatId === chat.id);

  // ---------- Scrolling: follow new text unless the person scrolled up to read ----------
  let follow = true;
  // An answer with a card can be higher than the window. Then its question stands at the top, so the first sentence is always seen.
  const toBottom = (force) => {
    if (!force && !follow) return;
    const asked = log.lastElementChild?.querySelector(".rai-card") ? [...log.querySelectorAll(".rai-row--me")].at(-1) : null;
    const top = asked ? asked.getBoundingClientRect().top - log.getBoundingClientRect().top + log.scrollTop - 12 : Infinity;
    log.scrollTop = Math.min(top, log.scrollHeight - log.clientHeight);
  };
  log.addEventListener("scroll", () => { follow = log.scrollHeight - log.scrollTop - log.clientHeight < 60; jump.hidden = follow || seesLast(); }, { passive: true });
  // With the last question in view its answer is right below it: no button over the text of the card.
  const seesLast = () => {
    const box = log.getBoundingClientRect(), last = [...log.querySelectorAll(".rai-row--me")].at(-1)?.getBoundingClientRect();
    return Boolean(last) && last.bottom > box.top && last.top < box.bottom;
  };
  jump.addEventListener("click", () => { follow = true; jump.hidden = true; log.scrollTo({ top: log.scrollHeight, behavior: reduce ? "auto" : "smooth" }); });

  // **bold**, headings, line breaks and [1] are all the answers and documents use
  const rich = (text) => esc(text).replace(/\*\*(.+?)\*\*/g, "<b>$1</b>").replace(/^#+\s*(.+)$/gm, "<b>$1</b>").replace(/^\s*[-*]\s+/gm, "• ").replace(/\s?\[(\d{1,2})\]/g, '<sup class="rai-cite">$1</sup>');

  // ---------- The card under a live answer: rows, money or tiles. The website sends plain words; every one of them is encoded here. ----------
  const FEW = 5;                               // rows before "Show more"
  const inside = (href) => (/^\/(?!\/)/.test(href ?? "") ? href : "");      // only pages of this website
  const tone = (t) => (["late", "soon", "good"].includes(t) ? ` is-${t}` : "");
  const line = (r, i) => {
    const words = `<span class="sq"><svg class="icon ri" width="25" height="25" aria-hidden="true"><use href="#${esc(r.icon)}"/></svg></span><span><b dir="auto">${esc(r.title)}</b><small>${esc(r.small)}</small></span><span class="rai-tag${tone(r.tone)}">${esc(r.tag)}</span>`;
    return `<li${i >= FEW ? " hidden" : ""}>${inside(r.page) ? `<a class="rai-line" href="${esc(r.page)}">${words}</a>` : `<div class="rai-line">${words}</div>`}</li>`;
  };
  const part = (p) => `<li><span dir="auto">${esc(p.name)}</span><b>${esc(p.say)}</b>${p.percent == null ? "" : `<i class="${tone(p.tone).trim()}" aria-hidden="true"><span data-w="${Number(p.percent)}"></span></i>`}</li>`;
  const cardOf = (c) => {
    const rows = c.rows ?? [], more = rows.length - FEW;
    const body = c.shape === "rows" ? `<ul>${rows.map(line).join("")}</ul>${more > 0 ? `<button type="button" class="rai-go rai-all" data-tool="more">${c.arabic ? "اعرض المزيد" : "Show more"} (${more})${ICON.down}</button>` : ""}`
      : c.shape === "money" ? `<div class="rai-sum"><strong>${esc(c.big)} <small>${esc(c.unit)}</small></strong><p>${esc(c.say)}</p></div><ul class="rai-parts">${(c.parts ?? []).map(part).join("")}</ul>`
      : c.shape === "tiles" ? `<ul class="rai-tiles">${(c.tiles ?? []).map((t) => `<li><strong>${Number(t.number)}</strong><span>${esc(t.name)}</span></li>`).join("")}</ul>` : "";
    if (!body) return "";
    return `<div class="rai-card">${body}${c.more ? `<p class="rai-shown">${esc(c.more)}</p>` : ""}${inside(c.page) ? `<a class="rai-go" href="${esc(c.page)}">${esc(c.pageName)}${ICON.arrow}</a>` : ""}</div>`;
  };
  const foot = (m) => `<div class="rai-foot"><button type="button" class="rai-source" data-n="${m.sources.find((s) => s.live)?.number ?? 1}" aria-expanded="false">${ICON.live}${esc(m.card.foot)}</button><button type="button" class="rai-copy" data-tool="copy" aria-label="Copy the answer" title="Copy the answer">${ICON.copy}</button></div>`;
  // The first sentence stands out. A point inside a number or a short name ("2.5", "St. ") does not end it.
  const lead = (text) => {
    const end = text.search(/[.!?؟](?=\s+[\p{Lu}\p{Lo}\d"])(?<!\b(?:St|Dr|Mr|Eng)\.)|[.!?؟]?$|\n/u), cut = text[end] === "\n" ? end : end + 1;
    return `<b>${rich(text.slice(0, cut))}</b>${rich(text.slice(cut))}`;
  };
  // What "Copy" gives: the sentences, the rows with their report numbers, and when it was true
  const plain = (m) => {
    const c = m.card;
    if (!c) return m.answer;
    const rows = c.shape === "rows" ? (c.rows ?? []).map((r) => `- ${r.reference ? `${r.reference}: ` : ""}${[r.title, r.small, r.tag].filter(Boolean).join(c.arabic ? "، " : ", ")}`)
      : c.shape === "money" ? [`${c.big} ${c.unit}. ${c.say}`, ...(c.parts ?? []).map((p) => `- ${p.name}: ${p.say}`)]
      : c.shape === "tiles" ? (c.tiles ?? []).map((t) => `- ${t.name}: ${t.number}`) : [];
    return [m.answer, rows.join("\n"), c.more, m.sources.find((s) => s.live)?.title ?? c.foot].filter(Boolean).join("\n\n");
  };
  const setChips = (list) => { chipsBox.innerHTML = (list || []).map((c) => `<button type="button" class="rai-chip">${esc(c)}</button>`).join(""); };
  const nextQuestions = () => setChips(FOLLOW.filter((s) => !chat.messages.some((m) => m.question.toLowerCase() === s.toLowerCase())).slice(0, 3));

  let subjects = remembered.subjects ?? [], askedSubjects = false;
  const starters = () => [...subjects.map((s) => ABOUT[s]).filter(Boolean).slice(0, 2), ...STARTERS].filter(([q], i, all) => all.findIndex(([other]) => other === q) === i).slice(0, 3)
    .map(([q, about]) => `<button type="button" class="rai-starter" data-q="${esc(q)}"><span class="rai-starter__text"><b>${esc(q)}</b><small>${esc(about)}</small></span>${ICON.arrow}</button>`).join("");
  // Once on each page, and only when somebody looks at an empty chat
  const learnStarters = async () => {
    if (askedSubjects || (!full && !root.classList.contains("is-open"))) return;
    askedSubjects = true;
    const now = await get("/ai/chats/starters");
    if (!now.ok || String(now.subjects) === String(subjects)) return;
    subjects = now.subjects;
    const box = log.querySelector(".rai-starters");
    if (box) box.innerHTML = starters();
    save();
  };
  const welcome = () => {
    log.innerHTML = `
      <div class="rai-welcome">
        <span class="rai-r" aria-hidden="true">${LOGO}</span>
        <${full ? "h2" : "h3"}>How can I help today?</${full ? "h2" : "h3"}>
        <p>Ask me what is true now, ${crew ? "like your next job or your shift" : reviewer ? "like what waits for a review" : "like which jobs are late"}, or what the rules of your city say. I only read: I never change anything.</p>
        <div class="rai-starters">${starters()}</div>
      </div>`;
    setChips([]);
    follow = true;
    jump.hidden = true;
    learnStarters();
  };

  // ---------- Messages ----------
  const addMe = (text) => {
    const row = document.createElement("div");
    row.className = "rai-row rai-row--me";
    row.innerHTML = `<div class="rai-bubble" dir="auto">${esc(text)}</div>`;
    log.append(row);
    return row;
  };
  const addAi = () => {
    const row = document.createElement("div");
    row.className = "rai-row rai-row--ai";
    log.append(row);
    return row;
  };
  // Words appear a few at a time, like the answer is being written
  const stream = (el, text) => new Promise((done) => {
    if (reduce || document.hidden) { el.innerHTML = rich(text); done(); return; }
    const parts = text.split(/(\s+)/);
    el.textContent = "";
    let i = 0;
    const tick = () => {
      const w = document.createElement("span");
      w.innerHTML = rich(parts.slice(i, i + 4).join(""));
      i += 4;
      el.append(w);
      toBottom();
      if (i < parts.length && el.isConnected) window.setTimeout(tick, 24); else { el.innerHTML = rich(text); done(); }
    };
    tick();
  });

  // One answer, in the state it is in. "live" = it just came, so its words appear one after the other.
  const fill = async (row, m, live = false) => {
    const wait = m.state === "writing", done = m.state === "done";
    row.className = `rai-row rai-row--ai${wait ? " is-thinking" : done ? "" : " rai-row--error"}`;
    const card = done ? m.card : null;
    row.innerHTML = `<div class="rai-body"${card ? ` dir="${card.arabic ? "rtl" : "ltr"}"` : ""}><span class="rai-r rai-av" aria-hidden="true">${LOGO}</span><div class="rai-bubble" dir="auto"></div></div>`;
    const bubble = row.querySelector(".rai-bubble");
    if (wait) { bubble.innerHTML = '<span role="status">Looking it up</span>'; return; }
    if (done && live) await stream(bubble, m.answer);
    else if (done) bubble.innerHTML = rich(m.answer);
    if (card) {
      if (card.shape !== "none") { bubble.classList.add("is-lead"); bubble.innerHTML = lead(m.answer); }
      row.querySelector(".rai-body").insertAdjacentHTML("beforeend", cardOf(card) + foot(m));
      row.querySelectorAll("[data-w]").forEach((bar) => { bar.style.width = `${Math.min(100, Math.max(0, Number(bar.dataset.w)))}%`; });
      row.message = m;
      return;
    }
    if (!done) bubble.textContent = m.state === "stopped" ? "You stopped this answer." : "RoadNa AI did not answer. It may be off right now.";
    const bar = document.createElement("div");
    bar.className = "rai-meta";
    bar.innerHTML = done
      ? (m.sources.length ? `<ul class="rai-sources" aria-label="Sources">${m.sources.map((s) => `<li><button type="button" class="rai-source" data-n="${s.number}" aria-expanded="false">${s.live ? ICON.live : ICON.doc}<span dir="auto">${s.number}. ${esc(s.title)}</span></button></li>`).join("")}</ul>` : "")
        + `<button type="button" class="rai-tool" data-tool="copy" aria-label="Copy the answer">${ICON.copy}<span>Copy</span></button>`
      : m === chat.messages.at(-1) ? `<button type="button" class="rai-tool" data-tool="again">${ICON.retry}<span>Try again</span></button>` : "";
    row.querySelector(".rai-body").append(bar);
    row.message = m;
  };

  log.addEventListener("click", async (event) => {
    const starter = event.target.closest(".rai-starter");
    if (starter) { ask(starter.dataset.q); return; }
    const button = event.target.closest(".rai-tool, .rai-source, .rai-copy, .rai-all"), m = button?.closest(".rai-row").message;
    if (!m) return;
    if (button.dataset.tool === "again") { ask(m.question, m); return; }
    if (button.dataset.tool === "more") {
      const first = button.parentElement.querySelector("li[hidden]");
      button.parentElement.querySelectorAll("li[hidden]").forEach((li) => { li.hidden = false; });
      button.remove();
      first.tabIndex = -1;                     // the keyboard goes on where the button was
      (first.querySelector("a") ?? first).focus({ preventScroll: true });
      return;
    }
    if (button.dataset.tool === "copy") {
      const small = button.classList.contains("rai-copy"), say = (icon, text) => { button.innerHTML = small ? `${icon}<span class="sr-only" role="status">${text}</span>` : `${icon}<span>${text}</span>`; };
      try {
        await navigator.clipboard.writeText(plain(m));
        say(ICON.check, "Copied");
        window.setTimeout(() => { button.innerHTML = small ? ICON.copy : `${ICON.copy}<span>Copy</span>`; }, 1800);
      } catch { say(ICON.copy, "Press Ctrl+C"); if (small) window.RoadNa.toast("Your browser did not allow copying. Select the text and press Ctrl+C."); }
      return;
    }
    // A source: the part of the document the answer used, right under it. The server checks again if this person may read it.
    const list = button.closest(".rai-sources, .rai-body"), was = button.getAttribute("aria-expanded") === "true";
    list.querySelectorAll('[aria-expanded="true"]').forEach((b) => b.setAttribute("aria-expanded", "false"));
    list.querySelector(".rai-part")?.remove();
    if (was) return;
    button.setAttribute("aria-expanded", "true");
    const part = document.createElement("div");
    part.className = "rai-part";
    part.setAttribute("role", "status");
    part.dir = "auto";
    part.textContent = "Opening it";
    button.parentElement[button.closest(".rai-foot") ? "after" : "append"](part);
    const source = await get(`/ai/chats/source?messageId=${m.id}&number=${button.dataset.n}`);
    part.innerHTML = source.ok ? `${source.section || m.card ? `<strong>${esc(source.section || source.title)}</strong>` : ""}<p>${rich(source.text)}</p>` : `<p>${esc(source.error)}</p>`;
    part.scrollIntoView({ block: "nearest", behavior: reduce ? "auto" : "smooth" });
  });

  // ---------- Drawing the chat ----------
  const showState = () => {
    const offline = !navigator.onLine;
    root.classList.toggle("is-offline", offline);
    root.classList.toggle("is-busy", sending || writing !== null);
    if (full) $(".rai-title h1").textContent = chat.title || "New chat";
    else state.textContent = offline ? "No connection" : root.classList.contains("is-list") ? "Open one, or ask something new" : busy() ? "Looking it up" : chat.title || (opener?.dataset.aiFor ? `For ${opener.dataset.aiFor}` : "Records and rules");
    if (!full) $('[data-act="wide"]').href = chat.id ? `${PAGE}?chat=${chat.id}` : PAGE;
    if (full) history.replaceState(null, "", chat.id ? `${PAGE}?chat=${chat.id}` : PAGE);
    rowsBox.querySelectorAll(".rai-item").forEach((li) => li.classList.toggle("is-here", Number(li.dataset.id) === chat.id));
    const stoppable = !sending && busy();
    sendBtn.innerHTML = stoppable ? ICON.stop : ICON.send;
    sendBtn.setAttribute("aria-label", stoppable ? "Stop writing" : "Send");
    sendBtn.disabled = stoppable ? false : sending || !input.value.trim();
    count.textContent = input.value.length > MAX - 80 ? `${input.value.length} / ${MAX}` : "";
  };
  const showError = (text = "") => { errorLine.textContent = text; errorLine.hidden = !text; };
  const draw = (scroll) => {
    drawn = JSON.stringify(chat.messages);
    if (!chat.messages.length) { welcome(); showState(); return; }
    log.innerHTML = "";
    root.classList.add("is-still");            // a chat that is opened stands there at once; only new messages come in
    for (const m of chat.messages) { addMe(m.question); fill(addAi(), m); }
    if (chat.messages.at(-1).state === "done") nextQuestions(); else setChips([]);
    if (scroll === undefined) { follow = true; toBottom(true); } else log.scrollTop = scroll;
    requestAnimationFrame(() => requestAnimationFrame(() => root.classList.remove("is-still")));
    showState();
  };
  const startNew = (focus = true) => {
    chat = { id: null, title: "", messages: [] };
    showError();
    draw();
    save();
    if (focus) input.focus({ preventScroll: true });
  };

  // Reads the chat again and draws it only when something changed
  const refresh = async () => {
    const id = chat.id, now = await get(`/ai/chats/${id}`);
    if (chat.id !== id) return;
    if (now.gone) { startNew(false); return; }
    if (!now.ok) { if (!chat.messages.length) { log.innerHTML = `<div class="rai-empty"><p>${esc(now.error)}</p><button type="button" class="rai-tool" data-act="reload">${ICON.retry}<span>Try again</span></button></div>`; } return; }
    chat = now.chat;
    const last = chat.messages.at(-1);
    if (JSON.stringify(chat.messages) !== drawn) draw(); else showState();
    if (last?.state === "writing") watch(chat.id, last.id);
    save();
  };
  const openChat = (id) => {
    show("talk");
    showError();
    if (id !== chat.id) {
      chat = { id, title: rows.find((r) => r.id === id)?.title ?? "", messages: [] };
      log.innerHTML = `<div class="rai-wait" role="status"><span class="sr-only">Opening the chat</span><i></i><i></i><i></i></div>`;
      setChips([]);
      drawn = "";
      showState();
    }
    if (id === null) draw(); else refresh();
    if (!coarse.matches) input.focus({ preventScroll: true });
  };
  const coarse = window.matchMedia("(pointer: coarse)");

  // ---------- Asking ----------
  // With "again" the same saved question is asked once more, in its place.
  async function ask(q, again) {
    q = q.trim();
    if (!q || busy()) return;
    if (root.classList.contains("is-list")) { show("talk"); startNew(false); }
    const here = chat;
    sending = true;
    showError();
    setChips([]);
    log.querySelector(".rai-welcome")?.remove();
    const mine = again ? null : addMe(q);
    const row = again ? [...log.querySelectorAll(".rai-row--ai")].find((r) => r.message === again) : addAi();
    fill(row, { state: "writing" });
    toBottom(true);
    showState();
    const asked = await post("/ai/chats/ask", again ? { again: again.id } : { chatId: chat.id, question: q });
    sending = false;
    if (!asked.ok) {
      if (chat !== here) { window.RoadNa.toast(asked.error); return; }
      if (asked.gone) startNew(false); else draw();
      if (!again && !input.value) { input.value = q; grow(); }    // nothing the person wrote is lost
      showError(asked.error);
      showState();
      save();
      return;
    }
    if (chat === here) {
      if (again) again.state = "writing";
      else chat.messages.push({ id: asked.messageId, question: q, state: "writing", answer: null, sources: [] });
      chat.id = asked.chatId;
      chat.title = asked.title;
      row.dataset.id = asked.messageId;
      drawn = JSON.stringify(chat.messages);
    }
    bump(asked.chatId, asked.title);
    watch(asked.chatId, asked.messageId);
  }

  // Asks the server until the answer is there. It also runs while the window is closed or another chat is open.
  let timer;
  function watch(chatId, messageId) {
    if (writing?.messageId === messageId && timer) { showState(); return; }
    writing = { chatId, messageId };
    showState();
    save();
    look();
  }
  async function look() {
    clearTimeout(timer);
    const mine = writing;
    if (!mine) return;
    timer = -1;                                // the question is on its way, so nobody else starts asking
    const now = await get(`/ai/chats/${mine.chatId}`);
    if (writing !== mine) return;
    const m = now.chat?.messages.find((x) => x.id === mine.messageId);
    if (now.ok && m?.state === "writing") { timer = setTimeout(look, 900); return; }
    if (!now.ok && !now.gone) { timer = setTimeout(look, 3000); return; }
    writing = null;
    timer = null;
    if (chat.id === mine.chatId) {
      if (now.gone || !m) { startNew(false); return; }
      const row = [...log.querySelectorAll(".rai-row--ai")].at(now.chat.messages.indexOf(m) - now.chat.messages.length);
      chat = now.chat;
      drawn = JSON.stringify(chat.messages);
      showState();
      save();
      const open = chat;
      await fill(row, m, true);
      if (chat === open && !writing && m.state === "done") nextQuestions();
      toBottom();
    }
    showState();
    if (!full && m && (panel.hidden || root.classList.contains("is-closing"))) answered(true);   // answered after the chat was closed
    save();
  }
  const stop = async () => {
    if (!writing) return;
    const stopped = await post("/ai/chats/stop", { messageId: writing.messageId });
    if (!stopped.ok && !stopped.gone) { showError(stopped.error); return; }
    look();
    input.focus({ preventScroll: true });
  };

  // ---------- The list of chats ----------
  let rows = [], more = false, listState = "loading", asked = 0;
  const byId = (id) => rowsBox.querySelector(`[data-id="${id}"]`);
  const item = (r) => `<li class="rai-item${r.id === chat.id ? " is-here" : ""}" data-id="${r.id}"><button type="button" class="rai-item__open" dir="auto" title="${esc(r.title)}"${r.id === chat.id ? ' aria-current="true"' : ""}>${esc(r.title)}</button><button type="button" class="rai-item__act" data-do="name" aria-label="Rename: ${esc(r.title)}" title="Rename">${ICON.edit}</button><button type="button" class="rai-item__act" data-do="bin" aria-label="Delete: ${esc(r.title)}" title="Delete">${ICON.bin}</button></li>`;
  const drawList = () => {
    const words = findBox.value.trim();
    clearBtn.hidden = !rows.length || Boolean(words);
    if (listState === "loading") rowsBox.innerHTML = `<div class="rai-wait" role="status"><span class="sr-only">Loading your chats</span><i></i><i></i><i></i></div>`;
    else if (listState === "error") rowsBox.innerHTML = `<div class="rai-empty"><p>We could not load your chats.</p><button type="button" class="rai-tool" data-do="reload">${ICON.retry}<span>Try again</span></button></div>`;
    else if (!rows.length) rowsBox.innerHTML = `<div class="rai-empty"><p>${words ? `No chat has "${esc(words)}" in it.` : "No chats yet. Your first question starts one."}</p></div>`;
    else rowsBox.innerHTML = [...new Set(rows.map((r) => r.group))].map((g) => `<section><h3>${g}</h3><ul>${rows.filter((r) => r.group === g).map(item).join("")}</ul></section>`).join("")
      + (more ? '<button type="button" class="rai-tool rai-more" data-do="more">Show older chats</button>' : "");
  };
  const loadList = async (older = false) => {
    const turn = ++asked;
    if (!older && !rows.length) { listState = "loading"; drawList(); }
    const list = await get(`/ai/chats?${new URLSearchParams({ q: findBox.value.trim(), skip: older ? rows.length : 0 })}`);
    if (turn !== asked) return;                // a newer search is already on its way
    if (!list.ok && older) { window.RoadNa.toast(list.error); return; }
    listState = list.ok ? "ready" : "error";
    rows = list.ok ? [...(older ? rows : []), ...list.chats.filter((c) => !older || !rows.some((r) => r.id === c.id))] : [];
    more = Boolean(list.more);
    drawList();
  };
  // The chat that was just used stands on top
  const bump = (id, title) => {
    if (listState !== "ready" || findBox.value.trim()) return;
    rows = [{ id, title, group: "Today" }, ...rows.filter((r) => r.id !== id)];
    drawList();
  };

  let undoTimer;
  const offerUndo = (id, wasOpen) => {
    clearTimeout(undoTimer);
    undoBox.innerHTML = '<div><span>Chat deleted</span><button type="button" class="rai-link">Undo</button></div>';
    const button = undoBox.querySelector("button");
    button.focus({ preventScroll: true });
    button.addEventListener("click", async () => {
      const undone = await post(`/ai/chats/${id}/undo`);
      undoBox.innerHTML = "";
      if (!undone.ok) { window.RoadNa.toast(undone.error); return; }
      await loadList();
      if (wasOpen) openChat(id); else byId(id)?.querySelector("button").focus();
    });
    undoTimer = setTimeout(() => { undoBox.innerHTML = ""; }, UNDO_MS);
  };
  const remove = async (id) => {
    const gone = await post(`/ai/chats/${id}/delete`);
    if (!gone.ok && !gone.gone) { window.RoadNa.toast(gone.error); return; }
    const wasOpen = chat.id === id;
    if (writing?.chatId === id) { writing = null; clearTimeout(timer); timer = null; }
    rows = rows.filter((r) => r.id !== id);
    if (wasOpen) startNew(false);
    drawList();
    if (gone.ok) offerUndo(id, wasOpen);
  };
  const rename = (id) => {
    const li = byId(id), r = rows.find((x) => x.id === id);
    li.innerHTML = `<label class="rai-rename"><span class="sr-only">New name</span><input type="text" maxlength="120" dir="auto"></label>`;
    const box = li.querySelector("input");
    let over = false;
    const end = async (keep) => {
      if (over) return;
      over = true;
      const title = box.value.trim();
      if (keep && title && title !== r.title) {
        const named = await post(`/ai/chats/${id}/rename`, { title });
        if (named.ok) { r.title = named.title; if (chat.id === id) { chat.title = named.title; showState(); save(); } }
        else window.RoadNa.toast(named.error);
      }
      drawList();
    };
    box.value = r.title;
    box.focus();
    box.select();
    box.addEventListener("blur", () => end(true));
    box.addEventListener("keydown", async (e) => {
      if (e.key !== "Enter" && e.key !== "Escape") return;
      e.preventDefault();
      e.stopPropagation();                     // Esc ends the renaming, not the whole window
      await end(e.key === "Enter");
      byId(id)?.querySelector("button").focus();
    });
  };
  rowsBox.addEventListener("click", (event) => {
    const button = event.target.closest("button"), id = Number(button?.closest(".rai-item")?.dataset.id);
    if (!button) return;
    if (button.dataset.do === "reload") loadList();
    else if (button.dataset.do === "more") loadList(true);
    else if (button.dataset.do === "name") rename(id);
    else if (button.dataset.do === "bin") remove(id);
    else if (id) openChat(id);
  });
  let typing;
  findBox.addEventListener("input", () => { clearTimeout(typing); typing = setTimeout(() => loadList(), 250); });
  clearBtn.addEventListener("click", async () => {
    const done = await window.RoadNa.ask({
      title: "Delete all your chats?", text: "Every chat in your list is deleted for good, with its answers. This cannot be undone.", yes: "Delete all", danger: true,
      work: () => post("/ai/chats/delete-all"),
    });
    if (!done) return;
    writing = null;
    clearTimeout(timer);
    timer = null;
    undoBox.innerHTML = "";
    rows = [];
    more = false;
    startNew(false);
    drawList();
    window.RoadNa.toast("Your chats are deleted.");
  });

  // ---------- List or chat: both side by side on a wide full page, one at a time everywhere else ----------
  function show(view) {
    const list = view === "list";
    if (list && !root.classList.contains("is-list")) loadList();
    root.classList.toggle("is-list", list);
    if (!full) {
      $("#ai-panel-title").textContent = list ? "Your chats" : "RoadNa AI";
      const button = $('[data-act="list"]');
      button.innerHTML = list ? ICON.back : ICON.chats;
      button.title = list ? "Back to the chat" : "Your chats";
      button.setAttribute("aria-label", button.title);
    }
    showState();
    save();
  }
  root.addEventListener("click", (event) => {
    const act = event.target.closest("[data-act]")?.dataset.act;
    if (act === "list") show(root.classList.contains("is-list") ? "talk" : "list");
    if (act === "fresh") { show("talk"); startNew(); }
    if (act === "reload") refresh();
    if (act === "close") close();
    if (act === "wide") { root.classList.remove("is-open"); save(); }       // the page shows this chat; the window stays closed after it
  });

  // ---------- The message box ----------
  const grow = () => { input.style.height = "auto"; input.style.height = `${Math.min(input.scrollHeight, 128)}px`; };
  input.addEventListener("input", () => { grow(); showState(); });
  // Enter sends, Shift+Enter makes a new line
  input.addEventListener("keydown", (e) => { if (e.key === "Enter" && !e.shiftKey && !e.isComposing) { e.preventDefault(); if (!busy()) form.requestSubmit(); } });
  sendBtn.addEventListener("click", (e) => { if (!sending && busy()) { e.preventDefault(); stop(); } });
  form.addEventListener("submit", (e) => { e.preventDefault(); if (busy()) return; const q = input.value; input.value = ""; grow(); ask(q); });
  chipsBox.addEventListener("click", (e) => { const b = e.target.closest(".rai-chip"); if (b) ask(b.textContent); });
  window.addEventListener("online", () => { showState(); look(); });
  window.addEventListener("offline", showState);

  // ---------- The window: open and close ----------
  // A page with its own button (the top bar of a crew or staff screen) uses it up to 1023 px; on a computer the chat has its usual round button,
  // bottom right, like every other page.
  const computer = window.matchMedia("(min-width: 1024px)");
  const inBar = () => root.classList.contains("ai-chat--bar");
  const place = () => {
    root.classList.toggle("ai-chat--bar", Boolean(opener) && !computer.matches);
    document.documentElement.classList.toggle("has-ai-dock", !full && !inBar()); // the page keeps room at its bottom for the button
  };
  if (opener) {
    opener.innerHTML = `<span class="rai-r">${LOGO}</span><span class="ai-orb__new" hidden>1<span class="sr-only"> new answer</span></span>`;
    opener.setAttribute("aria-controls", "ai-panel");
    opener.setAttribute("aria-expanded", "false");
  }
  place();
  const launchers = full ? [] : opener ? [opener, orb] : [orb];
  const launcher = () => (inBar() ? opener : orb);
  let news = Boolean(remembered.news);
  function answered(yes) { news = yes; launchers.forEach((l) => { l.querySelector(".ai-orb__new").hidden = !yes; }); }
  // A chat opened from a top bar fills the screen up to 1279 px, so the page behind it is out of reach; on wide screens it stands beside the page.
  const behind = document.querySelector(".crew, .app-shell"), beside = window.matchMedia("(min-width: 1280px)");
  const fillsScreen = () => (inBar() && !beside.matches) || window.matchMedia("(max-width: 560px)").matches;
  const open = (question, quietly = false) => {
    if (full) { if (question) { show("talk"); startNew(false); ask(question); } input.focus({ preventScroll: true }); return; }
    if (panel.hidden) {
      panel.hidden = false;
      root.classList.add("is-open");
      launchers.forEach((l) => l.setAttribute("aria-expanded", "true"));
      if (inBar() && !beside.matches && behind) behind.inert = true;
      answered(false);
      toBottom();
      grow();
      if (chat.id && !writing) refresh();
      if (!chat.messages.length) learnStarters();
      if (root.classList.contains("is-list")) loadList();
      save();
    }
    if (question && busy()) { showError("Wait for this answer, or stop it. Then ask again."); return; }
    if (question) window.setTimeout(() => { show("talk"); startNew(false); ask(question); }, reduce ? 0 : 300);
    if (!quietly) window.setTimeout(() => input.focus({ preventScroll: true }), reduce ? 0 : 320);
  };
  const close = () => {
    if (full || panel.hidden) return;
    root.classList.remove("is-open", "is-restored");
    root.classList.add("is-closing");
    launchers.forEach((l) => l.setAttribute("aria-expanded", "false"));
    if (opener && behind) behind.inert = false;
    window.setTimeout(() => { panel.hidden = true; root.classList.remove("is-closing"); }, reduce ? 0 : 200);
    launcher().focus({ preventScroll: true });
    save();
  };
  launchers.forEach((l) => l.addEventListener("click", () => (panel.hidden ? open() : close())));
  // The window crossed 1024 px: an open chat closes, and the button changes places
  computer.addEventListener("change", () => { close(); place(); });
  document.addEventListener("keydown", (e) => { if (e.key === "Escape" && !full && !panel.hidden && !document.querySelector("dialog[open]")) close(); });

  // ---------- The next page starts where this one stopped ----------
  function save() {
    const s = { who, open: root.classList.contains("is-open"), list: root.classList.contains("is-list"), text: input.value, chat, writing, news, subjects, top: follow ? null : log.scrollTop };
    try { sessionStorage.setItem(KEY, JSON.stringify(s)); }
    catch { try { sessionStorage.setItem(KEY, JSON.stringify({ ...s, chat: { ...chat, messages: [] } })); } catch { /* no storage: the chats are still on the server */ } }
  }
  window.addEventListener("pagehide", save);
  window.addEventListener("pageshow", (e) => { if (e.persisted) location.reload(); });   // "Back" shows the chat as it is now, not as it was

  input.value = remembered.text ?? "";
  if (remembered.chat) chat = remembered.chat;
  const wanted = full ? Number(new URLSearchParams(location.search).get("chat")) || null : null;
  if (wanted && wanted !== chat.id) openChat(wanted);
  else {
    if (chat.id && !chat.messages.length) openChat(chat.id); else draw(remembered.top ?? undefined);
    if (full && chat.id && !writing) refresh();
  }
  if (remembered.list && !full) { root.classList.add("is-list"); show("list"); }
  if (full) loadList();
  if (news) answered(true);
  // A chat that fills the screen does not come back by itself: the person went to another page to see that page.
  if (!full && remembered.open && (!fillsScreen() || performance.getEntriesByType("navigation")[0]?.type === "reload")) { root.classList.add("is-restored"); open(null, true); }
  grow();
  showState();
  look();
  if (remembered.top != null && !wanted) log.scrollTop = remembered.top;

  window.RoadNaAI = { open, ask: (q) => open(q) };
})();
