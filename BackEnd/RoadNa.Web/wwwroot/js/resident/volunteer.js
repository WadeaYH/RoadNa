"use strict";

// Volunteer work for residents. The page arrives with its data in #vol-data; every action is a small POST to
// /resident/volunteer/<action>, after which the page asks /resident/volunteer/board for fresh data and draws it again.
const { post, toast, esc, timePick, thingForm, thingWords, thingCheck, checkChip, checkNote, draft } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const icon = (name, size = 24) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${name}"/></svg>`;
let data = JSON.parse($("vol-data").textContent);
let pending = null; // what to do after signing (apply to an ad, send an offer)
const canVolunteer = () => data.signedCurrent && data.available;

async function act(action, values, message, failed) {
  const result = await post(`/resident/volunteer/${action}`, values, { quiet: Boolean(failed) });
  if (!result.ok) { failed?.(result.error || "That did not work. Please try again."); return false; }
  await refresh();
  if (message) toast(message);
  return result;
}
async function refresh() {
  const answer = await fetch("/resident/volunteer/board", { credentials: "same-origin" });
  if (!answer.ok) return;
  data = await answer.json();
  renderAll();
}

// ---------- Your status ----------
function renderStatus() {
  const p = data.policy, open = $("sign-open"), current = data.signedCurrent;
  const say = (title, text, button) => { $("status-title").textContent = title; $("status-text").textContent = text; open.hidden = !button; open.textContent = button; };
  $("vol-status").dataset.state = !data.signedVersion ? "new" : current ? "signed" : "resign";
  if (!p) say("Volunteering is not open yet", `${data.city} has no volunteer rules yet.`, "");
  else if (!data.signedVersion) say("Sign once, then join any ad", "Volunteer work is always free. You never pay, and you are never paid.", "Read and sign");
  else if (!current) say("The volunteer rules changed", `${p.changes || ""} Read them and sign again to keep helping.`.trim(), "Read and sign");
  else say(`You signed the volunteer rules on ${data.signedOn}`, data.available ? "It is always free, and you never pay." : "You are on a break. Cities do not see you now.", "Read them again");
  $("avail-row").hidden = !current;
  $("avail").checked = data.available;
}
$("avail").addEventListener("change", (e) => act("available", { on: e.target.checked }, e.target.checked ? "You are available again." : "You are on a break. Your signature stays valid."));

// ---------- The city asks: for one report, or for one of its ads ----------
const invitedTo = (adId) => data.invites.find((i) => i.adId === adId && i.state === "waiting");
function renderAsks() {
  const open = data.asks.filter((a) => a.state === "waiting"), invites = data.invites.filter((i) => i.state === "waiting"), over = data.invites.filter((i) => i.news), many = open.length + invites.length;
  const picked = Object.fromEntries([...$("asks").querySelectorAll("input:checked")].map((x) => [x.name, x.value]));   // drawing again keeps what was chosen
  const say = (yes, no) => `<div class="vol-asks__say">${yes}${no}</div>`;
  const button = (attribute, words, about, cls = "") => `<button class="rs-btn${cls}" type="button" data-action ${attribute}>${esc(words)}${about ? `<span class="sr-only">: ${esc(about)}</span>` : ""}</button>`;
  const card = (i) => {
    const thing = i.kind !== "work", free = thing ? `Still needed: ${i.free}.` : i.free === 1 ? "1 place is free. The first who says yes gets it." : `${i.free} places are free. The first who say yes get them.`;
    const no = button(`data-invite="${i.id}" data-yes="false"`, "No, not this time", i.title);
    const yes = !thing ? button(`data-invite="${i.id}" data-yes="true"`, "Yes, I will help", i.title, " rs-btn--now")
      : !i.things.length ? button(`data-offer-for="${i.id}"`, "Offer something", i.title, " rs-btn--now")
      : i.things.length === 1 ? button(`data-give-for="${i.id}" data-thing="${i.things[0].id}"`, `Offer my ${i.things[0].name}`, "", " rs-btn--now") : button(`data-give-for="${i.id}"`, "Offer this one", i.title, " rs-btn--now");
    const pick = i.things.length < 2 ? "" : `<fieldset class="vol-asks__pick"><legend>Which of your things?</legend><div class="rs-picks">${i.things.map((t, n) => `<label class="rs-pick"><input type="radio" name="thing-${i.id}" value="${t.id}"${(picked[`thing-${i.id}`] ?? String(i.things[0].id)) === String(t.id) ? " checked" : ""}><span>${esc(t.name)}</span></label>`).join("")}</div></fieldset>`;
    return `<li>${i.photo ? `<img class="vol-asks__pic" src="${esc(i.photo)}" alt="">` : `<span class="rs-tile">${icon(thing ? "i-pin-truck" : "i-groups", 24)}</span>`}
      <div><h3>${esc(i.title)}</h3><p>${esc(i.when)}</p><p>${esc(i.place)}, ${esc(i.city)}</p>${i.details ? `<p>${esc(i.details)}</p>` : ""}<p class="vol-asks__free">${free}</p></div>${pick}${say(yes, no)}</li>`;
  };
  $("asks").hidden = !many && !over.length;
  $("asks").classList.toggle("is-quiet", !many);
  $("asks").innerHTML = (many ? `<h2 id="asks-title" tabindex="-1">The city asks for your help</h2>
    <ul>${invites.map(card).join("")}${open.map((a) => `<li><span class="rs-tile">${icon("i-groups", 24)}</span><div><h3>${esc(a.what)}</h3><p>${a.times.map(esc).join(". ")}</p><p>For the report: ${esc(a.title)}${a.area ? `, ${esc(a.area)}` : ""}</p></div>
      ${say(button(`data-ask="${a.id}" data-yes="true"`, "Yes, I will help", a.what, " rs-btn--now"), button(`data-ask="${a.id}" data-yes="false"`, "No, not this time", a.what))}</li>`).join("")}</ul>
    <p>You choose. A no needs no reason.</p>` : over.length ? '<h2 class="sr-only" id="asks-title" tabindex="-1">Invitations that ended</h2>' : "")
    + over.map((i) => `<p class="vol-asks__over"><strong>${esc(i.title)}</strong> ${i.state === "full" ? "All places are taken, thank you." : "This invitation is over."}</p>`).join("");
}
/** Runs it when the rules are signed. Else the rules open first, and it runs after the signature. */
function whenSigned(work) {
  if (canVolunteer()) work();
  else if (data.signedCurrent && !data.available) toast("You are on a break. Turn on \"I am available\" first.");
  else { pending = work; openSign(); }
}
async function answerCity(action, values, message) {
  if (!(await act(action, values, message))) { await refresh(); return; }
  if ($("asks").hidden || $("asks").matches(".is-quiet")) { showTab($("tab-mine")); $("tab-mine").focus(); } else $("asks-title").focus();
}
$("asks").addEventListener("click", (e) => {
  const b = e.target.closest("[data-action]");
  if (!b) return;
  const { ask, invite, offerFor, giveFor, thing: one } = b.dataset, yes = b.dataset.yes === "true";
  if (offerFor) { startForAd(data.invites.find((i) => String(i.id) === offerFor)); return; }
  if (giveFor) {
    const offerId = one ?? $("asks").querySelector(`[name="thing-${giveFor}"]:checked`).value;
    whenSigned(() => answerCity("offer-for-ad", { applicationId: giveFor, offerId }, "Thank you. The city looks at it and answers you."));
    return;
  }
  const say = ask ? () => answerCity("answer-ask", { offerId: ask, yes }, yes ? "Thank you. The city and the crew know that you come." : "The city knows. Thank you for your answer.")
    : () => answerCity("answer-invite", { applicationId: invite, yes }, yes ? "Thank you. You have a place." : "The city knows. Thank you for your answer.");
  if (yes) whenSigned(say); else say();
});
// "Answer the city" on an ad brings the card with the question.
document.addEventListener("click", (e) => { if (e.target.closest("[data-answer-city]")) { $("asks").scrollIntoView({ block: "start" }); $("asks-title").focus({ preventScroll: true }); } });
// Somebody who comes back to the page sees the places that are free now.
document.addEventListener("visibilitychange", () => { if (!document.hidden && data.invites.some((i) => i.state === "waiting") && !document.querySelector("dialog[open]")) refresh(); });

