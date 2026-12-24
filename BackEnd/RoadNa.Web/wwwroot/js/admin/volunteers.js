"use strict";

// Volunteer work (manager). The page arrives with its data in #vol-data; every action is a small POST to
// /admin/volunteers/<action>, after which js/list.js asks for the page again, with fresh data and page bars, and it is drawn.
const { post, toast, esc, ask } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const KIND = { work: "Work", resources: "Things to lend" };
const STATE = { pending: ["chip--submitted", "Waiting"], accepted: ["chip--resolved", "Accepted"], declined: ["chip--closed", "Not needed"], withdrawn: ["chip--closed", "Changed their mind"], new: ["chip--submitted", "New"] };
const DAYS = { sun: "Sunday", mon: "Monday", tue: "Tuesday", wed: "Wednesday", thu: "Thursday", fri: "Friday", sat: "Saturday" };
const MONTHS = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
let data = JSON.parse($("vol-data").textContent);
const canChange = () => data.canChange;
const icon = (name, size = 18) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${name}"/></svg>`;
const chip = (status) => `<span class="chip ${STATE[status]?.[0] ?? "chip--closed"}">${STATE[status]?.[1] ?? esc(status)}</span>`;
const count = (n, one, many = `${one}s`) => `${Number(n).toLocaleString("en")} ${Number(n) === 1 ? one : many}`;
const nothing = (title, text) => `<p class="tile__empty"><strong>${title}</strong>${text}</p>`;

async function refresh() {
  const again = new CustomEvent("list:reload", { detail: {} });
  document.dispatchEvent(again);
  await again.detail.promise;
}
async function act(action, values, message, options) {
  const result = await post(`/admin/volunteers/${action}`, values, options);
  if (!result.ok) return result;
  await refresh();
  if (message) toast(message);
  return result;
}

// ---------- The figures under the title ----------
function stats() {
  const newOffers = data.offers.filter((o) => o.status === "new").length;
  $("s-vol").textContent = data.ready;
  $("s-off").textContent = newOffers;
  $("s-ads").textContent = data.ads.filter((a) => a.open).length;
  $("s-hours").textContent = Number(data.help.hours).toLocaleString("en");
  $("n-offers").textContent = newOffers;
  $("n-offers").hidden = newOffers === 0;
}

// ---------- Tabs ----------
const tabs = [...document.querySelectorAll('.vk-tabs [role="tab"]')];
// The open tab is in the address too, so Back and a reload come to it again.
const keepTab = () => {
  const url = new URL(location.href), name = tabs.find((t) => t.getAttribute("aria-selected") === "true").id.slice(4);
  if (name === "ads") url.searchParams.delete("tab"); else url.searchParams.set("tab", name);
  history.replaceState(history.state, "", url);
};
const showTab = (tab) => {
  tabs.forEach((t) => { const on = t === tab; t.setAttribute("aria-selected", String(on)); t.tabIndex = on ? 0 : -1; $(t.getAttribute("aria-controls")).hidden = !on; });
  keepTab();
};
tabs.forEach((t, i) => {
  t.addEventListener("click", () => showTab(t));
  t.addEventListener("keydown", (e) => { const n = e.key === "ArrowRight" ? 1 : e.key === "ArrowLeft" ? -1 : 0; if (!n) return; e.preventDefault(); const next = tabs[(i + n + tabs.length) % tabs.length]; next.focus(); showTab(next); });
});

// ---------- Ads ----------
const person = (p, under) => `<span class="sq" aria-hidden="true">${esc(p.initials)}</span><div><strong>${esc(p.name ?? p.from)}</strong><small>${under}</small></div>`;
const from = (p) => (p.away ? "From another city" : "From your city");

