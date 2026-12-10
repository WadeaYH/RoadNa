"use strict";

// Volunteer work for residents (preview). The data comes from shared/volunteer-data.js; everything you do
// here changes only this page and is forgotten on reload. ASP.NET will keep signatures, applications and offers.
const V = window.RoadNaVolunteer;
const $ = (id) => document.getElementById(id);
const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
const me = structuredClone(V.ME);
const home = V.city(me.city);
const TODAY = "Nov 6, 2026";
let pending = null; // what to do after signing (apply to an ad, send an offer)

const toastEl = $("toast");
let toastTimer;
const toast = (text) => { toastEl.textContent = text; toastEl.hidden = false; clearTimeout(toastTimer); toastTimer = setTimeout(() => { toastEl.hidden = true; }, 3600); };
const signedNow = () => me.signedVersion === V.POLICY.version;
const canVolunteer = () => signedNow() && me.available;

// ---------- Your status ----------
function renderStatus() {
  const box = $("vol-status");
  const title = $("status-title"), text = $("status-text"), open = $("sign-open"), row = $("avail-row");
  box.dataset.state = !me.signedVersion ? "new" : signedNow() ? (me.available ? "on" : "paused") : "resign";
  if (!me.signedVersion) {
    title.textContent = "Become a volunteer";
    text.textContent = "Read the volunteer policy and sign it once. Then you can apply to ads in any city and offer your own help.";
    open.textContent = "Read and sign the policy"; open.hidden = false; row.hidden = true;
  } else if (!signedNow()) {
    title.textContent = "The volunteer policy changed";
    text.textContent = `${V.POLICY.changes} Read and sign version ${V.POLICY.version} to keep volunteering. You signed version ${me.signedVersion} on ${me.signedOn}.`;
    open.textContent = `Read and sign version ${V.POLICY.version}`; open.hidden = false; row.hidden = true;
  } else {
    title.textContent = me.available ? "You are available for volunteer work" : "Volunteering is paused";
    text.textContent = me.available ? `Policy version ${V.POLICY.version} signed on ${me.signedOn}. Apply to ads in any city, or offer your own help.` : "Municipalities will not see you as available. Turn it back on whenever you like.";
    open.hidden = true; row.hidden = false;
    $("avail").checked = me.available;
  }
}
$("avail").addEventListener("change", (e) => { me.available = e.target.checked; renderStatus(); renderAds(); toast(me.available ? "You are available again." : "Volunteering paused. Your signature stays valid."); });

// ---------- Tabs ----------
const tabs = [...document.querySelectorAll('.vol-tabs [role="tab"]')];
const showTab = (tab) => {
  tabs.forEach((t) => {
    const on = t === tab;
    t.setAttribute("aria-selected", String(on));
    t.tabIndex = on ? 0 : -1;
    $(t.getAttribute("aria-controls")).hidden = !on;
  });
};
tabs.forEach((t, i) => {
  t.addEventListener("click", () => showTab(t));
  t.addEventListener("keydown", (e) => {
    const n = e.key === "ArrowRight" ? 1 : e.key === "ArrowLeft" ? -1 : 0;
    if (!n) return;
    e.preventDefault();
    const next = tabs[(i + n + tabs.length) % tabs.length];
    next.focus(); showTab(next);
  });
});

// ---------- Ads from every city ----------
const cityFilter = $("f-city"), kindFilter = $("f-kind");
cityFilter.innerHTML = `<option value="all">All cities</option><option value="${me.city}">${esc(home.name)} (your city)</option>`
  + Object.entries(V.CITIES).filter(([id]) => id !== me.city).map(([id, c]) => `<option value="${id}">${esc(c.name)}</option>`).join("");
