"use strict";

// Volunteer work (manager). The page arrives with its data in #vol-data; every action is a small POST to
// /admin/volunteers/<action>, after which the page asks /admin/volunteers/board for fresh data and draws it again.
const { post, toast, esc } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const HELP = { work: { label: "Work support", short: "Work" }, resources: { label: "Resources support", short: "Resources" } };
const STATE = { pending: ["chip--submitted", "Waiting"], accepted: ["chip--resolved", "Accepted"], declined: ["chip--critical", "Declined"], new: ["chip--submitted", "New"], withdrawn: ["chip--critical", "Withdrawn"] };
let data = JSON.parse($("vol-data").textContent);
const canChange = () => data.canChange;

async function act(action, values, message) {
  const result = await post(`/admin/volunteers/${action}`, values);
  if (!result.ok) return false;
  data = await (await fetch("/admin/volunteers/board", { credentials: "same-origin" })).json();
  renderAll();
  if (message) toast(message);
  return true;
}

// ---------- Figures ----------
function stats() {
  const resign = data.volunteers.filter((v) => !v.signed).length;
  const newOffers = data.offers.filter((o) => o.status === "new").length;
  $("s-vol").textContent = data.volunteers.filter((v) => v.signed).length;
  $("s-vol-note").textContent = !data.policy ? "No policy published yet" : resign ? `${resign} must sign version ${data.policy.version} again` : `All signed version ${data.policy.version}`;
  $("s-off").textContent = newOffers;
  $("s-ads").textContent = data.ads.filter((a) => a.open).length;
  $("s-hours").textContent = `${Number(data.help.hours).toLocaleString("en")} h`;
  $("s-hours-note").textContent = `${data.help.people} people over ${data.help.jobs} jobs this year`;
  $("n-offers").textContent = newOffers;
  $("n-offers").hidden = newOffers === 0;
}

// ---------- Tabs ----------
const tabs = [...document.querySelectorAll('.vk-tabs [role="tab"]')];
const showTab = (tab) => tabs.forEach((t) => { const on = t === tab; t.setAttribute("aria-selected", String(on)); t.tabIndex = on ? 0 : -1; $(t.getAttribute("aria-controls")).hidden = !on; });
tabs.forEach((t, i) => {
  t.addEventListener("click", () => showTab(t));
  t.addEventListener("keydown", (e) => { const n = e.key === "ArrowRight" ? 1 : e.key === "ArrowLeft" ? -1 : 0; if (!n) return; e.preventDefault(); const next = tabs[(i + n + tabs.length) % tabs.length]; next.focus(); showTab(next); });
});