// ---------- Tabs ----------
const tabs = [...document.querySelectorAll('.vol-tabs [role="tab"]')];
// The form "My time" stands in two places: beside the big ad on wide screens, and on its own tab. "My things" needs the whole page, so it is only on the tab.
const wide = window.matchMedia("(min-width: 1024px)");
const onTab = (name) => $(`tab-${name}`).getAttribute("aria-selected") === "true";
let changing = null, sent = false;   // the offer that is being changed; the last offer was just sent
let checked = null;                  // the thing whose check is on the screen (its number), instead of the form
let chosen = "work";
const besideAd = () => wide.matches && onTab("ads") && !changing;
const kindNow = () => (besideAd() ? "work" : chosen);
const setKind = (kind) => { chosen = kind; };
function placeOffer() {
  const beside = besideAd(), things = kindNow() === "resources";
  document.querySelector(`#offer-kinds [value="${kindNow()}"]`).checked = true;
  if (beside) { $("offer-here").append($("offer-form")); $("offer-form").prepend($("offer-head")); }
  else { $("panel-offer").prepend($("offer-head")); $("offer-kept").after($("offer-form")); }
  $("offer-title").textContent = changing ? "Change your offer" : beside ? "I can help with" : things ? "Lend or give something" : "Offer your time";
  $("offer-line").hidden = beside || !things;
  $("offer-kinds").hidden = Boolean(changing);
  const over = !beside && (sent || checked !== null);   // a result stands in the place of the form
  $("offer-head").hidden = over;
  $("offer-form").hidden = over || (!beside && things);
  $("thing-form").hidden = !things || over;
  $("offer-sent").hidden = !sent || checked !== null;
  checkCard.draw(checked === null ? null : data.offers.find((o) => o.id === checked));
  if (over) $("offer-kept").hidden = true;
  document.body.classList.toggle("is-offering", onTab("offer") && things && !over);   // on a phone the steps fill the screen
}
wide.addEventListener("change", placeOffer);
const showTab = (tab) => { if (tab !== $("tab-offer")) checked = null; tabs.forEach((t) => { const on = t === tab; t.setAttribute("aria-selected", String(on)); t.tabIndex = on ? 0 : -1; $(t.getAttribute("aria-controls")).hidden = !on; }); placeOffer(); };
tabs.forEach((t, i) => {
  t.addEventListener("click", () => showTab(t));
  t.addEventListener("keydown", (e) => { const n = e.key === "ArrowRight" ? 1 : e.key === "ArrowLeft" ? -1 : 0; if (!n) return; e.preventDefault(); const next = tabs[(i + n + tabs.length) % tabs.length]; next.focus(); showTab(next); });
});