const applied = (id) => me.applications.find((a) => a.ad === id);
function renderAds() {
  const list = V.ADS.filter((a) => (cityFilter.value === "all" || a.muni === cityFilter.value) && (kindFilter.value === "all" || a.kind === kindFilter.value));
  $("n-ads").textContent = V.ADS.filter((a) => a.status === "open").length;
  $("ads").innerHTML = list.map((a) => {
    const c = V.city(a.muni), app = applied(a.id), full = a.filled >= a.spots;
    const action = app?.status === "accepted" ? '<span class="chip chip--resolved">You are in</span>'
      : app ? `<span class="chip chip--submitted">Applied · ${esc(c.name)} will reply</span>`
        : full ? '<button class="btn btn--outline btn--sm" type="button" disabled>All places taken</button>'
          : `<button class="btn btn--primary btn--sm" type="button" data-apply="${a.id}">Apply</button>`;
    return `<li class="vol-ad vol-ad--${a.kind}">
      <div class="vol-ad__top"><span class="vol-city"><span class="vol-city__code">${c.code}</span>${esc(c.name)}${a.muni === me.city ? " · your city" : ""}</span><span class="vol-kind vol-kind--${a.kind}">${V.HELP[a.kind].short}</span></div>
      <h3 class="vol-ad__title">${esc(a.title)}</h3>
      <dl class="vol-ad__facts"><div><dt>When</dt><dd>${esc(a.when)}</dd></div><div><dt>Where</dt><dd>${esc(a.place)}</dd></div><div><dt>${a.kind === "work" ? "Bring" : "Needed"}</dt><dd>${esc(a.bring)}</dd></div></dl>
      <div class="vol-ad__foot"><div class="vol-spots"><span class="vol-spots__bar" role="img" aria-label="${a.filled} of ${a.spots} places taken"><i data-w="${Math.round((a.filled / a.spots) * 100)}"></i></span><small>${a.filled} of ${a.spots} places taken</small></div>${action}</div>
    </li>`;
  }).join("") || '<li class="vol-empty">No ads match these filters. Try all cities.</li>';
  $("ads").querySelectorAll("[data-w]").forEach((el) => el.style.setProperty("--w", `${el.dataset.w}%`));
}
cityFilter.addEventListener("change", renderAds);
kindFilter.addEventListener("change", renderAds);
const apply = (id) => {
  const a = V.ad(id), c = V.city(a.muni);
  me.applications.unshift({ ad: id, status: "pending", note: `${c.name} will reply before the day.` });
  renderAds(); renderMine();
  toast(`Applied to "${a.title}". ${c.name} will accept or decline, and you will be told.`);
};
$("ads").addEventListener("click", (e) => {
  const b = e.target.closest("[data-apply]");
  if (!b) return;
  if (canVolunteer()) apply(b.dataset.apply);
  else if (signedNow() && !me.available) toast("Turn volunteering back on to apply.");
  else { pending = () => apply(b.dataset.apply); openSign(); }
});

// ---------- Offer your own help ----------
$("offer-to").textContent = home.name;
const offerForm = $("offer-form");
const sendOffer = () => {
  const kind = offerForm.elements.kind.value;
  me.offers.unshift({ id: `OF-${String(32 + me.offers.length).padStart(3, "0")}`, kind, what: $("offer-what").value.trim(), when: $("offer-when").value.trim(), status: "sent" });
  offerForm.reset();
  renderMine();
  showTab($("tab-mine"));
  toast(`Offer sent to ${home.name}. The manager will accept it or tell you why not.`);
};
offerForm.addEventListener("submit", (e) => {
  e.preventDefault();
  const what = $("offer-what"), when = $("offer-when");
  [what, when].forEach((f) => { const bad = !f.value.trim(); f.setAttribute("aria-invalid", String(bad)); $(`${f.id}-error`).hidden = !bad; });
  if (!what.value.trim()) { what.focus(); return; }
  if (!when.value.trim()) { when.focus(); return; }
  if (canVolunteer()) sendOffer();
  else if (signedNow() && !me.available) toast("Turn volunteering back on to send an offer.");
  else { pending = sendOffer; openSign(); }
});

