"use strict";

// Volunteer work (manager). Ads this municipality posts are shown to residents of every city; offers come
// from its own residents. Preview only: changes live in this page and are forgotten on reload.
const V = window.RoadNaVolunteer;
const T = window.RoadNaTenants;
const $ = (id) => document.getElementById(id);
const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
const muni = T?.current()?.id || "irbid";
const self = V.city(muni);
const toastEl = Object.assign(document.createElement("p"), { className: "toast", hidden: true });
toastEl.setAttribute("role", "status");
document.body.append(toastEl);
let toastTimer;
const toast = (m) => { toastEl.textContent = m; toastEl.hidden = false; clearTimeout(toastTimer); toastTimer = setTimeout(() => { toastEl.hidden = true; }, 3600); };

const ads = V.ADS.filter((a) => a.muni === muni).map((a) => ({ ...a, applicants: V.applicantsFor(a).map(([name, city, note], i) => ({ name, city, note, status: a.status === "full" || i === 2 ? "accepted" : "pending" })) }));
const offers = structuredClone(V.OFFERS);
const volunteers = structuredClone(V.VOLUNTEERS);
let version = V.POLICY.version;

// ---------- Figures ----------
function stats() {
  const t = V.totals();
  const resign = volunteers.filter((v) => v.version < version).length;
  $("s-vol").textContent = volunteers.length;
  $("s-vol-note").textContent = resign ? `${resign} must sign version ${version} again` : `All signed version ${version}`;
  $("s-off").textContent = offers.filter((o) => o.status === "new").length;
  $("s-ads").textContent = ads.filter((a) => a.status === "open").length;
  $("s-hours").textContent = `${t.hours.toLocaleString("en")} h`;
  $("s-hours-note").textContent = `Over ${V.DONE.length} jobs, worth about ${t.value.toLocaleString("en")} JOD at crew rates`;
  $("n-offers").textContent = offers.filter((o) => o.status === "new").length;
  $("n-offers").hidden = !offers.some((o) => o.status === "new");
}

// ---------- Tabs ----------
const tabs = [...document.querySelectorAll('.vk-tabs [role="tab"]')];
const showTab = (tab) => tabs.forEach((t) => { const on = t === tab; t.setAttribute("aria-selected", String(on)); t.tabIndex = on ? 0 : -1; $(t.getAttribute("aria-controls")).hidden = !on; });
tabs.forEach((t, i) => {
  t.addEventListener("click", () => showTab(t));
  t.addEventListener("keydown", (e) => { const n = e.key === "ArrowRight" ? 1 : e.key === "ArrowLeft" ? -1 : 0; if (!n) return; e.preventDefault(); const next = tabs[(i + n + tabs.length) % tabs.length]; next.focus(); showTab(next); });
});

// ---------- Ads and who applied ----------
const STATE = { pending: ["chip--submitted", "Waiting"], accepted: ["chip--resolved", "Accepted"], declined: ["chip--critical", "Declined"], new: ["chip--submitted", "New"], linked: ["chip--resolved", "Accepted"] };
function renderAds() {
  $("ads").innerHTML = ads.map((a) => {
    const rows = a.applicants.map((p, i) => {
      const c = V.city(p.city), away = p.city !== muni;
      const act = p.status === "pending"
        ? `<span class="vk-row__act"><button class="btn btn--primary btn--sm" type="button" data-action data-app="${a.id}:${i}:accepted">Accept</button><button class="btn btn--outline btn--sm" type="button" data-action data-app="${a.id}:${i}:declined">Decline</button></span>`
        : `<span class="chip ${STATE[p.status][0]}">${STATE[p.status][1]}</span>`;
      return `<li class="vk-row"><span class="vk-who"><strong>${esc(p.name)}</strong><small><span class="vk-code">${c.code}</span>${esc(c.name)}${away ? ' <em class="vk-away">another city</em>' : ""}</small></span><span class="vk-row__note">${esc(p.note || "")}</span>${act}</li>`;
    }).join("");
    const taken = a.applicants.filter((p) => p.status === "accepted").length;
    return `<li class="vk-ad vk-ad--${a.kind}">
      <header class="vk-ad__head"><div><span class="vk-kind vk-kind--${a.kind}">${V.HELP[a.kind].short}</span><h3>${esc(a.title)}</h3><p>${esc(a.when)} · ${esc(a.place)} · <span class="mono">${a.id}</span></p></div>
      <span class="vk-ad__spots"><strong>${Math.max(taken, a.filled)}</strong> of ${a.spots} places</span></header>
      <p class="vk-ad__bring">${esc(a.bring)}</p>
      <h4 class="vk-ad__sub">Applicants</h4><ul class="vk-rows">${rows || '<li class="vk-empty">No one has applied yet.</li>'}</ul></li>`;
  }).join("") || '<li class="vk-empty">No ads yet. Post one and residents of every city will see it.</li>';
}
$("ads").addEventListener("click", (e) => {
  const b = e.target.closest("[data-app]");
  if (!b) return;
  const [id, i, status] = b.dataset.app.split(":");
  const ad = ads.find((a) => a.id === id), p = ad.applicants[Number(i)];
  p.status = status;
  renderAds();
  toast(`${p.name} ${status === "accepted" ? "accepted. They are told where and when to meet." : "declined. They are told, kindly."}`);
});

