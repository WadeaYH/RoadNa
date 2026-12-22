"use strict";

// Volunteer work for residents. The page arrives with its data in #vol-data; every action is a small POST to
// /resident/volunteer/<action>, after which the page asks /resident/volunteer/board for fresh data and draws it again.
const { post, toast, esc } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const HELP = { work: { short: "Work" }, resources: { short: "Resources" } };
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
  const box = $("vol-status");
  const title = $("status-title"), text = $("status-text"), open = $("sign-open"), row = $("avail-row");
  const p = data.policy;
  box.dataset.state = !data.signedVersion ? "new" : data.signedCurrent ? (data.available ? "on" : "paused") : "resign";
  if (!p) {
    title.textContent = "Volunteering is not open yet";
    text.textContent = `${data.city} has not published a volunteer policy yet. Check back soon.`;
    open.hidden = true; row.hidden = true;
  } else if (!data.signedVersion) {
    title.textContent = "Become a volunteer";
    text.textContent = "Read the volunteer policy and sign it once. Then you can apply to ads in any city and offer your own help.";
    open.textContent = "Read and sign the policy"; open.hidden = false; row.hidden = true;
  } else if (!data.signedCurrent) {
    title.textContent = "The volunteer policy changed";
    text.textContent = `${p.changes || ""} Read and sign version ${p.version} to keep volunteering. You signed version ${data.signedVersion} on ${data.signedOn}.`;
    open.textContent = `Read and sign version ${p.version}`; open.hidden = false; row.hidden = true;
  } else {
    title.textContent = data.available ? "You are available for volunteer work" : "Volunteering is paused";
    text.textContent = data.available ? `Policy version ${p.version} signed on ${data.signedOn}. Apply to ads in any city, or offer your own help.` : "Municipalities will not see you as available. Turn it back on whenever you like.";
    open.hidden = true; row.hidden = false;
    $("avail").checked = data.available;
  }
}
$("avail").addEventListener("change", (e) => act("available", { on: e.target.checked }, e.target.checked ? "You are available again." : "Volunteering paused. Your signature stays valid."));

// ---------- Tabs ----------
const tabs = [...document.querySelectorAll('.vol-tabs [role="tab"]')];
const showTab = (tab) => tabs.forEach((t) => { const on = t === tab; t.setAttribute("aria-selected", String(on)); t.tabIndex = on ? 0 : -1; $(t.getAttribute("aria-controls")).hidden = !on; });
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
function renderAds() {
  const list = data.ads.filter((a) => (cityFilter.value === "all" || String(a.cityId) === cityFilter.value) && (kindFilter.value === "all" || a.kind === kindFilter.value));
  $("n-ads").textContent = data.ads.length;
  $("ads").innerHTML = list.map((a) => {
    const app = applied(a.id);
    const action = app?.status === "accepted" ? '<span class="chip chip--resolved">You are in</span>'
      : app ? `<span class="chip chip--submitted">Applied · ${esc(a.city)} will reply</span>`
        : a.full ? '<button class="btn btn--outline btn--sm" type="button" disabled>All places taken</button>'
          : `<button class="btn btn--primary btn--sm" type="button" data-apply="${a.id}">Apply</button>`;
    const pct = Math.min(100, Math.round((a.filled / a.spots) * 100));
    return `<li class="vol-ad vol-ad--${a.kind}">
      <div class="vol-ad__top"><span class="vol-city"><span class="vol-city__code">${esc(a.cityCode)}</span>${esc(a.city)}${a.cityId === data.cityId ? " · your city" : ""}</span><span class="vol-kind vol-kind--${a.kind}">${HELP[a.kind].short}</span></div>
      <h3 class="vol-ad__title">${esc(a.title)}</h3>
      <dl class="vol-ad__facts"><div><dt>When</dt><dd>${esc(a.when)}</dd></div><div><dt>Where</dt><dd>${esc(a.place)}</dd></div>${a.details ? `<div><dt>${a.kind === "work" ? "Bring" : "Needed"}</dt><dd>${esc(a.details)}</dd></div>` : ""}</dl>
      <div class="vol-ad__foot"><div class="vol-spots"><span class="vol-spots__bar" role="img" aria-label="${a.filled} of ${a.spots} places taken"><i data-w="${pct}"></i></span><small>${a.filled} of ${a.spots} places taken</small></div>${action}</div>
    </li>`;
  }).join("") || '<li class="vol-empty">No ads match these filters. Try all cities.</li>';
  $("ads").querySelectorAll("[data-w]").forEach((el) => el.style.setProperty("--w", `${el.dataset.w}%`));
}
cityFilter.addEventListener("change", renderAds);
kindFilter.addEventListener("change", renderAds);
const apply = (adId) => act("apply", { adId }, "Applied. The city will accept or decline, and you will be told.");
$("ads").addEventListener("click", (e) => {
  const b = e.target.closest("[data-apply]");
  if (!b) return;
  if (canVolunteer()) apply(b.dataset.apply);
  else if (data.signedCurrent && !data.available) toast("Turn volunteering back on to apply.");
  else { pending = () => apply(b.dataset.apply); openSign(); }
});