// ---------- My volunteering ----------
const STATUS = { pending: ["chip--submitted", "Waiting for reply"], accepted: ["chip--resolved", "Accepted"], declined: ["chip--critical", "Declined"], sent: ["chip--submitted", "Sent, waiting for review"] };
function renderMine() {
  const apps = me.applications.map((a) => {
    const ad = V.ad(a.ad), c = V.city(ad.muni), [cls, label] = STATUS[a.status];
    return `<li class="vol-mine__item"><span class="vol-kind vol-kind--${ad.kind}">${V.HELP[ad.kind].short}</span><div><h3>${esc(ad.title)}</h3><p>${esc(c.name)} · ${esc(ad.when)}</p>${a.note ? `<p class="vol-mine__note">${esc(a.note)}</p>` : ""}</div><span class="chip ${cls}">${label}</span></li>`;
  }).join("");
  const offers = me.offers.map((o) => {
    const [cls, label] = STATUS[o.status];
    return `<li class="vol-mine__item"><span class="vol-kind vol-kind--${o.kind}">${V.HELP[o.kind].short}</span><div><h3>${esc(o.what)}</h3><p>Offer ${o.id} to ${esc(home.name)} · ${esc(o.when)}</p>${o.reply ? `<p class="vol-mine__note">${esc(o.reply)}</p>` : ""}</div><span class="chip ${cls}">${label}</span></li>`;
  }).join("");
  $("mine").innerHTML = `<h2 class="vol-mine__head">Ads you applied to</h2><ul class="vol-mine__list">${apps || '<li class="vol-empty">No applications yet.</li>'}</ul>`
    + `<h2 class="vol-mine__head">Help you offered</h2><ul class="vol-mine__list">${offers || '<li class="vol-empty">No offers yet.</li>'}</ul>`;
}

// ---------- Read, agree and sign ----------
const dialog = $("sign-dialog"), policy = $("policy"), agree = $("agree"), signBtn = $("sign-btn"), pad = $("pad");
policy.innerHTML = V.POLICY.sections.map(([h, t], i) => `<section><h3>${i + 1}. ${esc(h)}</h3><p>${esc(t)}</p></section>`).join("")
  + '<p class="vol-policy__end">End of the policy.</p>';
$("sign-ver").textContent = `Volunteer policy · version ${V.POLICY.version} · ${V.POLICY.updated}`;
$("pad-date").textContent = TODAY;
$("pad-name").textContent = me.name;
let read = false, strokes = 0;
const ready = () => { signBtn.disabled = !(read && agree.checked && strokes > 0); };
policy.addEventListener("scroll", () => {
  if (read || policy.scrollTop + policy.clientHeight < policy.scrollHeight - 12) return;
  read = true; agree.disabled = false;
  $("read-hint").textContent = "You reached the end. Tick the box and sign below.";
  ready();
});
agree.addEventListener("change", ready);
function openSign() {
  $("sign-changes").hidden = !me.signedVersion || signedNow();
  $("sign-changes").textContent = V.POLICY.changes;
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
function clearPad() { ctx.clearRect(0, 0, pad.width, pad.height); strokes = 0; pad.classList.remove("is-signed"); ready(); }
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
  ctx.fillText(me.name, 18, r.height / 2);
  strokes = 1; pad.classList.add("is-signed"); ready();
  toast("Your name was signed as typed. Drawing it is optional.");
});
signBtn.addEventListener("click", () => {
  me.signedVersion = V.POLICY.version; me.signedOn = TODAY; me.available = true;
  dialog.close("signed");
  renderStatus(); renderAds();
  const next = pending; pending = null;
  toast(`Signed version ${V.POLICY.version}. You are available for volunteer work.`);
  if (next) setTimeout(next, 400);
});

renderStatus(); renderAds(); renderMine();
if (new URLSearchParams(location.search).get("tab") === "mine") showTab($("tab-mine"));