// ---------- Ads from every city ----------
const cityFilter = $("f-city"), kindFilter = $("f-kind");
function renderCityFilter() {
  const chosen = cityFilter.value || "all";
  const cities = [...new Map(data.ads.map((a) => [a.cityId, a.city])).entries()];
  cityFilter.innerHTML = '<option value="all">All cities</option>' + cities.map(([id, name]) => `<option value="${id}">${esc(name)}${id === data.cityId ? " (your city)" : ""}</option>`).join("");
  cityFilter.value = cities.some(([id]) => String(id) === chosen) ? chosen : "all";
}
const applied = (adId) => data.applications.find((a) => a.adId === adId && (a.status === "pending" || a.status === "accepted"));
const where = (a) => (a.cityId === data.cityId ? a.place : `${a.place}, ${a.city}`);   // the city only when it is another one
const joined = (a) => `${a.filled} of ${a.spots} ${a.kind === "work" ? "people" : "found"}`;
// "Join" asks the city: it says yes or no, so the button turns into a waiting word first.
function joinButton(a, cls, label) {
  const mine = applied(a.id);
  if (mine) return `<span class="st ${mine.status === "accepted" ? "st--fixed" : ""}">${mine.status === "accepted" ? "You are in" : "Waiting for the city"}</span>`;
  if (invitedTo(a.id)) return `<button class="rs-btn ${cls}" type="button" data-answer-city>Answer the city<span class="sr-only">: ${esc(a.title)}</span></button>`;
  return a.full ? `<button class="rs-btn ${cls}" type="button" disabled>All places taken</button>` : `<button class="rs-btn ${cls}" type="button" data-action data-apply="${a.id}" aria-label="${esc(`${label}: ${a.title}`)}">${label}</button>`;
}
function renderHero() {
  // The big one: an ad with free places, the resident's own city first
  const a = [...data.ads].sort((x, y) => (y.cityId === data.cityId) - (x.cityId === data.cityId)).find((x) => !x.full);
  $("panel-ads").classList.toggle("is-quiet", !a);   // no open ads: the card gets small and the offer form gets the room
  $("hero").innerHTML = !a ? `<div><h2>No open ads today</h2><p>Tell ${esc(data.city)} what you can do and when. It invites you when it needs you.</p></div>
      <div class="vol-quiet"><button class="rs-btn rs-btn--now" type="button" data-to="offer">Offer help</button><button class="rs-btn vol-quiet__days" type="button" data-to="profile">Choose my days</button></div>`
    : `<h2>${esc(a.title)}</h2><p>${esc(a.when)}, ${esc(where(a))}.${a.details ? ` ${esc(a.details)}` : ""}</p>`
    + (a.spots > 1 && a.spots <= 40 ? `<div class="ad-hero__spots" aria-hidden="true">${Array.from({ length: a.spots }, (_, i) => `<span class="${i < a.filled ? "is-in" : ""}">${icon("i-account-circle", 22)}</span>`).join("")}</div>` : "")
    + (a.photo ? `<div class="ad-hero__photo"><img src="${esc(a.photo)}" alt=""></div>` : "")
    + `<div class="ad-hero__foot">${joinButton(a, "rs-btn--now", "Join them")}<p>${joined(a)}${a.kind === "work" ? " joined" : ""}</p></div>`;
  return a?.id;
}
function renderAds() {
  const big = renderHero();
  $("more").hidden = $("ads").hidden = !data.ads.length;
  const all = cityFilter.value === "all" && kindFilter.value === "all";
  const list = data.ads.filter((a) => (cityFilter.value === "all" || String(a.cityId) === cityFilter.value) && (kindFilter.value === "all" || a.kind === kindFilter.value) && !(all && a.id === big));
  $("ads").innerHTML = list.map((a) => `<li class="rs-card vol-ad">
      ${a.photo ? `<img class="vol-ad__pic" src="${esc(a.photo)}" alt="" loading="lazy">` : `<span class="rs-tile">${icon(a.kind === "work" ? "i-groups" : "i-pin-truck", 25)}</span>`}
      <div><h3>${esc(a.title)}</h3><p>${esc(a.when)}</p><p>${esc(where(a))}</p>${a.details ? `<p class="vol-ad__more">${esc(a.details)}</p>` : ""}</div>
      <div class="vol-ad__foot"><span>${joined(a)}</span>${joinButton(a, "", "Join")}</div>
    </li>`).join("") || `<li class="rs-card vol-none">${data.ads.length > 1 ? "No ads here. Try all cities." : "No other ads right now."}</li>`;
}
cityFilter.addEventListener("change", renderAds);
kindFilter.addEventListener("change", renderAds);
const apply = (adId) => act("apply", { adId }, "Sent. The city says yes or no, and we tell you.");
/** Joins an ad, and asks for the signature before it when it is missing. */
function join(adId) {
  if (canVolunteer()) return apply(adId);
  whenSigned(() => apply(adId));
}
$("panel-ads").addEventListener("click", (e) => {
  const to = e.target.closest("[data-to]")?.dataset.to;
  if (to === "offer" && wide.matches && kindNow() === "work") { $("offer-what").focus(); return; }   // the form is already on this tab
  if (to) { showTab($(`tab-${to}`)); $(`tab-${to}`).focus(); return; }
  const b = e.target.closest("[data-apply]");
  if (b) join(b.dataset.apply);
});

