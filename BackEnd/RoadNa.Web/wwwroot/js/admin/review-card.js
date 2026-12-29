"use strict";

// The RoadNa AI card of the report that is open on the review screen. review-assign.js says which one ("review:open").
// The card is written in the background, so this asks again while it waits. It changes nothing: "Use this" only fills in the form.
(() => {
  const box = document.querySelector("#d-ai[data-card]");
  if (!box) return;
  const part = (name) => box.querySelector(`[data-ai="${name}"]`);
  const select = document.querySelector("#cat-select");
  const urgency = () => document.querySelector('#prio-group [aria-pressed="true"]')?.dataset.prio;
  const WORDS = {
    loading: ["RoadNa AI", ""],
    none: ["RoadNa AI has not looked yet", "It can look at the photos and compare them with the words."],
    waiting: ["RoadNa AI is looking at the photos", "This takes a minute or two. You can go on without it."],
    late: ["RoadNa AI does not answer now", "It tries again by itself every few minutes. You can go on without it."],
    failed: ["RoadNa AI could not look", "Decide with the photos and the words, or ask again later."],
  };
  const EVERY = 4000, SLOWER = 15000, SLOW_AFTER = 30;   // after two minutes it asks less often
  const waits = (state) => state === "waiting" || state === "late";
  let id = null, card = null, asked = 0, timer = 0, asking = null;

  const icon = (name) => {
    const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg"), use = document.createElementNS("http://www.w3.org/2000/svg", "use");
    svg.setAttribute("aria-hidden", "true"); svg.setAttribute("width", "16"); svg.setAttribute("height", "16");
    use.setAttribute("href", `#${name}`); svg.append(use);
    return svg;
  };
  const text = (name, words) => { part(name).textContent = words || ""; part(name).hidden = !words; };

  // The suggestion and the form say the same, or the reviewer can take it over.
  const compare = () => {
    if (!card?.categoryId) return;
    const same = select.value === String(card.categoryId) && urgency() === card.priority;
    part("use").hidden = same || !card.mayAsk;
    part("same").hidden = !same;
  };

  const draw = (state, fresh) => {
    const done = state === "done", [title, words] = done ? [card.advice, card.suggestion] : WORDS[state];
    box.dataset.state = state;
    box.dataset.tone = done ? card.tone : "";
    box.classList.toggle("is-new", Boolean(fresh));
    box.setAttribute("aria-busy", String(waits(state)));
    text("title", title);
    text("say", words);
    part("words").hidden = done;
    part("sure").hidden = !done;
    part("body").hidden = !done;
    part("ask").hidden = !card?.mayAsk || state === "waiting";
    part("ask").textContent = state === "none" ? "Ask RoadNa AI" : state === "late" ? "Try now" : "Ask again";
    text("foot", done ? card.foot : "");
    part("end").hidden = part("ask").hidden && !done;
    if (!done) return;
    part("percent").textContent = `${card.confidence}%`;
    text("shows", card.shows);
    text("why", card.explanation);
    part("facts").replaceChildren(...card.facts.map((fact) => {
      const row = document.createElement("li");
      row.dataset.tone = fact.tone;
      row.append(icon(fact.tone === "good" ? "i-check" : fact.tone === "mind" ? "i-info" : "i-warning"), document.createTextNode(fact.text));
      return row;
    }));
    part("suggests").hidden = !card.categoryId;
    if (!card.categoryId) return;
    part("kind").textContent = card.kind;
    part("urgency").textContent = card.urgency;
    part("urgency").className = `urgency urgency--${card.priority}`;
    // The note "You changed the suggestion" counts with this suggestion too.
    const item = document.querySelector(`.q-item[data-id="${id}"]`);
    if (item) { item.dataset.cardCat = card.categoryId; item.dataset.cardPrio = card.priority; }
    compare();
  };

  const load = async (mine) => {
    window.clearTimeout(timer);
    asking?.abort();
    asking = new AbortController();
    try {
      const reply = await fetch(`/admin/review-assign/ai-card/${mine}`, { credentials: "same-origin", signal: asking.signal });
      if (!reply.ok) throw new Error(String(reply.status));
      const next = await reply.json();
      if (mine !== id) return;
      const waited = waits(card?.state);
      card = next;
      draw(card.state, waited && card.state === "done");
      if (waits(card.state)) again(mine);
    } catch (error) {
      if (error.name === "AbortError" || mine !== id) return;
      if (waits(card?.state)) { again(mine); return; }   // the site was away for a moment
      card = null;
      draw("failed");
      if (!["403", "404"].includes(error.message)) again(mine);   // the site is starting again: the card comes when it is back
    }
  };
  const again = (mine) => {
    asked += 1;
    timer = window.setTimeout(() => { if (mine === id) { if (document.hidden) again(mine); else load(mine); } }, asked > SLOW_AFTER ? SLOWER : EVERY);
  };

  document.addEventListener("review:open", (event) => {
    if (event.detail.id === id) return;
    id = event.detail.id; card = null; asked = 0;
    window.clearTimeout(timer);
    asking?.abort();
    if (!id) return;
    draw("loading");
    load(id);
  });

  part("ask").addEventListener("click", async () => {
    const mine = id;
    part("ask").disabled = true;
    const reply = await window.RoadNa.post(`/admin/review-assign/ai-again/${mine}`, {});
    part("ask").disabled = false;
    if (!reply.ok || mine !== id) return;
    asked = 0;
    card = { state: "waiting" };
    draw("waiting");
    part("title").focus({ preventScroll: true });
    again(mine);
  });
  part("use").addEventListener("click", () => {
    document.dispatchEvent(new CustomEvent("review:use", { detail: { categoryId: String(card.categoryId), priority: card.priority } }));
    compare();
    part("title").focus({ preventScroll: true });
  });
  document.addEventListener("review:form", compare);
})();