// Post a new ad (shown to residents of every city)
const post = $("post-form");
$("post-open").addEventListener("click", () => { showTab($("tab-ads")); post.hidden = false; $("p-title").focus(); });
$("post-cancel").addEventListener("click", () => { post.hidden = true; post.reset(); });
post.addEventListener("submit", (e) => {
  e.preventDefault();
  const req = ["p-title", "p-when", "p-place", "p-spots"].map($);
  const bad = req.find((f) => !f.value.trim() || (f.type === "number" && Number(f.value) < 1));
  req.forEach((f) => f.setAttribute("aria-invalid", String(f === bad)));
  if (bad) { bad.focus(); toast("Fill in the highlighted field."); return; }
  const id = `VA-${self.code}-${String(30 + ads.length).padStart(3, "0")}`;
  ads.unshift({ id, muni, kind: $("p-kind").value, title: $("p-title").value.trim(), when: $("p-when").value.trim(), place: $("p-place").value.trim(), spots: Number($("p-spots").value), filled: 0, bring: $("p-bring").value.trim() || "Nothing special.", status: "open", applicants: [] });
  post.hidden = true; post.reset();
  renderAds(); stats();
  toast(`Ad ${id} published. Residents in every city can now apply.`);
});

// ---------- Offers from this municipality's residents ----------
function renderOffers() {
  const options = ads.filter((a) => a.status === "open" || a.status === "full").map((a) => `<option value="${a.id}">${esc(a.title)}</option>`).join("");
  $("offers").innerHTML = offers.map((o) => {
    const decided = o.status !== "new";
    const linked = o.link && (ads.find((a) => a.id === o.link)?.title || o.link);
    const result = o.status === "accepted" ? `<p class="vk-offer__result">Accepted${linked ? ` and linked to <strong>${esc(linked)}</strong>` : ""}.</p>`
      : o.status === "declined" ? `<p class="vk-offer__result vk-offer__result--no">Declined: ${esc(o.reason)}</p>` : "";
    return `<li class="vk-offer vk-offer--${o.kind}" data-id="${o.id}">
      <div class="vk-offer__main"><span class="vk-kind vk-kind--${o.kind}">${V.HELP[o.kind].label}</span><h3>${esc(o.what)}</h3>
      <p>${esc(o.from)} · ${esc(o.area)} · free ${esc(o.when.toLowerCase())} · sent ${esc(o.sent)} · <span class="mono">${o.id}</span></p>${result}</div>
      ${decided ? `<span class="chip ${STATE[o.status][0]}">${STATE[o.status][1]}</span>` : `<div class="vk-offer__decide">
        <label class="vk-link"><span>Use it for</span><select class="input" data-link><option value="">Choose an ad or a report</option><optgroup label="Your volunteer ads">${options}</optgroup><option value="report">A report (type its number)</option></select></label>
        <input class="input vk-report" type="text" placeholder="RN-2025-0431" aria-label="Report number" data-report hidden>
        <span class="vk-offer__btns"><button class="btn btn--primary btn--sm" type="button" data-action data-accept>Accept</button><button class="btn btn--outline btn--sm" type="button" data-action data-decline>Decline</button></span>
        <div class="vk-reason" data-reason-box hidden><label class="sr-only" for="r-${o.id}">Reason for declining</label><input class="input" id="r-${o.id}" type="text" placeholder="Tell them why, kindly" data-reason><button class="btn btn--outline btn--sm" type="button" data-action data-send-decline>Send</button></div>
      </div>`}</li>`;
  }).join("");
}
$("offers").addEventListener("change", (e) => {
  if (e.target.matches("[data-link]")) e.target.closest(".vk-offer").querySelector("[data-report]").hidden = e.target.value !== "report";
});
$("offers").addEventListener("click", (e) => {
  const card = e.target.closest(".vk-offer");
  if (!card) return;
  const o = offers.find((x) => x.id === card.dataset.id);
  if (e.target.closest("[data-accept]")) {
    const sel = card.querySelector("[data-link]"), rep = card.querySelector("[data-report]");
    if (!sel.value) { sel.focus(); toast("Choose the ad or report this help is for."); return; }
    if (sel.value === "report" && !/^[A-Z]{2}-\d{4}-\d{4}$/i.test(rep.value.trim())) { rep.focus(); toast("Type a report number such as RN-2025-0431."); return; }
    o.status = "accepted"; o.link = sel.value === "report" ? rep.value.trim().toUpperCase() : sel.value;
    renderOffers(); stats();
    toast(`${o.from}'s offer accepted. They are told what it is for and who will contact them.`);
  } else if (e.target.closest("[data-decline]")) {
    const box = card.querySelector("[data-reason-box]"); box.hidden = false; box.querySelector("input").focus();
  } else if (e.target.closest("[data-send-decline]")) {
    const r = card.querySelector("[data-reason]");
    if (!r.value.trim()) { r.focus(); toast("Add a short reason, so they know why."); return; }
    o.status = "declined"; o.reason = r.value.trim();
    renderOffers(); stats();
    toast(`${o.from} is told the offer was declined, with your reason.`);
  }
});