// ---------- Offer your own help ----------
const offerForm = $("offer-form");
const timeRow = (words, attribute, id) => `<li><span>${esc(words)}</span><button class="rs-square" type="button" ${attribute}="${id}" aria-label="${esc(`Remove: ${words}`)}">${icon("i-delete", 16)}</button></li>`;
const MAX_TIMES = 10;
let whenFor = null;   // the list that the window "When are you free?" adds to
// The times of an offer. It starts with those of "My days"; they can be taken off or added to for this offer only.
function timesBox(list, add, error, changed) {
  let items = [], own = false;
  const draw = () => {
    if (!own) items = data.times.filter((t) => !t.over).map((t) => ({ words: t.words, time: { id: t.id } }));
    list.innerHTML = items.map((t, i) => timeRow(t.words, "data-off", i)).join("");
    add.hidden = items.length >= MAX_TIMES;
  };
  const set = (next) => { own = Boolean(next); items = next ?? []; error.hidden = true; draw(); };
  const box = {
    draw, set, items: () => items, kept: () => (own ? items : null), json: () => JSON.stringify(items.map((t) => t.time)),
    missing: () => { error.hidden = items.length > 0; return !items.length; },
    add: (time, words) => { set(items.some((t) => t.words === words) ? items : [...items, { words, time }]); changed(); },
  };
  list.addEventListener("click", (e) => {
    const b = e.target.closest("[data-off]");
    if (!b) return;
    set(items.filter((_, i) => i !== Number(b.dataset.off)));
    changed();
    (list.querySelector("button") ?? add).focus();
  });
  add.addEventListener("click", () => { whenFor = box; $("when-dialog").showModal(); });
  return box;
}
$("when-close").addEventListener("click", () => $("when-dialog").close());
timePick($("when-pick"), { today: data.today, button: "Add this time", add: async (time, words) => { whenFor.add(time, words); $("when-dialog").close(); return true; } });

// What is written is kept in this browser until it is sent, also when the page closes or sending fails. A change of an old offer is not kept.
const kept = draft(`offer-${data.me}`);
let opened = false, saver = 0;
const written = () => Boolean($("offer-what").value.trim()) || !thing.empty();
const saveNow = () => {
  clearTimeout(saver);
  saver = 0;
  if (!opened || changing) return;
  if (written()) kept.save({ kind: chosen, what: $("offer-what").value, times: offerTimes.kept(), thing: thing.state(), thingTimes: thingTimes.kept(), forAd: forAd?.adId });
  else kept.clear();
};
const keep = () => { clearTimeout(saver); saver = setTimeout(saveNow, 300); };
document.addEventListener("visibilitychange", () => { if (document.hidden && saver) saveNow(); });   // the page is being closed
const showKept = (words, button) => { $("offer-kept").hidden = !words; $("offer-kept-text").textContent = words ?? ""; $("offer-fresh").textContent = button ?? ""; };

const offerTimes = timesBox($("offer-times"), $("offer-add"), $("offer-when-error"), () => keep());
const thingTimes = timesBox($("th-times"), $("th-when-add"), $("th-when-error"), () => { thing.update(); });
const thing = thingForm({
  today: data.today, times: thingTimes, changed: () => keep(), close: () => { if (changing) stopChanging(); else { setKind("work"); placeOffer(); $("tab-offer").focus(); } },
  send: (body, name) => {
    if (changing) body.append("offerId", changing.id);
    const ad = changing ? null : forAd;
    if (ad) body.append("adId", ad.adId);
    whenAllowed(name, async () => {
      const result = await act("thing", body, null, thing.failed);
      if (!result) return;
      if (changing) await stopChanging(false); else { emptyForms(); kept.clear(); }
      openCheck(result.offerId);
      if (ad) toast(result.joined ? "Thank you. The city looks at it and answers you." : `This invitation is over, so your thing is now an open offer to ${data.city}.`);
    });
  },
});

const same = (name) => name.toLowerCase().replace(/\s+/g, " ").trim();
/** Asks when the same thing is on its way already, and for the signature when it is missing. Then it sends. */
async function whenAllowed(name, work) {
  const twice = !changing && data.offers.some((o) => (o.status === "checking" || o.status === "new" || (o.status === "accepted" && !o.received)) && same(o.what) === same(name));
  if (twice) {
    const box = $("twice-dialog");
    $("twice-text").textContent = `\u201c${name}\u201d is already under Mine, and it is not finished yet.`;
    box.returnValue = "";
    box.showModal();
    await new Promise((done) => box.addEventListener("close", done, { once: true }));
    if (box.returnValue !== "send") return;
  }
  whenSigned(work);
}
// The ad this thing is for, when the form answers the city's question.
let forAd = null;
const showForAd = () => showKept(`For the ad: ${forAd.title}, ${forAd.when}.`, "Not for this ad");
/** "Offer something": the form for a thing, with the ad filled in. What was written there before stays. */
async function startForAd(invite) {
  if (changing) await stopChanging(false);
  forAd = invite;
  sent = false;
  checked = null;
  setKind("resources");
  showForAd();
  showTab($("tab-offer"));
  keep();
  scrollTo(0, 0);
  ($("th-title").offsetParent ? $("th-title") : $("th-name")).focus({ preventScroll: true });
}
function emptyForms() {
  forAd = null;
  clearTimeout(saver);
  opened = false;
  offerForm.reset();
  offerTimes.set(null);
  thingTimes.set(null);
  thing.fill(null);
  showKept(null);
  opened = true;
}
/** After sending work: a changed offer goes back to the list, a new one offers to add another. */
function finish() {
  if (changing) { stopChanging(); toast("Your change is saved."); return; }
  emptyForms();
  kept.clear();
  sent = true;
  $("sent-text").textContent = `${data.city} reads it and answers you.`;
  showTab($("tab-offer"));
  scrollTo(0, 0);
  $("sent-title").focus();
}
$("sent-more").addEventListener("click", () => { sent = false; placeOffer(); $("offer-what").focus(); });
$("sent-mine").addEventListener("click", () => { sent = false; showTab($("tab-mine")); $("tab-mine").focus(); });
$("offer-kinds").addEventListener("change", () => {
  setKind(document.querySelector("#offer-kinds input:checked").value);
  if (chosen === "work" && forAd) { forAd = null; showKept(null); }
  const jump = chosen === "resources" && !onTab("offer");
  if (jump) showTab($("tab-offer")); else placeOffer();
  keep();
  if ($("offer-kinds").offsetParent) document.querySelector("#offer-kinds input:checked").focus(); else $("th-title").focus();
});