/** Someone who was accepted: once the work has started, the manager writes down what they gave. */
function helper(ad, p) {
  let end = p.given ? `<span class="chip chip--resolved">Gave ${esc(p.given)}</span>` : chip(p.status);
  if (p.status === "accepted" && ad.started && canChange()) {
    const work = ad.kind === "work", id = `h-${p.id}`;
    end = `<form class="vk-gave" data-help="${p.id}" data-kind="${ad.kind}" novalidate><label for="${id}">${work ? "Hours" : "Items"}<span class="sr-only"> ${esc(p.name)} gave</span></label>${work
      ? `<input class="input" id="${id}" type="number" inputmode="decimal" min="0.5" max="24" step="0.5" value="${p.hours ?? ""}">`
      : `<input class="input" id="${id}" type="text" maxlength="300" value="${esc(p.items ?? "")}">`}<button class="btn btn--outline btn--sm" type="submit">Save</button></form>`;
  }
  return `<li class="vk-row"><div class="named">${person(p, from(p))}</div>${end}</li>`;
}
function people(ad) {
  const list = ad.applicants.filter((p) => p.status !== "pending");
  if (!list.length) return "";
  const accepted = list.filter((p) => p.status === "accepted"), missing = ad.started ? accepted.filter((p) => !p.given).length : 0;
  const label = accepted.length ? `${count(accepted.length, "person", "people")} accepted${missing ? `, ${missing} without ${ad.kind === "work" ? "hours" : "items"}` : ""}` : count(list.length, "answer");
  return `<details class="vk-more" data-key="ad-${ad.id}"><summary>${label}${icon("i-expand-more", 12)}</summary><ul class="vk-rows" role="list">${list.map((p) => helper(ad, p)).join("")}</ul></details>`;
}
const facts = (ad) => `<ul class="vk-facts" role="list"><li>${icon("i-schedule")}${esc(ad.when)}</li><li>${icon("i-place")}${esc(ad.place)}${canChange() ? "" : `, ${esc(ad.city)}`}</li>${ad.report ? `<li>${icon("i-assignment-done")}For ${esc(ad.report)}</li>` : ""}</ul>`;
const closer = (ad) => (canChange() ? `<button class="btn btn--sm vk-close" type="button" data-close-ad="${ad.id}">Close this ad</button>` : "");

/** The next ad: one mark for each place, filled when someone has it. */
function nextAd(ad) {
  const marks = ad.spots <= 60 ? `<span class="vk-places" aria-hidden="true">${Array.from({ length: ad.spots }, (_, i) => `<i${i < ad.filled ? ' class="is-on"' : ""}>${icon("i-account-circle", 24)}</i>`).join("")}</span>` : "";
  return `<article class="vk-next" aria-labelledby="next-title"><p class="vk-next__kind">${KIND[ad.kind]}</p><h2 id="next-title">${esc(ad.title)}</h2>${facts(ad)}
    ${ad.details ? `<p>${esc(ad.details)}</p>` : ""}${marks}<div class="vk-next__foot"><strong>${ad.filled} of ${count(ad.spots, "person", "people")}</strong>${closer(ad)}</div>${people(ad)}</article>`;
}

