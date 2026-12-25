"use strict";

// Volunteer work for residents. The page arrives with its data in #vol-data; every action is a small POST to
// /resident/volunteer/<action>, after which the page asks /resident/volunteer/board for fresh data and draws it again.
const { post, toast, esc } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const icon = (name, size = 24) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${name}"/></svg>`;
let data = JSON.parse($("vol-data").textContent);
let pending = null; // what to do after signing (apply to an ad, send an offer)
const canVolunteer = () => data.signedCurrent && data.available;

async function act(action, values, message) {
  const result = await post(`/resident/volunteer/${action}`, values);
  if (!result.ok) return false;
  data = await (await fetch("/resident/volunteer/board", { credentials: "same-origin" })).json();
  renderAll();
  if (message) toast(message);
  return true;
}

// ---------- Your status ----------
function renderStatus() {
  const p = data.policy, open = $("sign-open"), current = data.signedCurrent;
  const say = (title, text, button) => { $("status-title").textContent = title; $("status-text").textContent = text; open.hidden = !button; open.textContent = button; };
  $("vol-status").dataset.state = !data.signedVersion ? "new" : current ? "signed" : "resign";
  if (!p) say("Volunteering is not open yet", `${data.city} has no volunteer policy yet.`, "");
  else if (!data.signedVersion) say("Sign once, then join any ad", "Volunteer work is always free. You never pay, and you are never paid.", "Read and sign");
  else if (!current) say("The volunteer policy changed", `${p.changes || ""} Read it and sign again to keep helping.`.trim(), "Read and sign");
  else say(`You signed the volunteer policy on ${data.signedOn}`, data.available ? "It is always free, and you never pay." : "You are on a break. Cities do not see you now.", "Read it again");
  $("avail-row").hidden = !current;
  $("avail").checked = data.available;
}
$("avail").addEventListener("change", (e) => act("available", { on: e.target.checked }, e.target.checked ? "You are available again." : "You are on a break. Your signature stays valid."));

// ---------- Tabs ----------
const tabs = [...document.querySelectorAll('.vol-tabs [role="tab"]')];
// One offer form in two places: beside the big ad on wide screens, and on its own tab.
const wide = window.matchMedia("(min-width: 1024px)");
const placeOffer = () => (wide.matches && $("tab-ads").getAttribute("aria-selected") === "true" ? $("offer-here") : $("panel-offer")).append($("offer-form"));
wide.addEventListener("change", placeOffer);
const showTab = (tab) => { tabs.forEach((t) => { const on = t === tab; t.setAttribute("aria-selected", String(on)); t.tabIndex = on ? 0 : -1; $(t.getAttribute("aria-controls")).hidden = !on; }); placeOffer(); };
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
  return a.full ? `<button class="rs-btn ${cls}" type="button" disabled>All places taken</button>` : `<button class="rs-btn ${cls}" type="button" data-action data-apply="${a.id}" aria-label="${esc(`${label}: ${a.title}`)}">${label}</button>`;
}
function renderHero() {
  // The big one: an ad with free places, the resident's own city first
  const a = [...data.ads].sort((x, y) => (y.cityId === data.cityId) - (x.cityId === data.cityId)).find((x) => !x.full);
  $("hero").innerHTML = !a ? '<h2>No open ads right now</h2><p>You can still offer your own help, or tell the cities which days you are free.</p><img class="ad-hero__pic" src="/images/public/scenes/volunteers.webp" width="1440" height="960" alt="">'
    : `<h2>${esc(a.title)}</h2><p>${esc(a.when)}, ${esc(where(a))}.${a.details ? ` ${esc(a.details)}` : ""}</p>`
    + (a.spots > 1 && a.spots <= 40 ? `<div class="ad-hero__spots" aria-hidden="true">${Array.from({ length: a.spots }, (_, i) => `<span class="${i < a.filled ? "is-in" : ""}">${icon("i-account-circle", 22)}</span>`).join("")}</div>` : "")
    + `<div class="ad-hero__foot">${joinButton(a, "rs-btn--now", "Join them")}<p>${joined(a)}${a.kind === "work" ? " joined" : ""}</p></div>`;
  return a?.id;
}
function renderAds() {
  const big = renderHero();
  const all = cityFilter.value === "all" && kindFilter.value === "all";
  const list = data.ads.filter((a) => (cityFilter.value === "all" || String(a.cityId) === cityFilter.value) && (kindFilter.value === "all" || a.kind === kindFilter.value) && !(all && a.id === big));
  $("ads").innerHTML = list.map((a) => `<li class="rs-card vol-ad">
      <span class="rs-tile">${icon(a.kind === "work" ? "i-groups" : "i-pin-truck", 25)}</span>
      <div><h3>${esc(a.title)}</h3><p>${esc(a.when)}</p><p>${esc(where(a))}</p>${a.details ? `<p class="vol-ad__more">${esc(a.details)}</p>` : ""}</div>
      <div class="vol-ad__foot"><span>${joined(a)}</span>${joinButton(a, "", "Join")}</div>
    </li>`).join("") || `<li class="rs-card vol-none">${data.ads.length > 1 ? "No ads here. Try all cities." : "No other ads right now."}</li>`;
}
cityFilter.addEventListener("change", renderAds);
kindFilter.addEventListener("change", renderAds);
const apply = (adId) => act("apply", { adId }, "Sent. The city says yes or no, and we tell you.");
$("panel-ads").addEventListener("click", (e) => {
  const b = e.target.closest("[data-apply]");
  if (!b) return;
  if (canVolunteer()) apply(b.dataset.apply);
  else if (data.signedCurrent && !data.available) toast("You are on a break. Turn on \"I am available\" first.");
  else { pending = () => apply(b.dataset.apply); openSign(); }
});