// ---------- Volunteers ----------
function renderVolunteers() {
  $("vols").innerHTML = volunteers.map((v) => `<tr><td><strong>${esc(v.name)}</strong></td><td>${esc(v.area)}</td><td>${v.help.map((h) => `<span class="vk-kind vk-kind--${h}">${V.HELP[h].short}</span>`).join(" ")}</td><td>${esc(v.skills)}</td>
    <td>${v.version >= version ? `<span class="chip chip--resolved">Signed v${version}</span>` : `<span class="chip chip--progress">Must sign v${version}</span>`}</td></tr>`).join("");
}

// ---------- Policy ----------
function renderPolicy() {
  $("pol-ver").textContent = `Version ${version}`;
  $("pol-updated").textContent = version === V.POLICY.version ? `Published ${V.POLICY.updated}. ${V.POLICY.changes}` : "Published today. Every volunteer is asked to read and sign it again.";
  $("pol-list").innerHTML = V.POLICY.sections.map(([h, t]) => `<li><strong>${esc(h)}</strong><span>${esc(t)}</span></li>`).join("");
}
$("pol-new").addEventListener("click", () => { $("pol-box").hidden = false; $("pol-what").focus(); });
$("pol-cancel").addEventListener("click", () => { $("pol-box").hidden = true; });
$("pol-publish").addEventListener("click", () => {
  if (!$("pol-what").value.trim()) { $("pol-what").focus(); toast("Say what changed, so volunteers know what to read."); return; }
  version += 1; $("pol-box").hidden = true; $("pol-what").value = "";
  renderPolicy(); renderVolunteers(); stats();
  toast(`Version ${version} published. ${volunteers.length} volunteers must read and sign it before volunteering again.`);
});

$("self-name").textContent = self.name;
stats(); renderAds(); renderOffers(); renderVolunteers(); renderPolicy();
const startTab = new URLSearchParams(location.search).get("tab");
if (startTab && $(`tab-${startTab}`)) showTab($(`tab-${startTab}`));
// From Community votes: "Post a volunteer ad" arrives with the proposal's title
const from = new URLSearchParams(location.search).get("title");
if (from) { post.hidden = false; $("p-title").value = from; $("p-when").focus(); }