function renderAds() {
  const wants = data.ads.flatMap((ad) => ad.applicants.filter((p) => p.status === "pending").map((p) => ({ ad, p })));
  const open = data.ads.filter((a) => a.open).reverse(), [next, ...others] = open;     // the soonest first
  const past = data.past;
  const most = Math.max(...data.help.months.map(Number), 1), best = data.help.months.map(Number).indexOf(most), now = new Date().getMonth();
  const hours = Number(data.help.hours) > 0
    ? `<ol class="vk-months" role="list">${data.help.months.map((h, i) => `<li${i > now ? ' class="is-ahead"' : ""}><span class="sr-only">${MONTHS[i]}: ${count(h, "hour")}</span><i data-h="${(Number(h) / most) * 100}"${i === best ? ' class="is-most"' : ""}></i><b aria-hidden="true">${MONTHS[i][0]}</b></li>`).join("")}</ol>
       <p class="tile__line">${count(data.help.people, "person", "people")} gave ${count(data.help.hours, "hour")}. ${best >= 0 ? `The most was in ${MONTHS[best]}, ${count(most, "hour")}.` : ""}</p>`
    : nothing("No hours yet", "After the work starts, write down the hours each person gave.");

  $("ads").innerHTML = `
    <div class="cols__stack span-7">
      <section class="tile" aria-labelledby="want-title"><div class="tile__head"><h2 id="want-title">People who want to help</h2>${wants.length ? `<span class="tile__sub">${wants.length} waiting</span>` : ""}</div>
        ${wants.length ? `<ul class="vk-rows" role="list">${wants.map(({ ad, p }) => `<li class="vk-row"><div class="named">${person(p, `${from(p)}, for ${esc(ad.title)}`)}</div>${p.note ? `<p class="vk-note">${esc(p.note)}</p>` : ""}${canChange()
          ? `<span class="vk-answer"><button class="btn btn--ghost btn--sm" type="button" data-decline="${p.id}">Not now<span class="sr-only">, ${esc(p.name)}</span></button><button class="btn btn--primary btn--sm" type="button" data-accept="${p.id}">Say yes<span class="sr-only"> to ${esc(p.name)}</span></button></span>` : chip("pending")}</li>`).join("")}</ul>`
          : nothing("Nobody is waiting", "New people show here as soon as they apply to an ad.")}</section>
      ${others.length ? `<section class="tile" aria-labelledby="open-title"><div class="tile__head"><h2 id="open-title">Other open ads</h2></div><ul class="vk-ads" role="list">${others.map((ad) => `<li class="vk-ad">
          <div class="vk-ad__head"><h3>${esc(ad.title)}</h3><span class="chip chip--plain">${KIND[ad.kind]}</span></div>${facts(ad)}${ad.details ? `<p>${esc(ad.details)}</p>` : ""}
          <span class="progress" aria-hidden="true"><span data-w="${Math.min(100, (ad.filled / ad.spots) * 100)}"></span></span><div class="vk-ad__foot"><strong>${ad.filled} of ${count(ad.spots, "person", "people")}</strong>${closer(ad)}</div>${people(ad)}</li>`).join("")}</ul></section>` : ""}
    </div>
    <div class="cols__stack span-5">
      ${next ? nextAd(next) : `<section class="tile"><div class="tile__head"><h2>Open ads</h2></div>${nothing("No open ad", canChange() ? "Post one, and residents of every city can apply." : "The manager has no open ad now.")}</section>`}
      <section class="tile" aria-labelledby="hours-title"><div class="tile__head"><h2 id="hours-title">Hours people gave</h2><span class="tile__sub">This year</span></div>${hours}</section>
    </div>
    ${past.length ? `<section class="tile" aria-labelledby="past-title"><div class="tile__head"><h2 id="past-title">Finished ads</h2><span class="tile__sub">${data.pastTotal}</span></div><ul class="vk-past" role="list">${past.map((ad) => `<li class="vk-ad">
        <div class="vk-ad__head"><h3>${esc(ad.title)}</h3><span class="chip chip--closed">${ad.closed ? "Closed early" : "Finished"}</span></div>${facts(ad)}${people(ad) || '<p class="vk-none">Nobody took part.</p>'}</li>`).join("")}</ul></section>` : ""}`;
}
$("ads").addEventListener("click", async (e) => {
  const button = e.target.closest("button");
  if (!button) return;
  if (button.dataset.accept) act("accept", { applicationId: button.dataset.accept }, "Accepted. They are told where and when to meet.");
  else if (button.dataset.decline) act("decline", { applicationId: button.dataset.decline }, "They are told that you do not need them this time.");
  else if (button.dataset.closeAd) {
    const ad = data.ads.find((a) => String(a.id) === button.dataset.closeAd);
    const done = await ask({
      title: "Close this ad?", text: ad.title, yes: "Close the ad", danger: true,
      points: ["Residents stop seeing it, and nobody else can apply.", ad.filled ? `${count(ad.filled, "person", "people")} you accepted stay on the list.` : "Nobody was accepted yet.", "You cannot open it again. You would post a new ad."],
      work: () => post("/admin/volunteers/close", { adId: ad.id }),
    });
    if (done) { await refresh(); toast("Ad closed. Residents no longer see it."); }
  }
});
$("ads").addEventListener("submit", (e) => {
  const form = e.target.closest("[data-help]");
  if (!form) return;
  e.preventDefault();
  const input = form.querySelector("input");
  if (!input.value.trim()) { input.focus(); toast(form.dataset.kind === "work" ? "Write the hours first." : "Write the items first."); return; }
  act("help", { applicationId: form.dataset.help, [form.dataset.kind === "work" ? "hours" : "items"]: input.value.trim() }, "Saved.");
});