// ---------- Offer your own help ----------
const offerForm = $("offer-form");
const sendOffer = async () => {
  const ok = await act("offer", { kind: offerForm.elements.kind.value, what: $("offer-what").value.trim(), when: $("offer-when").value.trim() },
    `Offer sent to ${data.city}. The manager will accept it or tell you why not.`);
  if (ok) { offerForm.reset(); showTab($("tab-mine")); }
};
offerForm.addEventListener("submit", (e) => {
  e.preventDefault();
  const what = $("offer-what"), when = $("offer-when");
  [what, when].forEach((f) => { const bad = !f.value.trim(); f.setAttribute("aria-invalid", String(bad)); $(`${f.id}-error`).hidden = !bad; });
  if (!what.value.trim()) { what.focus(); return; }
  if (!when.value.trim()) { when.focus(); return; }
  if (canVolunteer()) sendOffer();
  else if (data.signedCurrent && !data.available) toast("Turn volunteering back on to send an offer.");
  else { pending = sendOffer; openSign(); }
});

// ---------- When and where I can help ----------
const DAYS = { sun: "Sunday", mon: "Monday", tue: "Tuesday", wed: "Wednesday", thu: "Thursday", fri: "Friday", sat: "Saturday" };
const TIMES = { morning: "Morning", afternoon: "Afternoon", evening: "Evening" };
const profileForm = $("profile-form");
const pick = (name, value, label, on) => `<label class="vol-pick"><input type="checkbox" name="${name}" value="${value}"${on ? " checked" : ""}><span>${esc(label)}</span></label>`;
function renderProfile() {
  const p = data.profile;
  profileForm.elements.work.checked = p?.work ?? true;
  profileForm.elements.lend.checked = p?.lend ?? false;
  $("profile-skills").value = p?.skills ?? "";
  $("pick-days").innerHTML = Object.entries(DAYS).map(([id, name]) => pick("days", id, name, p?.days.includes(id))).join("");
  $("pick-times").innerHTML = Object.entries(TIMES).map(([id, name]) => pick("times", id, name, p?.times.includes(id))).join("");
  $("pick-cities").innerHTML = data.cities.map((c) => pick("cities", c.id, c.id === data.cityId ? `${c.name} (your city)` : c.name, p ? p.cities.includes(c.id) : c.id === data.cityId)).join("");
}
const picked = (name) => [...profileForm.querySelectorAll(`[name="${name}"]:checked`)].map((box) => box.value);
const saveProfile = async () => {
  const ok = await act("profile", {
    canWork: profileForm.elements.work.checked, canLend: profileForm.elements.lend.checked, skills: $("profile-skills").value.trim(),
    days: picked("days"), times: picked("times"), cities: picked("cities"),
  }, "Saved. The municipalities you chose can now invite you.");
  if (ok) renderProfile();
};
profileForm.addEventListener("submit", (e) => {
  e.preventDefault();
  const missing = !profileForm.elements.work.checked && !profileForm.elements.lend.checked ? ["Choose how you can help.", profileForm.elements.work]
    : !picked("days").length ? ["Choose at least one day.", $("pick-days").querySelector("input")]
      : !picked("times").length ? ["Choose at least one time of day.", $("pick-times").querySelector("input")]
        : !picked("cities").length ? ["Choose at least one municipality.", $("pick-cities").querySelector("input")] : null;
  $("profile-error").hidden = !missing;
  if (missing) { $("profile-error").textContent = missing[0]; missing[1].focus(); return; }
  if (data.signedCurrent) saveProfile();
  else { pending = saveProfile; openSign(); }
});