// ---------- Ads and who applied ----------
function renderAds() {
  $("ads").innerHTML = data.ads.map((a) => {
    const rows = a.applicants.map((p) => {
      let act = `<span class="chip ${STATE[p.status]?.[0] ?? ""}">${STATE[p.status]?.[1] ?? esc(p.status)}</span>`;
      if (p.status === "pending" && canChange()) act = `<span class="vk-row__act"><button class="btn btn--primary btn--sm" type="button" data-accept="${p.id}">Accept</button><button class="btn btn--outline btn--sm" type="button" data-decline="${p.id}">Decline</button></span>`;
      else if (p.status === "accepted" && a.started && canChange()) act = `<span class="vk-row__act"><input class="input" type="number" min="0.5" max="24" step="0.5" value="${p.hours ?? ""}" placeholder="Hours" aria-label="Hours ${esc(p.name)} gave" data-hours-input="${p.id}"><button class="btn btn--outline btn--sm" type="button" data-hours="${p.id}">Save hours</button></span>`;
      else if (p.status === "accepted" && p.hours) act += ` <small>${p.hours} h</small>`;
      return `<li class="vk-row"><span class="vk-who"><strong>${esc(p.name)}</strong><small>${p.away ? '<em class="vk-away">another city</em>' : "Your city"}</small></span><span class="vk-row__note">${esc(p.note || "")}</span>${act}</li>`;
    }).join("");
    const state = a.closed ? "Closed" : a.open ? "" : "Finished";
    const close = a.open && canChange() ? `<button class="btn btn--outline btn--sm" type="button" data-close="${a.id}">Close this ad</button>` : "";
    return `<li class="vk-ad vk-ad--${a.kind}">
      <header class="vk-ad__head"><div><span class="vk-kind vk-kind--${a.kind}">${HELP[a.kind].short}</span><h3>${esc(a.title)}</h3><p>${esc(a.when)} · ${esc(a.place)} · <span class="mono">${esc(a.code)}</span>${data.canChange ? "" : ` · ${esc(a.city)}`}</p></div>
      <span class="vk-ad__spots"><strong>${a.filled}</strong> of ${a.spots} places ${state ? `<span class="chip">${state}</span>` : ""} ${close}</span></header>
      ${a.details ? `<p class="vk-ad__bring">${esc(a.details)}</p>` : ""}
      <h4 class="vk-ad__sub">Applicants</h4><ul class="vk-rows">${rows || '<li class="vk-empty">No one has applied yet.</li>'}</ul></li>`;
  }).join("") || '<li class="vk-empty">No ads yet. Post one and residents of every city will see it.</li>';
}
$("ads").addEventListener("click", (e) => {
  const button = e.target.closest("button");
  if (!button) return;
  if (button.dataset.accept) act("accept", { applicationId: button.dataset.accept }, "Accepted. They are told where and when to meet.");
  else if (button.dataset.decline) act("decline", { applicationId: button.dataset.decline }, "Declined. They are told, kindly.");
  else if (button.dataset.close) act("close", { adId: button.dataset.close }, "Ad closed. Residents no longer see it.");
  else if (button.dataset.hours) {
    const value = document.querySelector(`[data-hours-input="${button.dataset.hours}"]`).value;
    act("hours", { applicationId: button.dataset.hours, hours: value }, "Hours saved.");
  }
});

// Post a new ad (shown to residents of every city)
const form = $("post-form");
$("post-open")?.addEventListener("click", () => { showTab($("tab-ads")); form.hidden = false; $("p-title").focus(); });
$("post-cancel").addEventListener("click", () => { form.hidden = true; form.reset(); });
form.addEventListener("submit", async (e) => {
  e.preventDefault();
  const ok = await act("post", {
    kind: $("p-kind").value, title: $("p-title").value.trim(), place: $("p-place").value.trim(), details: $("p-bring").value.trim(),
    spots: $("p-spots").value, startsAt: $("p-start").value, endsAt: $("p-end").value,
  }, "Your ad is published. Residents in every city can now apply.");
  if (ok) { form.hidden = true; form.reset(); }
});

// ---------- Offers from this city's residents ----------
function renderOffers() {
  const open = data.ads.filter((a) => a.open);
  const options = open.map((a) => `<option value="${a.id}">${esc(a.title)}</option>`).join("");
  $("offers").innerHTML = data.offers.map((o) => {
    const decided = o.status !== "new";
    const result = o.status === "accepted" ? `<p class="vk-offer__result">Accepted${o.linkedTo ? ` and linked to <strong>${esc(o.linkedTo)}</strong>` : ""}.</p>`
      : o.status === "declined" ? `<p class="vk-offer__result vk-offer__result--no">Declined: ${esc(o.reason)}</p>` : "";
    const decide = decided || !canChange() ? `<span class="chip ${STATE[o.status]?.[0] ?? ""}">${STATE[o.status]?.[1] ?? esc(o.status)}</span>` : `<div class="vk-offer__decide">
        <label class="vk-link"><span>Use it for</span><select class="input" data-link><option value="">${open.length ? "Choose one of your ads" : "Post an ad first"}</option>${options}</select></label>
        <span class="vk-offer__btns"><button class="btn btn--primary btn--sm" type="button" data-accept-offer>Accept</button><button class="btn btn--outline btn--sm" type="button" data-decline>Decline</button></span>
        <div class="vk-reason" data-reason-box hidden><label class="sr-only" for="r-${o.id}">Reason for declining</label><input class="input" id="r-${o.id}" type="text" placeholder="Tell them why, kindly" data-reason><button class="btn btn--outline btn--sm" type="button" data-send-decline>Send</button></div>
      </div>`;
    return `<li class="vk-offer vk-offer--${o.kind}" data-id="${o.id}">
      <div class="vk-offer__main"><span class="vk-kind vk-kind--${o.kind}">${HELP[o.kind].label}</span><h3>${esc(o.what)}</h3>
      <p>${esc(o.from)}${o.area ? ` · ${esc(o.area)}` : ""} · free ${esc(o.when)}</p>${result}</div>${decide}</li>`;
  }).join("") || '<li class="vk-empty">No offers of help yet.</li>';
}
$("offers").addEventListener("click", (e) => {
  const card = e.target.closest(".vk-offer");
  if (!card) return;
  if (e.target.closest("[data-accept-offer]")) {
    const select = card.querySelector("[data-link]");
    if (!select.value) { select.focus(); toast("Choose the ad this help is for."); return; }
    act("accept-offer", { offerId: card.dataset.id, adId: select.value }, "Offer accepted. They are told it is in use.");
  } else if (e.target.closest("[data-decline]")) {
    const box = card.querySelector("[data-reason-box]"); box.hidden = false; box.querySelector("input").focus();
  } else if (e.target.closest("[data-send-decline]")) {
    const reason = card.querySelector("[data-reason]");
    if (!reason.value.trim()) { reason.focus(); toast("Add a short reason, so they know why."); return; }
    act("decline-offer", { offerId: card.dataset.id, reason: reason.value.trim() }, "The resident is told the offer was declined, with your reason.");
  }
});