// ---------- The check of a thing ----------
const checkCard = thingCheck({
  units: data.units, city: data.city,
  answer: (o, values, failed) => act("check-again", { offerId: o.id, ...values }, null, failed),
  stop: (o) => act("stop-check", { offerId: o.id }),
  change: (o) => { openOffer(o, true); thing.mark(o.check.problems); },
  mine: () => { showTab($("tab-mine")); $("tab-mine").focus(); },
  another: async (refused) => {
    if (refused && !(await act("withdraw-offer", { offerId: refused.id }))) return;
    checked = null;
    setKind("resources");
    placeOffer();
    ($("th-title").offsetParent ? $("th-title") : $("th-name")).focus();
  },
});
function openCheck(id) {
  sent = false;
  checked = id;
  showTab($("tab-offer"));
  scrollTo(0, 0);
  checkCard.focus();
}
// While a thing is being checked the page asks how it goes, more slowly when the AI is off. A hidden page does not ask: then the answer comes as a message.
let asking = 0;
const waitingFor = (state) => data.offers.filter((o) => o.check?.state === state);
function follow() {
  clearTimeout(asking);
  const now = waitingFor("checking"), all = [...now, ...waitingFor("waiting")];
  if (!all.length || document.hidden) return;
  asking = setTimeout(async () => {
    let changed = false;
    for (const o of all) {
      const answer = await fetch(`/resident/volunteer/check?offerId=${o.id}`, { credentials: "same-origin" }).catch(() => null);
      if (answer?.ok && (await answer.json()).state !== o.check.state) changed = true;
    }
    if (changed) await refresh();
    const done = all.filter((o) => { const next = data.offers.find((x) => x.id === o.id); return changed && next && !["checking", "waiting"].includes(next.check?.state); });
    if (done.length && checked !== done[0].id) toast(`RoadNa checked \u201c${done[0].what}\u201d. See Mine.`);
    follow();
  }, now.length ? 1200 : 10000);
}
document.addEventListener("visibilitychange", follow);

// ---------- Change an offer, or offer it again ----------
const asForm = (o) => (o.thing ? { ...o.thing, name: o.what, pictures: o.thing.photos.map((p) => ({ id: p.id, url: p.url })) } : { name: o.what.slice(0, 80) });
function openOffer(o, change) {
  emptyForms();
  sent = false;
  checked = null;
  changing = change ? o : null;
  setKind(o.kind);
  const free = change ? o.free.filter((t) => !t.over).map((t) => ({ words: t.words, time: { id: t.id } })) : null;
  if (o.kind === "work") { $("offer-what").value = o.what; offerTimes.set(free); }
  else { thingTimes.set(free); thing.fill({ ...asForm(o), backBy: change || (o.thing?.backBy > data.today) ? o.thing?.backBy : "" }); }
  $("offer-send").textContent = $("th-send").textContent = change ? "Save the change" : "Send my offer";
  if (change) showKept(o.kind === "resources" ? "After a change RoadNa AI checks it again. Until then the city does not see it." : "The city sees the new words at once.", "Leave it as it was");
  showTab($("tab-offer"));
  scrollTo(0, 0);
  if (!change) { keep(); toast("The form is filled. Look at it, then send it."); }
  ($("th-title").offsetParent ? $("th-title") : o.kind === "work" ? $("offer-what") : $("th-name")).focus({ preventScroll: true });
}
async function stopChanging(toMine = true) {
  changing = null;
  $("offer-send").textContent = $("th-send").textContent = "Send my offer";
  await openKept();
  if (!toMine) return;
  showTab($("tab-mine"));
  $("tab-mine").focus();
}
async function openKept() {
  const old = await kept.load();
  emptyForms();
  if (!old) { setKind("work"); return; }
  opened = false;
  setKind(old.kind);
  $("offer-what").value = old.what;
  offerTimes.set(old.times);
  thingTimes.set(old.thingTimes);
  thing.fill(old.thing);
  opened = true;
  forAd = invitedTo(old.forAd) ?? null;
  if (forAd) showForAd(); else showKept("We kept what you wrote here before.", "Start again");
}
$("offer-fresh").addEventListener("click", () => {
  if (changing) { stopChanging(); return; }
  if (forAd) { forAd = null; showKept(null); keep(); $("th-name").focus(); return; }
  emptyForms();
  kept.clear();
  (kindNow() === "work" ? $("offer-what") : $("th-name")).focus();
});

offerForm.addEventListener("input", (e) => {
  if (e.target !== $("offer-what")) return;
  if (e.target.value.trim().length >= 5) { e.target.removeAttribute("aria-invalid"); $("offer-what-error").hidden = true; }
  keep();
});
offerForm.addEventListener("submit", (e) => {
  e.preventDefault();
  const what = $("offer-what"), text = what.value.trim(), short = text.length < 5, none = offerTimes.missing();
  what.setAttribute("aria-invalid", String(short));
  $("offer-what-error").hidden = !short;
  if (short) { what.focus(); return; }
  if (none) { $("offer-add").focus(); return; }
  whenAllowed(text, async () => {
    const values = { what: text, times: offerTimes.json() };
    if (!(await act(changing ? "change-offer" : "offer", changing ? { ...values, offerId: changing.id } : { ...values, kind: "work" }))) return;
    finish();
  });
});