// ---------- My volunteering ----------
const STATUS = { pending: ["chip--submitted", "Waiting for reply"], accepted: ["chip--resolved", "Accepted"], declined: ["chip--critical", "Declined"], new: ["chip--submitted", "Sent, waiting for review"], withdrawn: ["chip--critical", "Withdrawn"] };
function renderMine() {
  const apps = data.applications.filter((a) => a.status !== "withdrawn").map((a) => {
    const [cls, label] = STATUS[a.status];
    const note = a.given ? `You gave ${a.given}. Thank you.` : a.status === "accepted" ? `Meet at ${a.place}, ${a.when}.` : a.status === "pending" ? `${a.city} will reply before the day.` : "";
    const withdraw = !a.given && (a.status === "pending" || a.status === "accepted") ? `<button class="btn btn--outline btn--sm" type="button" data-withdraw="${a.id}">Withdraw</button>` : "";
    return `<li class="vol-mine__item"><span class="vol-kind vol-kind--${a.kind}">${HELP[a.kind].short}</span><div><h3>${esc(a.title)}</h3><p>${esc(a.city)} · ${esc(a.when)}</p>${note ? `<p class="vol-mine__note">${esc(note)}</p>` : ""}</div><span class="chip ${cls}">${label}</span>${withdraw}</li>`;
  }).join("");
  const offers = data.offers.map((o) => {
    const [cls, label] = STATUS[o.status];
    const withdraw = o.status === "new" ? `<button class="btn btn--outline btn--sm" type="button" data-withdraw-offer="${o.id}">Withdraw</button>` : "";
    return `<li class="vol-mine__item"><span class="vol-kind vol-kind--${o.kind}">${HELP[o.kind].short}</span><div><h3>${esc(o.what)}</h3><p>Offer to ${esc(data.city)} · ${esc(o.when)}</p>${o.reason || o.given ? `<p class="vol-mine__note">${esc(o.reason || `You gave ${o.given}. Thank you.`)}</p>` : ""}</div><span class="chip ${cls}">${label}</span>${withdraw}</li>`;
  }).join("");
  $("mine").innerHTML = `<h2 class="vol-mine__head">Ads you applied to</h2><ul class="vol-mine__list">${apps || '<li class="vol-empty">No applications yet.</li>'}</ul>`
    + `<h2 class="vol-mine__head">Help you offered</h2><ul class="vol-mine__list">${offers || '<li class="vol-empty">No offers yet.</li>'}</ul>`;
}
$("mine").addEventListener("click", (e) => {
  const app = e.target.closest("[data-withdraw]"), offer = e.target.closest("[data-withdraw-offer]");
  if (app) act("withdraw", { applicationId: app.dataset.withdraw }, "Application withdrawn.");
  else if (offer) act("withdraw-offer", { offerId: offer.dataset.withdrawOffer }, "Offer withdrawn.");
});

// ---------- Read, agree and sign ----------
const dialog = $("sign-dialog"), policy = $("policy"), agree = $("agree"), signBtn = $("sign-btn"), pad = $("pad");
// The text is one block: paragraphs are separated by a blank line; a paragraph's first line is its rule name when it has more lines.
function renderPolicyText() {
  const p = data.policy;
  if (!p) return;
  policy.innerHTML = p.body.split(/\r?\n\s*\r?\n/).map((part, i) => {
    const lines = part.trim().split(/\r?\n/);
    return lines.length > 1 ? `<section><h3>${i + 1}. ${esc(lines[0])}</h3><p>${esc(lines.slice(1).join(" "))}</p></section>` : `<section><p>${esc(lines[0])}</p></section>`;
  }).join("") + '<p class="vol-policy__end">End of the policy.</p>';
  $("sign-ver").textContent = `Volunteer policy · version ${p.version} · ${p.published}`;
}
$("pad-date").textContent = new Date().toLocaleDateString("en", { month: "short", day: "numeric", year: "numeric" });
$("pad-name").textContent = data.name;
let read = false, strokes = 0, typed = false;
const ready = () => { signBtn.disabled = !(read && agree.checked && strokes > 0); };
policy.addEventListener("scroll", () => {
  if (read || policy.scrollTop + policy.clientHeight < policy.scrollHeight - 12) return;
  read = true; agree.disabled = false;
  $("read-hint").textContent = "You reached the end. Tick the box and sign below.";
  ready();
});
agree.addEventListener("change", ready);
function openSign() {
  if (!data.policy) { toast("Your city has not published a volunteer policy yet."); return; }
  $("sign-changes").hidden = !data.signedVersion || data.signedCurrent || !data.policy.changes;
  $("sign-changes").textContent = data.policy.changes || "";
  agree.checked = false;
  dialog.showModal();
  // Measured once the dialog is open: a short policy that needs no scrolling counts as read
  policy.scrollTop = 0;
  read = policy.scrollHeight <= policy.clientHeight + 12; agree.disabled = !read;
  $("read-hint").textContent = read ? "Tick the box and sign below." : "Scroll to the end of the policy to continue.";
  sizePad();
  clearPad();
  ready();
}
$("sign-open").addEventListener("click", () => { pending = null; openSign(); });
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
  ctx.fillText(data.name, 18, r.height / 2);
  strokes = 1; typed = true; pad.classList.add("is-signed"); ready();
  toast("Your name was signed as typed. Drawing it is optional.");
});
signBtn.addEventListener("click", async () => {
  // A drawn signature is sent as a picture; a typed one is sent as the name only.
  const ok = await act("sign", typed ? { typedName: data.name } : { picture: pad.toDataURL("image/png") }, `Signed version ${data.policy.version}. You are available for volunteer work.`);
  if (!ok) return;
  dialog.close("signed");
  const next = pending; pending = null;
  if (next) setTimeout(next, 400);
});

function renderAll() { renderStatus(); renderCityFilter(); renderAds(); renderMine(); renderPolicyText(); }
renderAll();
renderProfile(); // not part of renderAll: another action must not wipe answers that are not saved yet
const startTab = $(`tab-${new URLSearchParams(location.search).get("tab")}`);
if (startTab) showTab(startTab);