// ---------- Offer your own help ----------
const offerForm = $("offer-form");
const sendOffer = async () => {
  const ok = await act("offer", { kind: offerForm.elements.kind.value, what: $("offer-what").value.trim(), when: $("offer-when").value.trim() },
    `Your offer is with ${data.city}.`);
  if (ok) { offerForm.reset(); showTab($("tab-mine")); }
};
offerForm.addEventListener("input", (e) => { if (e.target.value.trim() && $(`${e.target.id}-error`)) { e.target.removeAttribute("aria-invalid"); $(`${e.target.id}-error`).hidden = true; } });
offerForm.addEventListener("submit", (e) => {
  e.preventDefault();
  const what = $("offer-what"), when = $("offer-when");
  [what, when].forEach((f) => { const bad = !f.value.trim(); f.setAttribute("aria-invalid", String(bad)); $(`${f.id}-error`).hidden = !bad; });
  if (!what.value.trim()) { what.focus(); return; }
  if (!when.value.trim()) { when.focus(); return; }
  if (canVolunteer()) sendOffer();
  else if (data.signedCurrent && !data.available) toast("You are on a break. Turn on \"I am available\" first.");
  else { pending = sendOffer; openSign(); }
});

// ---------- When and where I can help ----------
const DAYS = { sat: "Sat", sun: "Sun", mon: "Mon", tue: "Tue", wed: "Wed", thu: "Thu", fri: "Fri" };
const TIMES = { morning: "Morning", afternoon: "Afternoon", evening: "Evening" };
const profileForm = $("profile-form");
const pick = (name, value, label, on) => `<label class="rs-pick"><input type="checkbox" name="${name}" value="${value}"${on ? " checked" : ""}><span>${esc(label)}</span></label>`;
function renderProfile() {
  const p = data.profile;
  profileForm.elements.work.checked = p?.work ?? true;
  profileForm.elements.lend.checked = p?.lend ?? false;
  $("profile-skills").value = p?.skills ?? "";
  $("pick-days").innerHTML = Object.entries(DAYS).map(([id, name]) => pick("days", id, name, p?.days.includes(id))).join("");
  $("pick-times").innerHTML = Object.entries(TIMES).map(([id, name]) => pick("times", id, name, p?.times.includes(id))).join("");
  $("pick-cities").innerHTML = data.cities.map((c) => pick("cities", c.id, c.name, p ? p.cities.includes(c.id) : c.id === data.cityId)).join("");
}
const picked = (name) => [...profileForm.querySelectorAll(`[name="${name}"]:checked`)].map((box) => box.value);
const saveProfile = async () => {
  const ok = await act("profile", {
    canWork: profileForm.elements.work.checked, canLend: profileForm.elements.lend.checked, skills: $("profile-skills").value.trim(),
    days: picked("days"), times: picked("times"), cities: picked("cities"),
  }, "Saved. The cities you chose can invite you now.");
  if (ok) renderProfile();
};
profileForm.addEventListener("submit", (e) => {
  e.preventDefault();
  const missing = !profileForm.elements.work.checked && !profileForm.elements.lend.checked ? ["Choose what you can give.", profileForm.elements.work]
    : !picked("days").length ? ["Choose at least one day.", $("pick-days").querySelector("input")]
      : !picked("times").length ? ["Choose at least one time of day.", $("pick-times").querySelector("input")]
        : !picked("cities").length ? ["Choose at least one city.", $("pick-cities").querySelector("input")] : null;
  $("profile-error").hidden = !missing;
  if (missing) { $("profile-error").textContent = missing[0]; missing[1].focus(); return; }
  if (data.signedCurrent) saveProfile();
  else { pending = saveProfile; openSign(); }
});