// ---------- When and where I can help ----------
// Every change is saved at once. The first time makes the profile, and the policy is signed before it.
const profileForm = $("profile-form");
function renderProfile() {
  const p = data.profile;
  profileForm.elements.work.checked = p?.work ?? true;
  profileForm.elements.lend.checked = p?.lend ?? false;
  $("profile-skills").value = p?.skills ?? "";
  $("pick-cities").innerHTML = data.cities.map((c) => `<label class="rs-pick"><input type="checkbox" name="cities" value="${c.id}"${(p ? p.cities.includes(c.id) : c.id === data.cityId) ? " checked" : ""}><span>${esc(c.name)}</span></label>`).join("");
}
function renderTimes() {
  $("my-times").innerHTML = data.times.map((t) => timeRow(t.over ? `${t.words} (over)` : t.words, "data-remove", t.id)).join("");
  $("my-none").hidden = data.times.length > 0;
  $("my-none").textContent = data.profile ? "You have no times now. Cities still see your name, but not when you are free." : "Nothing here yet. Choose a time and add it.";
  $("profile-note").textContent = data.profile ? "Every change is saved at once. These cities see your name, your area and these answers." : "This is saved together with your first time. The cities you choose see your name, your area and these answers.";
  const repeats = data.times.filter((t) => !t.over && t.days.length), open = data.times.filter((t) => !t.over);
  // The week in a small picture: one column for each day, midnight at the top.
  $("week").hidden = !open.length;
  $("week").innerHTML = `<div class="vol-week__head"><h2 class="rs-card__title" id="week-title">My days</h2><button class="rs-btn" type="button" data-to="profile">Change</button></div>
    ${repeats.length ? `<div class="vol-week__days" aria-hidden="true">${["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"].map((name, d) => `<div><svg viewBox="0 0 50 96" preserveAspectRatio="none">${repeats.filter((t) => t.days.includes(d)).map((t) => `<rect x="5" y="${4 + (t.from ?? 0) / 1440 * 88}" width="40" height="${((t.to ?? 1440) - (t.from ?? 0)) / 1440 * 88}" rx="7"/>`).join("")}</svg><span>${name}</span></div>`).join("")}</div>` : ""}
    <ul>${open.map((t) => `<li>${esc(t.words)}</li>`).join("")}</ul>`;
}
// Ads that fit the days, at most three. Another day or other hours never stop anybody.
const FREE = { Yes: "You are free then", OtherHours: "Free that day, at other hours. You can still join", NotThatDay: "Not one of your days. You can still join" };
function renderFitting() {
  const rows = data.fitting.map((f) => ({ ...f, ad: data.ads.find((a) => a.id === f.adId) })).filter((f) => f.ad && FREE[f.when]);
  $("fitting").hidden = !rows.length;
  $("fitting").innerHTML = !rows.length ? "" : `<h2 id="fitting-title" tabindex="-1">${rows.some((f) => f.when !== "NotThatDay") ? "Ads that fit your days" : "Open ads"}</h2>
    <ul>${rows.map(({ ad, when, helps }) => `<li><span class="rs-tile${when === "Yes" ? " is-free" : ""}">${icon(ad.kind === "work" ? "i-groups" : "i-pin-truck", 24)}</span>
      <div><h3>${esc(ad.title)}</h3><p>${esc(ad.when)}, ${esc(where(ad))}</p><p class="vol-fit__when">${FREE[when]}.${helps ? " It fits what you can do." : ""}</p></div>${joinButton(ad, "", "Join")}</li>`).join("")}</ul>`;
}
$("fitting").addEventListener("click", async (e) => {
  const b = e.target.closest("[data-apply]");
  if (b && await join(b.dataset.apply)) ($("fitting").querySelector("[data-apply]") ?? $("tab-profile")).focus({ preventScroll: true });
});
// One after another, so two quick presses never overwrite each other.
let saving = Promise.resolve();
const saveProfile = (change, message) => (saving = saving.catch(() => {}).then(async () => {
  const times = change(data.times.map((t) => ({ id: t.id })));
  const ok = await act("profile", {
    canWork: profileForm.elements.work.checked, canLend: profileForm.elements.lend.checked, skills: $("profile-skills").value.trim(),
    times: JSON.stringify(times), cities: [...profileForm.querySelectorAll('[name="cities"]:checked')].map((box) => box.value),
  }, message);
  if (!ok) renderProfile();   // refused: show what is really saved
  return Boolean(ok);
}));
const signedThen = (work) => new Promise((resolve) => {
  if (data.signedCurrent) { resolve(work()); return; }
  if (!data.policy) { openSign(); resolve(false); return; }
  pending = Object.assign(() => resolve(work()), { cancel: () => resolve(false) });
  openSign();
});
timePick($("pick-time"), {
  today: data.today, button: "Add this time",
  add: (time) => {
    if (data.times.length >= MAX_TIMES) { toast(`You can add up to ${MAX_TIMES} times. Remove one first.`); return false; }
    return signedThen(() => saveProfile((times) => [...times, time], data.profile ? "Added." : "Saved. The cities you chose can invite you now."));
  },
});
$("my-times").addEventListener("click", async (e) => {
  const b = e.target.closest("[data-remove]");
  if (!b) return;
  const id = Number(b.dataset.remove);
  if (await signedThen(() => saveProfile((times) => times.filter((t) => t.id !== id), "Removed."))) ($("my-times").querySelector("button") ?? $("tab-profile")).focus();
});
profileForm.addEventListener("submit", (e) => e.preventDefault());
profileForm.addEventListener("change", async () => {
  if (data.profile && !(await signedThen(() => saveProfile((times) => times, "Saved.")))) renderProfile();
});