// ---------- A form in a dialog: opens, sends, shows what went wrong ----------
function sheet(name, send) {
  const box = $(`${name}-dialog`);
  if (!box) return null;
  const form = box.querySelector("form"), error = box.querySelector(".form-error");
  box.querySelector("[data-close]").addEventListener("click", () => box.close());
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    error.hidden = true;
    const wrong = await send(form);
    if (wrong) { error.textContent = wrong; error.hidden = false; } else { box.close(); form.reset(); }
  });
  return () => { error.hidden = true; box.showModal(); };
}
const openPost = sheet("post", async () => {
  const result = await act("post", {
    kind: $("p-kind").value, title: $("p-title").value.trim(), place: $("p-place").value.trim(), details: $("p-bring").value.trim(),
    spots: $("p-spots").value, startsAt: $("p-start").value, endsAt: $("p-end").value, reportId: $("p-report").value,
  }, "Your ad is posted. Residents of every city can apply.", { quiet: true });
  return result.ok ? null : result.error || "That did not work. Please try again.";
});
$("post-open")?.addEventListener("click", () => { showTab($("tab-ads")); openPost(); });

// ---------- Offers from this city's residents ----------
function renderOffers() {
  const open = data.ads.filter((a) => a.open);
  const group = (label, rows) => (rows ? `<optgroup label="${label}">${rows}</optgroup>` : "");
  const options = group("Reports", data.reports.map((r) => `<option value="report:${r.id}" data-note="${esc(r.area || "")}">${esc(r.label)}</option>`).join(""))
    + group("Your ads", open.map((a) => `<option value="ad:${a.id}">${esc(a.title)}</option>`).join(""));
  const about = (o) => `<div class="named">${person(o, `${o.area ? `${esc(o.area)}, ` : ""}free ${esc(o.when)}`)}</div><p class="vk-what">${esc(o.what)}</p>`;
  const receive = (o) => `<form class="vk-receive" data-receive="${o.id}" novalidate>
      <div class="field"><label class="field__label" for="oh-${o.id}">Hours</label><input class="input" id="oh-${o.id}" name="hours" type="number" inputmode="decimal" min="0.5" max="200" step="0.5" value="${o.hours ?? ""}"></div>
      <div class="field"><label class="field__label" for="oi-${o.id}">Items</label><input class="input" id="oi-${o.id}" name="items" type="text" maxlength="300" value="${esc(o.items ?? "")}"></div>
      <button class="btn btn--outline" type="submit">${o.received ? "Correct it" : "Save"}</button></form>`;
  const fresh = data.offers.filter((o) => o.status === "new"), coming = data.offers.filter((o) => o.status === "accepted"), done = data.answered;

  $("offers").innerHTML = `
    <section class="tile" aria-labelledby="new-title"><div class="tile__head"><h2 id="new-title">New offers</h2></div>${fresh.length ? `<ul class="vk-offers" role="list">${fresh.map((o) => `<li class="vk-offer" data-id="${o.id}">
        <div>${about(o)}</div>${canChange() ? `<div class="vk-offer__use"><div class="field"><label class="field__label" for="l-${o.id}">Use it for</label><select class="select" id="l-${o.id}" data-link data-pick-url="/admin/volunteers/reports" data-pick-prefix="report:" data-pick-group="Reports"><option value="">${options ? "Choose a report or an ad" : "Post an ad first"}</option>${options}</select></div>
        <span class="vk-answer"><button class="btn btn--ghost btn--sm" type="button" data-decline>Not now</button><button class="btn btn--primary btn--sm" type="button" data-accept-offer>Say yes</button></span></div>` : chip(o.status)}</li>`).join("")}</ul>` : nothing("No new offers", "When a resident offers help, it shows here.")}</section>
    ${coming.length ? `<section class="tile" aria-labelledby="coming-title"><div class="tile__head"><h2 id="coming-title">Waiting for the help</h2></div><p class="tile__line">When it arrives, write down what you received.</p><ul class="vk-offers" role="list">${coming.map((o) => `<li class="vk-offer">
        <div>${about(o)}${o.linkedTo ? `<p class="vk-for">For ${esc(o.linkedTo)}</p>` : ""}</div>${canChange() ? receive(o) : chip(o.status)}</li>`).join("")}</ul></section>` : ""}
    ${done.length ? `<section class="tile" aria-labelledby="done-title"><div class="tile__head"><h2 id="done-title">Answered</h2></div><ul class="vk-offers" role="list">${done.map((o) => `<li class="vk-offer vk-offer--done">
        <div>${about(o)}<p class="vk-for">${o.received ? `Received ${esc(o.given)}${o.linkedTo ? `, for ${esc(o.linkedTo)}` : ""}` : `You said: ${esc(o.reason)}`}</p>${o.received && canChange() ? `<details class="vk-more" data-key="offer-${o.id}"><summary>Correct what was received${icon("i-expand-more", 12)}</summary>${receive(o)}</details>` : ""}</div>
        <span class="chip ${o.received ? "chip--resolved" : "chip--closed"}">${o.received ? "Received" : "Not needed"}</span></li>`).join("")}</ul></section>` : ""}`;
}
let refusing = null;
const openNo = sheet("no", async () => {
  const reason = $("no-reason").value.trim();
  if (!reason) { $("no-reason").focus(); return "Write a short reason, so they know why."; }
  const result = await act("decline-offer", { offerId: refusing, reason }, "Sent. They are told, with your reason.", { quiet: true });
  return result.ok ? null : result.error || "That did not work. Please try again.";
});
$("offers").addEventListener("click", (e) => {
  const row = e.target.closest(".vk-offer[data-id]");
  if (!row) return;
  if (e.target.closest("[data-accept-offer]")) {
    const select = row.querySelector("[data-link]");
    if (!select.value) { select.focus(); toast("Choose the report or the ad this help is for."); return; }
    const [target, id] = select.value.split(":");
    act("accept-offer", { offerId: row.dataset.id, [target === "ad" ? "adId" : "reportId"]: id }, "Accepted. They are told. Write down the help when it arrives.");
  } else if (e.target.closest("[data-decline]")) {
    refusing = row.dataset.id;
    $("no-about").textContent = data.offers.find((o) => String(o.id) === refusing).what;
    openNo();
  }
});
$("offers").addEventListener("submit", (e) => {
  const form = e.target.closest("[data-receive]");
  if (!form) return;
  e.preventDefault();
  const hours = form.elements.hours.value, items = form.elements.items.value.trim();
  if (!hours && !items) { form.elements.hours.focus(); toast("Write the hours or the items they gave."); return; }
  act("offer-received", { offerId: form.dataset.receive, hours, items }, "Saved.");
});