// ---------- My volunteering ----------
const STATUS = { pending: ["", "Waiting for the city"], new: ["", "Waiting for the city"], accepted: ["st--fixed", "Accepted"], declined: ["st--rejected", "Not this time"], withdrawn: ["st--ended", "Taken back"] };
function renderMine() {
  const row = (kind, title, line, note, status, button) => `<li class="rs-card vol-row"><span class="rs-tile">${icon(kind === "work" ? "i-groups" : "i-pin-truck", 24)}</span><div><h3>${esc(title)}</h3><p>${esc(line)}</p>${note ? `<p class="vol-row__note">${esc(note)}</p>` : ""}</div><div class="vol-row__end"><span class="st ${STATUS[status][0]}">${STATUS[status][1]}</span>${button}</div></li>`;
  const back = (attribute, id, title) => `<button class="rs-btn" type="button" ${attribute}="${id}" aria-label="${esc(`Take back: ${title}`)}">Take back</button>`;
  const thanks = (given) => `You gave ${given}. Thank you.`;
  const apps = data.applications.filter((a) => a.status !== "withdrawn");
  const given = [...apps, ...data.offers].filter((x) => x.given).length;
  const part = (title, rows, none) => `<h2 class="rs-h2">${title}</h2><ul class="vol-rows">${rows.join("") || `<li class="rs-card vol-none">${none}</li>`}</ul>`;
  $("mine").innerHTML = (given ? `<div class="vol-thanks"><strong>You helped ${given === 1 ? "once" : `${given} times`}</strong><span>Thank you for your time and your things.</span></div>` : "")
    + part("Ads you joined", apps.map((a) => row(a.kind, a.title, `${a.when}, ${a.city}`, a.given ? thanks(a.given) : a.status === "accepted" ? `Meet at ${a.place}.` : "", a.status, !a.given && a.status !== "declined" ? back("data-withdraw", a.id, a.title) : "")), "Nothing yet. Pick an ad and join.")
    + part("Help you offered", data.offers.map((o) => row(o.kind, o.what, o.when, o.reason || (o.given ? thanks(o.given) : ""), o.status, o.status === "new" ? back("data-withdraw-offer", o.id, o.what) : "")), "Nothing yet.");
}
$("mine").addEventListener("click", (e) => {
  const app = e.target.closest("[data-withdraw]"), offer = e.target.closest("[data-withdraw-offer]");
  if (app) act("withdraw", { applicationId: app.dataset.withdraw }, "Taken back.");
  else if (offer) act("withdraw-offer", { offerId: offer.dataset.withdrawOffer }, "Taken back.");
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
  $("sign-ver").textContent = `Volunteer policy, version ${p.version}`;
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
  $("read-hint").textContent = "You reached the end of the policy. You can sign now.";
  ready();
});
function openSign(again = false) {
  if (!data.policy) { toast("Your city has no volunteer policy yet."); return; }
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
dialog.addEventListener("close", () => { if (dialog.returnValue !== "signed") pending = null; });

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

function renderAll() { renderStatus(); renderCityFilter(); renderAds(); renderMine(); renderPolicyText(); }
renderAll();
renderProfile(); // not part of renderAll: another action must not wipe answers that are not saved yet
const startTab = $(`tab-${new URLSearchParams(location.search).get("tab")}`);
showTab(startTab || $("tab-ads"));