// ---------- Volunteers ----------
function renderVolunteers() {
  const version = data.policy?.version;
  $("vols").innerHTML = data.volunteers.map((v) => `<tr><td><strong>${esc(v.name)}</strong></td><td>${esc(v.area)}</td>
    <td>${v.signed ? `<span class="chip chip--resolved">Signed v${version}</span>` : `<span class="chip chip--progress">Must sign v${version}</span>`}</td></tr>`).join("")
    || '<tr><td colspan="3" class="vk-empty">No resident has signed the policy yet.</td></tr>';
}

// ---------- Policy ----------
// The text is one block: paragraphs are separated by a blank line; a paragraph's first line is its rule name when it has more lines.
function renderPolicy() {
  const p = data.policy;
  $("pol-ver").textContent = p ? `Version ${p.version}` : "None yet";
  $("pol-updated").textContent = p ? `Published ${p.published}. ${p.changes || ""}` : "This city has not published a volunteer policy yet.";
  $("pol-list").innerHTML = p ? p.body.split(/\r?\n\s*\r?\n/).map((part) => {
    const lines = part.trim().split(/\r?\n/);
    return lines.length > 1 ? `<li><strong>${esc(lines[0])}</strong><span>${esc(lines.slice(1).join(" "))}</span></li>` : `<li><span>${esc(lines[0])}</span></li>`;
  }).join("") : "";
  const hasCity = data.canChange;
  $("pol-new") && ($("pol-new").hidden = !hasCity);
}
$("pol-new")?.addEventListener("click", () => { $("pol-box").hidden = false; $("pol-body").value = data.policy?.body ?? ""; $("pol-body").focus(); });
$("pol-cancel").addEventListener("click", () => { $("pol-box").hidden = true; });
$("pol-publish").addEventListener("click", async () => {
  const body = $("pol-body").value.trim(), changes = $("pol-what").value.trim();
  if (!changes) { $("pol-what").focus(); toast("Say what changed, so volunteers know what to read."); return; }
  const ok = await act("publish-policy", { body, changes }, "New version published. Every volunteer must read and sign it before volunteering again.");
  if (ok) { $("pol-box").hidden = true; $("pol-what").value = ""; }
});

function renderAll() { stats(); renderAds(); renderOffers(); renderVolunteers(); renderPolicy(); }
renderAll();
const startTab = new URLSearchParams(location.search).get("tab");
if (startTab && $(`tab-${startTab}`)) showTab($(`tab-${startTab}`));
// From Community votes: "Post a volunteer ad" arrives with the proposal's title
const from = new URLSearchParams(location.search).get("title");
if (from && canChange()) { form.hidden = false; $("p-title").value = from; $("p-start").focus(); }