// ---------- Volunteers ----------
function renderVolunteers() {
  const open = data.ads.filter((a) => a.open), adBox = $("v-ad");
  if (adBox) {
    const chosen = adBox.value;
    adBox.innerHTML = open.map((a) => `<option value="${a.id}">${esc(a.title)}</option>`).join("") || '<option value="">Post an ad first</option>';
    if (open.some((a) => String(a.id) === chosen)) adBox.value = chosen;
  }
  $("vols").innerHTML = data.volunteers.map((v) => {
    const can = [v.work && "work", v.lend && "things to lend"].filter(Boolean).join(" and ");
    const free = v.hasProfile ? `Free ${v.days.length === 7 ? "every day" : v.days.map((d) => DAYS[d]).join(", ")}, ${v.times.join(" or ")}` : "Has not said yet when they are free.";
    const end = !v.available ? '<span class="chip chip--closed">Not available now</span>'
      : canChange() ? `<button class="btn btn--outline btn--sm" type="button" data-invite="${v.id}"${open.length ? "" : " disabled"}>Invite<span class="sr-only"> ${esc(v.name)}</span></button>` : '<span class="chip chip--resolved">Ready</span>';
    return `<li class="vk-row"><div class="named">${person(v, esc(v.area) || (v.away ? "Another city" : "Your city"))}</div><p class="vk-note">${can ? `<strong>Can help with ${can}.</strong> ` : ""}${v.skills ? `${esc(v.skills)} ` : ""}<span>${free}</span></p>${end}</li>`;
  }).join("") || `<li>${data.volunteersAll ? nothing("Nobody matches", "Choose another day or kind of help.") : nothing("No volunteers yet", "People show here once they sign the policy or choose your city.")}</li>`;
}
$("vols").addEventListener("click", (e) => {
  const button = e.target.closest("[data-invite]");
  if (button && $("v-ad").value) act("invite", { userId: button.dataset.invite, adId: $("v-ad").value }, "Invitation sent. They show under Ads if they apply.");
});