// ---------- My volunteering ----------
const STATUS = { loan: ["st--fixed", "With the city"], back: ["st--ended", "You have it back"], pending: ["", "Waiting for the city"], new: ["", "Waiting for the city"], accepted: ["st--fixed", "Accepted"], declined: ["st--rejected", "Not this time"], withdrawn: ["st--ended", "Taken back"] };
function renderMine() {
  const row = (kind, title, line, note, status, button, photo) => `<li class="rs-card vol-row">${photo ? `<a class="vol-row__pic" href="${esc(photo)}" target="_blank" rel="noopener"><img src="${esc(photo)}" alt="${esc(`Picture of ${title}, opens in a new tab`)}" loading="lazy"></a>` : `<span class="rs-tile">${icon(kind === "work" ? "i-groups" : "i-pin-truck", 24)}</span>`}<div><h3>${esc(title)}</h3>${[].concat(line).map((l) => `<p>${esc(l)}</p>`).join("")}${note ? `<p class="vol-row__note">${esc(note)}</p>` : ""}</div><div class="vol-row__end"><span class="st ${status[0]}">${status[1]}</span>${button}</div></li>`;
  const back = (attribute, id, title) => `<button class="rs-btn" type="button" ${attribute}="${id}" aria-label="${esc(`Take back: ${title}`)}">Take back</button>`;
  const thanks = (given, lent) => `You ${lent ? "lent" : "gave"} ${given}. Thank you.`;
  const apps = data.applications.filter((a) => a.status !== "withdrawn" && !a.withThing);   // a thing that waits stands under "Help you offered"
  const asked = data.asks.filter((a) => a.state !== "waiting"), invites = data.invites.filter((i) => i.state !== "waiting");
  const ASKED = { yes: ["st--fixed", "You said yes"], no: ["st--ended", "You said no"], late: ["st--ended", "Closed"], over: ["st--ended", "Closed"], full: ["st--ended", "All places were taken"] };
  const given = [...apps, ...data.offers, ...asked].filter((x) => x.given).length;
  const part = (title, rows, none) => `<h2 class="rs-h2">${title}</h2><ul class="vol-rows">${rows.join("") || `<li class="rs-card vol-none">${none}</li>`}</ul>`;
  $("mine").innerHTML = (given ? `<div class="vol-thanks"><strong>You helped ${given === 1 ? "once" : `${given} times`}</strong><span>Thank you for your time and your things.</span></div>` : "")
    + part("Ads you joined", apps.map((a) => row(a.kind, a.title, `${a.when}, ${a.city}`, a.given ? thanks(a.given) : a.status === "accepted" ? `Meet at ${a.place}.` : "", STATUS[a.status], !a.given && a.status !== "declined" ? back("data-withdraw", a.id, a.title) : "")), "Nothing yet. Pick an ad and join.")
    + (asked.length || invites.length ? part("The city asked you", invites.map((i) => row(i.kind, i.title, [i.when, `${i.place}, ${i.city}`], "", ASKED[i.state], "")).concat(asked.map((a) => row("work", a.what, [...a.times, `For the report: ${a.title}${a.area ? `, ${a.area}` : ""}`], a.given ? thanks(a.given) : "", ASKED[a.state], "")))) : "")
    + part("Help you offered", data.offers.map((o) => {
      const t = o.thing, open = o.status === "new" || o.status === "checking", lent = t && !t.give && o.received;
      const line = t ? [`${!t.amount ? "" : /\D$/.test(t.amount) ? `${t.amount}. ` : `How many: ${t.amount}. `}${thingWords(t)}`, ...o.times] : [...o.times];
      if (o.forAd) line.push(`For the ad: ${o.forAd.title}, ${o.forAd.when}`);
      const again = o.status === "declined" || (o.received && (!lent || t.returned));
      const check = o.status === "checking" ? { fix: "Fix it", question: "Answer", refused: "See what to do", stopped: "Check it" }[o.check?.state] : null;
      const buttons = (check ? `<button class="rs-btn rs-btn--teal" type="button" data-check="${o.id}" aria-label="${esc(`${check}: ${o.what}`)}">${check}</button>` : "")
        + (open && !check && (o.kind === "work" || t) ? `<button class="rs-btn" type="button" data-change="${o.id}" aria-label="${esc(`Change: ${o.what}`)}">Change</button>` : "")
        + (open ? back("data-withdraw-offer", o.id, o.what) : "") + (again ? `<button class="rs-btn" type="button" data-again="${o.id}" aria-label="${esc(`Offer it again: ${o.what}`)}">Offer it again</button>` : "");
      return row(o.kind, o.what, line, o.status === "checking" ? checkNote(o) : o.reason || (o.given ? thanks(o.given, lent) : ""), o.status === "checking" ? checkChip(o) : STATUS[lent ? (t.returned ? "back" : "loan") : o.status], buttons, t?.photos[0]?.url);
    }), "Nothing yet.");
}
$("mine").addEventListener("click", (e) => {
  const app = e.target.closest("[data-withdraw]"), offer = e.target.closest("[data-withdraw-offer]");
  const check = e.target.closest("[data-check]");
  if (check) openCheck(Number(check.dataset.check));
  else if (app) act("withdraw", { applicationId: app.dataset.withdraw }, "Taken back.");
  else if (e.target.closest("[data-change], [data-again]")) {
    const { change, again } = e.target.closest("button").dataset;
    openOffer(data.offers.find((o) => String(o.id) === (change ?? again)), Boolean(change));
  } else if (offer) act("withdraw-offer", { offerId: offer.dataset.withdrawOffer }, "Taken back.");
});