// ---------- Policy ----------
// The text is one block: paragraphs are separated by a blank line; a paragraph's first line is its rule name when it has more lines.
function renderPolicy() {
  const p = data.policy;
  $("pol-ver").textContent = p ? `(version ${p.version})` : "";
  $("pol-updated").textContent = p ? `Published ${p.published}. ${p.changes || ""}` : "This city has no volunteer policy yet. People can only volunteer after they sign one.";
  $("pol-list").innerHTML = p ? p.body.split(/\r?\n\s*\r?\n/).map((part) => {
    const lines = part.trim().split(/\r?\n/);
    return lines.length > 1 ? `<li><strong>${esc(lines[0])}</strong><span>${esc(lines.slice(1).join(" "))}</span></li>` : `<li><span>${esc(lines[0])}</span></li>`;
  }).join("") : "";
}
const openPolicy = sheet("pol", async () => {
  const body = $("pol-body").value.trim(), changes = $("pol-what").value.trim();
  if (!body) { $("pol-body").focus(); return "Write the policy text."; }
  if (!changes) { $("pol-what").focus(); return "Say what changed, so volunteers know what to read."; }
  const done = await ask({
    title: "Publish this version?", yes: "Publish and ask to sign",
    points: ["It replaces the version people signed before.", "Every volunteer must read and sign it again before they can help.", "You cannot take it back. You would publish another version."],
    work: () => post("/admin/volunteers/publish-policy", { body, changes }),
  });
  if (!done) return "Not published. Your text is still here.";
  await refresh();
  toast("New version published. Volunteers are asked to sign it.");
  return null;
});
$("pol-new")?.addEventListener("click", () => { $("pol-body").value = data.policy?.body ?? ""; $("pol-what").value = ""; openPolicy(); });

function renderReportChoices() {
  const box = $("p-report");
  if (!box) return;
  const chosen = box.selectedOptions[0];
  box.innerHTML = '<option value="">No report, general help</option>' + data.reports.map((r) => `<option value="${r.id}" data-note="${esc(r.area || "")}">${esc(r.label)}</option>`).join("");
  // A report found by searching is not among the newest ones: it stays chosen all the same.
  if (chosen?.value) {
    if (![...box.options].some((o) => o.value === chosen.value)) box.append(chosen);
    box.value = chosen.value;
  }
}

// Drawing again keeps the lists that were open, and gives the bars their size.
function renderAll() {
  const open = [...document.querySelectorAll("details[data-key][open]")].map((d) => d.dataset.key);
  stats(); renderReportChoices(); renderAds(); renderOffers(); renderVolunteers(); renderPolicy();
  document.querySelectorAll("details[data-key]").forEach((d) => { d.open = open.includes(d.dataset.key); });
  document.querySelectorAll("#ads [data-w]").forEach((el) => { el.style.width = `${el.dataset.w}%`; });
  document.querySelectorAll("#ads [data-h]").forEach((el) => { el.style.height = `${el.dataset.h}%`; });
}
document.addEventListener("list:swapped", () => {
  data = JSON.parse($("vol-data").textContent);
  renderAll();
  keepTab();
});
renderAll();
const startTab = new URLSearchParams(location.search).get("tab");
if (startTab && $(`tab-${startTab}`)) showTab($(`tab-${startTab}`));
// From Community votes: "Post a volunteer ad" arrives with the proposal's title
const wanted = new URLSearchParams(location.search).get("title");
if (wanted && openPost) { openPost(); $("p-title").value = wanted; $("p-start").focus(); }