// ---------- Read, agree and sign ----------
const dialog = $("sign-dialog"), policy = $("policy"), signBtn = $("sign-btn"), pad = $("pad");
// The text is one block: paragraphs are separated by a blank line; a paragraph's first line is its rule name when it has more lines.
function renderPolicyText() {
  const p = data.policy;
  if (!p) return;
  const look = (t) => (/free|pay|paid/i.test(t) ? "i-hand" : /crew|leader|follow/i.test(t) ? "i-groups" : /private|details|data/i.test(t) ? "i-lock" : "i-check");
  policy.innerHTML = p.body.split(/\r?\n\s*\r?\n/).map((part) => {
    const [first, ...rest] = part.trim().split(/\r?\n/);
    return `<section><span class="rs-tile">${icon(look(part), 21)}</span><div>${rest.length ? `<h3>${esc(first)}</h3><p>${esc(rest.join(" "))}</p>` : `<p>${esc(first)}</p>`}</div></section>`;
  }).join("");
  $("sign-ver").textContent = `Volunteer rules, version ${p.version}`;
}
$("pad-date").textContent = new Date().toLocaleDateString("en-GB", { day: "numeric", month: "long", year: "numeric" });
$("pad-name").textContent = data.name;
let read = false, strokes = 0, typed = false;
const ready = () => {
  signBtn.disabled = !(read && strokes > 0);
  signBtn.textContent = !read ? "Read to the end first" : strokes ? "I agree" : "Sign above first";
};
policy.addEventListener("scroll", () => {
  if (read || policy.scrollTop + policy.clientHeight < policy.scrollHeight - 12) return;
  read = true;
  $("read-hint").textContent = "You reached the end of the rules. You can sign now.";
  ready();
});
function openSign(again = false) {
  if (!data.policy) { toast("Your city has no volunteer rules yet."); return; }
  $("sign-changes").hidden = !data.signedVersion || data.signedCurrent || !data.policy.changes;
  $("sign-changes").textContent = data.policy.changes || "";
  $("sign-title").textContent = again ? "What you signed" : "Read, agree and sign";
  $("pad-box").hidden = signBtn.hidden = again;
  dialog.showModal();
  // Measured once the dialog is open: a short policy that needs no scrolling counts as read
  policy.scrollTop = 0;
  read = policy.scrollHeight <= policy.clientHeight + 12;
  if (!again) { sizePad(); clearPad(); }
}
$("sign-open").addEventListener("click", () => { pending = null; openSign(data.signedCurrent); });
dialog.addEventListener("close", () => { if (dialog.returnValue !== "signed") { pending?.cancel?.(); pending = null; } dialog.returnValue = ""; });

// The pen: pointer strokes on a canvas, smoothed, in ink colour. Typing your name is the keyboard alternative.
const ctx = pad.getContext("2d");
function sizePad() {
  const r = pad.getBoundingClientRect(), dpr = window.devicePixelRatio || 1;
  pad.width = Math.round(r.width * dpr); pad.height = Math.round(r.height * dpr);
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.lineCap = "round"; ctx.lineJoin = "round"; ctx.strokeStyle = "#17312f"; ctx.lineWidth = 2.6;
}
function clearPad() { ctx.clearRect(0, 0, pad.width, pad.height); strokes = 0; typed = false; pad.classList.remove("is-signed"); ready(); }
let drawing = false, last = null;
const at = (e) => { const r = pad.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; };
pad.addEventListener("pointerdown", (e) => { drawing = true; last = at(e); pad.setPointerCapture(e.pointerId); ctx.beginPath(); ctx.arc(last[0], last[1], 1.2, 0, Math.PI * 2); ctx.fillStyle = "#17312f"; ctx.fill(); });
pad.addEventListener("pointermove", (e) => {
  if (!drawing) return;
  const p = at(e);
  const mid = [(last[0] + p[0]) / 2, (last[1] + p[1]) / 2];
  ctx.beginPath(); ctx.moveTo(last[0], last[1]); ctx.quadraticCurveTo(last[0], last[1], mid[0], mid[1]); ctx.lineTo(p[0], p[1]); ctx.stroke();
  last = p;
});
const end = () => { if (!drawing) return; drawing = false; strokes += 1; pad.classList.add("is-signed"); ready(); };
pad.addEventListener("pointerup", end);
pad.addEventListener("pointercancel", end);
$("pad-clear").addEventListener("click", clearPad);
$("pad-type").addEventListener("click", () => {
  clearPad();
  const r = pad.getBoundingClientRect();
  ctx.fillStyle = "#17312f"; ctx.font = `italic 600 ${Math.min(34, r.height * 0.42)}px "Segoe Script", "Brush Script MT", cursive`; ctx.textBaseline = "middle";
  const wide = ctx.measureText(data.name).width, room = r.width - 36;
  if (wide > room) ctx.font = ctx.font.replace(/[\d.]+px/, (size) => `${parseFloat(size) * room / wide}px`);   // a long name gets smaller letters
  ctx.fillText(data.name, 18, r.height / 2);
  strokes = 1; typed = true; pad.classList.add("is-signed"); ready();
});
signBtn.addEventListener("click", async () => {
  // A drawn signature is sent as a picture; a typed one is sent as the name only.
  const ok = await act("sign", typed ? { typedName: data.name } : { picture: pad.toDataURL("image/png") }, "Signed. You can join any ad now.");
  if (!ok) return;
  dialog.close("signed");
  const next = pending; pending = null;
  if (next) setTimeout(next, 400);
});

function renderAll() { renderStatus(); renderAsks(); renderCityFilter(); renderAds(); renderMine(); renderPolicyText(); renderTimes(); renderFitting(); offerTimes.draw(); thingTimes.draw(); if (checked !== null) placeOffer(); follow(); }
renderAll();
renderProfile(); // not part of renderAll: another action must not wipe answers that are not saved yet
const startTab = $(`tab-${new URLSearchParams(location.search).get("tab")}`);
showTab(startTab || $("tab-ads"));
openKept().then(placeOffer);
