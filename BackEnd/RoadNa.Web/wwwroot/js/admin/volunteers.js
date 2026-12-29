"use strict";

// Volunteer work (manager). The page arrives with its data in #vol-data; every action is a small POST to
// /admin/volunteers/<action>, after which js/list.js asks for the page again, with fresh data and page bars, and it is drawn.
const { post, toast, esc, ask, picture, withPicture } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const KIND = { work: "Work", resources: "Things to lend" };
const STATE = { pending: ["chip--submitted", "Waiting"], accepted: ["chip--resolved", "Accepted"], declined: ["chip--closed", "Not needed"], withdrawn: ["chip--closed", "Changed their mind"], new: ["chip--submitted", "New"] };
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
  $("s-loan").textContent = data.offers.filter((o) => o.received).length;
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

const pictureButton = (ad) => (canChange() ? `<button class="btn btn--sm vk-close" type="button" data-picture-of="${ad.id}">${ad.photo ? "Change the picture" : "Add a picture"}<span class="sr-only">: ${esc(ad.title)}</span></button>` : "");

// An ad that has matches goes straight to them (tab Offers).
const whoFits = (ad) => (data.matches.some((m) => m.adId === ad.id && m.total) ? `<button class="btn btn--sm vk-close" type="button" data-who-fits="${ad.id}">See who fits<span class="sr-only">: ${esc(ad.title)}</span></button>` : "");
const adButtons = (ad) => `<span class="vk-buttons">${whoFits(ad)}${pictureButton(ad)}${closer(ad)}</span>`;

const pic = (ad) => (ad.photo ? `<img class="vk-pic" src="${esc(ad.photo)}" alt="" loading="lazy">` : "");

/** The next ad: one mark for each place, filled when someone has it. */
function nextAd(ad) {
  const marks = ad.spots <= 60 ? `<span class="vk-places" aria-hidden="true">${Array.from({ length: ad.spots }, (_, i) => `<i${i < ad.filled ? ' class="is-on"' : ""}>${icon("i-account-circle", 24)}</i>`).join("")}</span>` : "";
  return `<article class="vk-next" aria-labelledby="next-title"><p class="vk-next__kind">${KIND[ad.kind]}</p><h2 id="next-title">${esc(ad.title)}</h2>${pic(ad)}${facts(ad)}
    ${ad.details ? `<p>${esc(ad.details)}</p>` : ""}${marks}<div class="vk-next__foot"><strong>${ad.filled} of ${count(ad.spots, "person", "people")}</strong>${adButtons(ad)}</div>${people(ad)}</article>`;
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
          <div class="vk-ad__head">${pic(ad)}<h3>${esc(ad.title)}</h3><span class="chip chip--plain">${KIND[ad.kind]}</span></div>${facts(ad)}${ad.details ? `<p>${esc(ad.details)}</p>` : ""}
          <span class="progress" aria-hidden="true"><span data-w="${Math.min(100, (ad.filled / ad.spots) * 100)}"></span></span><div class="vk-ad__foot"><strong>${ad.filled} of ${count(ad.spots, "person", "people")}</strong>${adButtons(ad)}</div>${people(ad)}</li>`).join("")}</ul></section>` : ""}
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
  else if (button.dataset.whoFits) {
    matchAd = Number(button.dataset.whoFits);
    renderMatches();
    showTab($("tab-offers"));
    $("matches").scrollIntoView({ block: "start" });
    $("matches-title").focus({ preventScroll: true });
  } else if (button.dataset.pictureOf) {
    const ad = data.ads.find((a) => String(a.id) === button.dataset.pictureOf);
    openPicture({ url: "/admin/volunteers/picture", data: { adId: ad.id }, name: ad.title, photo: ad.photo, done: async (text) => { await refresh(); toast(text); } });
  } else if (button.dataset.closeAd) {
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
const openPicture = window.RoadNa.pictureSheet();
const adPhoto = $("post-form") && picture($("post-form"));
const openPost = sheet("post", async () => {
  const result = await act("post", withPicture({
    kind: $("p-kind").value, title: $("p-title").value.trim(), place: $("p-place").value.trim(), details: $("p-bring").value.trim(),
    spots: $("p-spots").value, startsAt: $("p-start").value, endsAt: $("p-end").value, reportId: $("p-report").value,
  }, adPhoto()), "Your ad is posted. Residents of every city can apply.", { quiet: true });
  return result.ok ? null : result.error || "That did not work. Please try again.";
});
$("post-open")?.addEventListener("click", () => { showTab($("tab-ads")); openPost(); });

// When they are free, in the words of FreeTimes.cs. The hours are a hint, so nobody is left out because of them.
const freeTimes = (times) => (times.length ? `<p class="vk-free">${icon("i-schedule")}<span>${times.map((t) => `<span>${esc(t)}</span>`).join("")}</span></p>` : "");

// ---------- Offers from this city's residents ----------
const TYPE = { vehicle: "Vehicle", tools: "Tools", materials: "Building materials", equipment: "Equipment", space: "A space", other: "Something else" };
const CONDITION = { new: "New", good: "Good", used: "Used" };
const many = (o) => o.thing?.amount ?? "";   // "30 pieces"
const lend = (t) => (t.give ? "To give" : t.type === "space" ? `The city can use it until ${t.backBy}` : `To lend, back by ${t.backBy}`);
const delivery = (t) => (t.driver ? "It comes with a driver" : { bring: "The resident brings it", collect: "The city collects it" }[t.delivery] ?? "");
const thingWords = (t) => [lend(t), t.condition && `${CONDITION[t.condition]} condition`, delivery(t)].filter(Boolean).map((x) => `${x}.`).join(" ");
const thumb = (o) => (o.thing?.photos.length ? `<img class="vk-thumb" src="${esc(o.thing.photos[0])}" alt="" loading="lazy">` : `<span class="vk-thumb">${icon(o.kind === "work" ? "i-build" : "i-pin-truck", 24)}</span>`);

// Free on a date: the same rule as FreeTimes.Covers. A day of the week counts when at least one such day in the next year fits.
const dayOf = (iso) => Date.parse(iso) / 86400000, weekday = (n) => (n + 4) % 7, sunday = (n) => n - weekday(n);
const covers = (t, n) => n >= dayOf(t.from) && (!t.until || n <= dayOf(t.until)) && (t.kind === "period" || (t.kind === "dates" ? t.dates.some((d) => dayOf(d) === n) : ((t.days >> weekday(n)) & 1) === 1 && ((sunday(n) - sunday(dayOf(t.from))) / 7) % t.every === 0));
const freeOn = (o, day, date) => {
  if (date) return o.free.some((t) => covers(t, dayOf(date)));
  if (day === "") return true;
  const today = dayOf(data.today), first = today + ((Number(day) - weekday(today) + 7) % 7);
  return Array.from({ length: 54 }, (_, i) => first + i * 7).some((n) => o.free.some((t) => covers(t, n)));
};
const fits = (o) => { const kind = $("o-kind").value; return (!kind || o.kind === kind || o.thing?.type === kind) && freeOn(o, $("o-day").value, $("o-date").value); };

// What RoadNa AI saw, for a thing it approved. A thing from before the check has none.
const checked = (o) => (o.shows === null ? "" : `<div class="vk-checked"><img src="/images/logo.svg" width="40" height="40" alt=""><p><strong>Checked by AI</strong>${o.shows ? `<span>In the picture: ${esc(o.shows[0].toLowerCase() + o.shows.slice(1))}.</span>` : ""}</p></div>`);

/** The week of the times that repeat, one track for each day. Other times are only said in words. */
function week(o) {
  const repeat = o.free.filter((t) => t.kind === "repeat" && (!t.until || t.until >= data.today));
  if (!repeat.length) return "";
  const names = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
  return `<div class="vk-week" aria-hidden="true">${names.map((name, i) => `<div><svg viewBox="0 0 1440 12" preserveAspectRatio="none">${repeat.filter((t) => (t.days >> i) & 1).map((t) => `<rect x="${t.start ?? 0}" width="${(t.end ?? 1440) - (t.start ?? 0)}" height="12"/>`).join("")}</svg><span>${name}</span></div>`).join("")}</div>`;
}

let chosen = null;   // the offer that is open at the right
function renderNew() {
  const all = data.offers.filter((o) => o.status === "new"), rows = all.filter(fits), filtered = Boolean($("o-kind").value || $("o-day").value || $("o-date").value);
  const o = rows.find((x) => x.id === chosen) ?? rows[0];
  chosen = o?.id ?? null;
  $("offer-find").hidden = all.length < 2 && !filtered;
  $("o-clear").hidden = !filtered;
  if (!o) {
    $("new-offers").innerHTML = `<section class="tile" aria-labelledby="new-title"><div class="tile__head"><h2 id="new-title">New offers</h2></div>${all.length ? nothing("No offer matches", "Choose another kind, day or date.") : nothing("No new offers", "When a resident offers help, it shows here. A thing shows after RoadNa AI has checked it.")}</section>`;
    return;
  }
  const open = data.ads.filter((a) => a.open), t = o.thing;
  const group = (label, list) => (list ? `<optgroup label="${label}">${list}</optgroup>` : "");
  const options = group("Reports", data.reports.map((x) => `<option value="report:${x.id}" data-note="${esc(x.area || "")}">${esc(x.label)}</option>`).join(""))
    + group("Your ads", open.map((a) => `<option value="ad:${a.id}">${esc(a.title)}</option>`).join(""));
  const fact = (name, value) => (value ? `<div><dt>${name}</dt><dd>${esc(value)}</dd></div>` : "");
  const photos = t?.photos ?? [];
  $("new-offers").innerHTML = `
    <section class="tile span-5 vk-list" aria-labelledby="new-title"><div class="tile__head"><h2 id="new-title">New offers</h2><span class="tile__sub">${filtered ? `${rows.length} of ${all.length}` : all.length}</span></div>
      <ul role="list">${rows.map((x) => `<li><button class="vk-pick" type="button" data-open="${x.id}" aria-pressed="${x === o}">${thumb(x)}<span class="vk-pick__text"><span><strong>${esc(x.what)}</strong>${many(x) ? `<b>${esc(many(x))}</b>` : ""}</span><small>${esc(x.from)}${x.area ? `, ${esc(x.area)}` : ""}</small><small>${esc(x.times[0] ?? "")}${x.times.length > 1 ? `, and ${x.times.length - 1} more` : ""}</small></span></button></li>`).join("")}</ul>
      <p class="tile__line">Things that still wait for the AI check are not shown here.</p></section>
    <section class="tile span-7 vk-detail" id="offer-detail" aria-labelledby="offer-title">
      <div class="vk-detail__top${photos.length ? "" : " vk-detail__top--plain"}">
        ${photos.length ? `<div class="vk-photos"><a href="${esc(photos[0])}" target="_blank" rel="noopener" aria-label="Open the picture of ${esc(o.what)}"><img src="${esc(photos[0])}" alt="Picture of ${esc(o.what)}"></a>${photos.length > 1 ? `<ul role="list">${photos.slice(1).map((p, i) => `<li><a href="${esc(p)}" target="_blank" rel="noopener" aria-label="Open picture ${i + 2}"><img src="${esc(p)}" alt="" loading="lazy"></a></li>`).join("")}</ul>` : ""}${checked(o)}</div>` : ""}
        <div><h2 id="offer-title" tabindex="-1">${esc(o.what)}</h2>${many(o) ? `<p class="vk-many">${esc(many(o))}</p>` : ""}
          <dl>${fact("From", `${o.from}${o.area ? `, ${o.area}` : ""}`)}${t ? fact("Kind", TYPE[t.type]) + fact(t.type === "space" ? "How long" : "Lend or give", lend(t)) + fact("Condition and delivery", [CONDITION[t.condition], delivery(t)].filter(Boolean).join(". ")) + fact("Note", t.note) : fact("Kind", o.kind === "work" ? "Time" : "Things to lend")}</dl></div>
      </div>
      <div class="vk-when"><div><ul role="list">${o.times.map((x) => `<li>${esc(x)}</li>`).join("")}</ul>${o.free.some((x) => x.start !== null) ? "<p>Hours are only a hint</p>" : ""}</div>${week(o)}</div>
      ${canChange() ? `<div class="field"><label class="field__label" for="o-link">Use it for</label><select class="select" id="o-link" data-link data-pick-url="/admin/volunteers/reports" data-pick-prefix="report:" data-pick-group="Reports"><option value="">${options ? "Choose a report or an ad" : "Post an ad first"}</option>${options}</select></div>
      <div class="vk-detail__answer"><button class="btn btn--primary" type="button" data-accept-offer>Accept it</button><button class="btn btn--ghost" type="button" data-decline>Say no</button></div>` : ""}</section>`;
}
for (const id of ["o-kind", "o-day", "o-date"]) $(id).addEventListener("change", () => {
  if (id === "o-day" && $("o-day").value) $("o-date").value = "";
  if (id === "o-date" && $("o-date").value) { $("o-day").value = ""; $("o-day").dispatchEvent(new CustomEvent("select:sync", { bubbles: true })); }
  renderNew();
});
$("o-clear").addEventListener("click", () => {
  for (const id of ["o-kind", "o-day", "o-date"]) { $(id).value = ""; $(id).dispatchEvent(new CustomEvent("select:sync", { bubbles: true })); }
  renderNew();
  $("new-offers").querySelector(".vk-pick").focus();
});

function renderOffers() {
  renderNew();
  const about = (o, times = o.times) => `<div class="vk-about">${o.thing ? thumb(o) : ""}<div><div class="named">${person(o, esc(o.area || "Your city"))}</div><p class="vk-what">${esc(o.what)}${many(o) ? `, ${esc(many(o))}` : ""}</p>${o.thing ? `<p class="vk-for">${esc(thingWords(o.thing))}</p>` : ""}${freeTimes(times)}`;
  const link = (o) => (o.linkedTo ? `<p class="vk-for">For ${esc(o.linkedTo)}</p>` : "");
  // How a finished one ended. A question of the city ends with the volunteer's word, an offer with the city's.
  const answer = (o) => (o.received ? `Received ${esc(o.given)}${o.linkedTo ? `, for ${esc(o.linkedTo)}` : ""}` : o.ask ? `You asked them${o.linkedTo ? ` for ${esc(o.linkedTo)}` : ""}` : `You said: ${esc(o.reason)}`);
  const end = (o) => (o.thing?.returned ? "Returned" : o.received ? "Received" : { no: "They said no", late: "No answer in time" }[o.ask] ?? "Not needed");
  // Work is written down in hours; a thing in items, already filled in with what was offered.
  const receive = (o) => {
    const hours = !o.thing || o.thing.driver, items = o.items ?? (o.thing ? [o.what, many(o)].filter(Boolean).join(", ") : "");
    return `<form class="vk-receive${hours ? "" : " vk-receive--thing"}" data-receive="${o.id}" novalidate>
      ${hours ? `<div class="field"><label class="field__label" for="oh-${o.id}">Hours</label><input class="input" id="oh-${o.id}" name="hours" type="number" inputmode="decimal" min="0.5" max="200" step="0.5" value="${o.hours ?? ""}"></div>` : ""}
      <div class="field"><label class="field__label" for="oi-${o.id}">${o.thing ? "What arrived" : "Items"}</label><input class="input" id="oi-${o.id}" name="items" type="text" maxlength="300" value="${esc(items)}"></div>
      <button class="btn btn--outline" type="submit">${o.received ? "Correct it" : o.thing ? "Received" : "Save"}</button></form>`;
  };
  const waiting = data.offers.filter((o) => o.ask === "waiting"), coming = data.offers.filter((o) => o.status === "accepted" && !o.received), loan = data.offers.filter((o) => o.received), done = data.answered;
  $("offers").innerHTML = `
    ${waiting.length ? `<section class="tile" aria-labelledby="asked-title"><div class="tile__head"><h2 id="asked-title">You asked, no answer yet</h2></div><p class="tile__line">The crew sees them only after a yes. When the time is over, the question closes.</p><ul class="vk-offers" role="list">${waiting.map((o) => `<li class="vk-offer vk-offer--done">
        ${about(o)}${link(o)}</div></div>${canChange() ? `<button class="btn btn--outline btn--sm" type="button" data-take-back="${o.id}">Take it back<span class="sr-only">: ${esc(o.from)}, ${esc(o.what)}</span></button>` : chip("pending")}</li>`).join("")}</ul></section>` : ""}
    ${coming.length ? `<section class="tile" aria-labelledby="coming-title"><div class="tile__head"><h2 id="coming-title">Waiting for the help</h2></div><p class="tile__line">When it arrives, write down what you received.</p><ul class="vk-offers" role="list">${coming.map((o) => `<li class="vk-offer">
        ${about(o)}${link(o)}</div></div>${canChange() ? receive(o) : chip(o.status)}</li>`).join("")}</ul></section>` : ""}
    ${loan.length ? `<section class="tile" aria-labelledby="loan-title"><div class="tile__head"><h2 id="loan-title">On loan</h2></div><p class="tile__line">The city has these things now. Say it here when they are back with their owner.</p><ul class="vk-offers" role="list">${loan.map((o) => `<li class="vk-offer vk-offer--done">
        ${about(o)}${link(o)}</div></div><div class="vk-loan"><span class="chip ${o.thing.late ? "chip--critical" : "chip--progress"}">${o.thing.late ? "Late, it was due" : "Back by"} ${esc(o.thing.backBy)}</span>${canChange() ? `<button class="btn btn--outline btn--sm" type="button" data-returned="${o.id}">Returned<span class="sr-only">: ${esc(o.what)}</span></button>` : ""}</div></li>`).join("")}</ul></section>` : ""}
    ${done.length ? `<section class="tile" aria-labelledby="done-title"><div class="tile__head"><h2 id="done-title">Answered</h2></div><ul class="vk-offers" role="list">${done.map((o) => `<li class="vk-offer vk-offer--done">
        ${about(o, [])}<p class="vk-for">${answer(o)}</p>${o.received && canChange() ? `<details class="vk-more" data-key="offer-${o.id}"><summary>Correct what was received${icon("i-expand-more", 12)}</summary>${receive(o)}</details>` : ""}</div></div>
        <span class="chip ${o.received ? "chip--resolved" : "chip--closed"}">${end(o)}</span></li>`).join("")}</ul></section>` : ""}`;
}
let refusing = null;
const openNo = sheet("no", async () => {
  const reason = $("no-reason").value.trim();
  if (!reason) { $("no-reason").focus(); return "Write a short reason, so they know why."; }
  const result = await act("decline-offer", { offerId: refusing, reason }, "Sent. They are told, with your reason.", { quiet: true });
  return result.ok ? null : result.error || "That did not work. Please try again.";
});
$("new-offers").addEventListener("click", (e) => {
  const button = e.target.closest("button");
  if (!button) return;
  if (button.dataset.open) {
    chosen = Number(button.dataset.open);
    renderNew();
    $("new-offers").querySelector(`[data-open="${chosen}"]`).focus({ preventScroll: true });
    // On a small screen the offer opens under the list.
    if (matchMedia("(max-width: 1023.98px)").matches) { $("offer-detail").scrollIntoView({ block: "start" }); $("offer-title").focus({ preventScroll: true }); }
  } else if ("acceptOffer" in button.dataset) {
    const select = $("o-link");
    if (!select.value) { select.focus(); toast("Choose the report or the ad this help is for."); return; }
    const [target, id] = select.value.split(":");
    act("accept-offer", { offerId: chosen, [target === "ad" ? "adId" : "reportId"]: id }, "Accepted. They are told. Write down the help when it arrives.");
  } else if ("decline" in button.dataset) {
    refusing = chosen;
    $("no-about").textContent = data.offers.find((o) => o.id === refusing).what;
    openNo();
  }
});
$("offers").addEventListener("click", async (e) => {
  const button = e.target.closest("[data-returned], [data-take-back]");
  if (!button) return;
  const { returned, takeBack } = button.dataset;
  if (returned) act("offer-returned", { offerId: returned }, "Saved. They are told that you gave it back.");
  else if ((await act("take-back-ask", { offerId: takeBack }, "Taken back. They are told that you do not need an answer.")).ok) ($("offers").querySelector("[data-take-back]") ?? $("tab-offers")).focus({ preventScroll: true });
});
$("offers").addEventListener("submit", (e) => {
  const form = e.target.closest("[data-receive]");
  if (!form) return;
  e.preventDefault();
  const hours = form.elements.hours?.value ?? "", items = form.elements.items.value.trim();
  if (!hours && !items) { (form.elements.hours ?? form.elements.items).focus(); toast(form.elements.hours ? "Write the hours or the items they gave." : "Write what arrived."); return; }
  act("offer-received", { offerId: form.dataset.receive, hours, items }, "Saved.");
});

// ---------- Best matches for an ad ----------
// The order and the reasons come from the server. Nothing is invited or accepted by itself.
let matchAd = null;   // the ad whose matches are shown
function renderMatches() {
  const box = $("matches"), all = data.matches, m = all.find((x) => x.adId === matchAd) ?? all.find((x) => x.total) ?? all[0];
  box.hidden = !m;
  if (!m) { box.innerHTML = ""; return; }
  matchAd = m.adId;
  const name = (x) => `${esc(x.title)}, ${esc(x.day)}`;
  // Two ads stand side by side, more of them in a list.
  const pick = all.length === 1 ? ""
    : all.length === 2 ? `<div class="segmented vk-match__ads" role="group" aria-label="Your ad">${all.map((x) => `<button type="button" data-match-ad="${x.adId}" aria-pressed="${x === m}"><span>${esc(x.title)}</span><b>${esc(x.day)}</b></button>`).join("")}</div>`
    : `<div class="vk-match__ads"><label class="sr-only" for="match-ad">Your ad</label><select class="select" id="match-ad">${all.map((x) => `<option value="${x.adId}"${x === m ? " selected" : ""}>${name(x)}</option>`).join("")}</select></div>`;
  const row = (b) => {
    const face = !b.thing ? `<span class="sq" aria-hidden="true">${esc(b.initials)}</span>` : b.photo ? `<img class="sq" src="${esc(b.photo)}" alt="" loading="lazy">` : `<span class="sq" aria-hidden="true">${icon("i-pin-truck", 22)}</span>`;
    const title = b.offerId ? `<button class="vk-link" type="button" data-show-offer="${b.offerId}" aria-label="${esc(`See the offer: ${b.name}`)}">${esc(b.name)}</button>` : `<strong>${esc(b.name)}</strong>`;
    const end = !canChange() ? "" : b.offerId ? `<button class="btn btn--ghost btn--sm" type="button" data-use="${b.offerId}">Use it for this ad<span class="sr-only">: ${esc(b.name)}</span></button>`
      : b.invited ? '<span class="chip chip--closed">Invited</span>' : `<button class="btn btn--ghost btn--sm" type="button" data-invite="${b.userId}">Invite<span class="sr-only"> ${esc(b.name)}</span></button>`;
    return `<li class="vk-fit">${face}<div class="vk-fit__text"><p class="vk-fit__name">${title}<span class="chip chip--plain ${b.fits ? "chip--resolved" : "chip--progress"}">${b.fits ? "Fits well" : "Ask first"}</span></p><p>${esc(b.why)}</p></div>${end}</li>`;
  };
  box.innerHTML = `<div class="vk-match__head"><div><h2 id="matches-title" tabindex="-1">Best matches for your ad</h2><p class="tile__line">${all.length === 1 ? `${name(m)}. ` : ""}${canChange() ? "RoadNa suggests. You choose, and they decide." : "RoadNa suggests. The manager chooses, and they decide."}</p></div>${pick}</div>
    ${m.best.length ? `<ul class="vk-fits" role="list">${m.best.map(row).join("")}</ul>` : nothing("No match yet", "People and things show here when their days or skills fit this ad.")}
    ${m.total > m.best.length ? `<p class="tile__line vk-match__more">These are the best ${m.best.length} of ${m.total}. <a href="/admin/volunteers?tab=volunteers&amp;date=${m.date}">See everybody who is free that day</a></p>` : ""}`;
}
$("matches").addEventListener("change", (e) => {
  if (e.target.id !== "match-ad") return;
  matchAd = Number(e.target.value);
  renderMatches();
  $("match-ad").focus();
});
$("matches").addEventListener("click", async (e) => {
  const button = e.target.closest("button");
  if (!button) return;
  const { matchAd: ad, invite, use, showOffer } = button.dataset;
  if (ad) {
    matchAd = Number(ad);
    renderMatches();
    $("matches").querySelector(`[data-match-ad="${ad}"]`).focus({ preventScroll: true });
  } else if (showOffer) {
    if (!$("o-clear").hidden) $("o-clear").click();
    chosen = Number(showOffer);
    renderNew();
    $("offer-detail").scrollIntoView({ block: "start" });
    $("offer-title").focus({ preventScroll: true });
  } else if (invite || use) {
    const at = [...$("matches").querySelectorAll("[data-invite], [data-use]")].indexOf(button);
    const done = invite ? await act("invite", { userId: invite, adId: matchAd }, "Invitation sent. They show under Ads if they apply.")
      : await act("accept-offer", { offerId: use, adId: matchAd }, "Accepted for this ad. They are told. Write down the help when it arrives.");
    if (!done.ok) return;
    const left = $("matches").querySelectorAll("[data-invite], [data-use]");
    (left[Math.min(at, left.length - 1)] ?? ($("matches").hidden ? $("tab-offers") : $("matches-title"))).focus({ preventScroll: true });
  }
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
    const words = `${can ? `<strong>Can help with ${can}.</strong> ` : ""}${v.skills ? esc(v.skills) : ""}`;
    const end = !v.available ? '<span class="chip chip--closed">Not available now</span>'
      : canChange() ? `<span class="vk-buttons"><button class="btn btn--outline btn--sm" type="button" data-invite="${v.id}"${open.length ? "" : " disabled"}>Invite<span class="sr-only"> ${esc(v.name)}</span></button>${!v.away && (v.work || !v.hasProfile) ? `<button class="btn btn--outline btn--sm" type="button" data-ask-for="${v.id}">Ask for a report<span class="sr-only">: ${esc(v.name)}</span></button>` : ""}</span>` : '<span class="chip chip--resolved">Ready</span>';
    return `<li class="vk-row"><div class="named">${person(v, esc(v.area) || (v.away ? "Another city" : "Your city"))}</div><div class="vk-note">${words ? `<p>${words}</p>` : ""}${freeTimes(v.times) || "<p>Has not said yet when they are free.</p>"}</div>${end}</li>`;
  }).join("") || `<li>${data.volunteersAll ? nothing("Nobody matches", "Choose another day, date or kind of help.") : nothing("No volunteers yet", "People show here once they sign the volunteer rules or choose your city.")}</li>`;
}
// A day of the week or one date: the last one chosen counts. This runs before js/list.js asks the server.
$("v-day").addEventListener("change", () => { if ($("v-day").value) $("v-date").value = ""; });
$("v-date").addEventListener("change", () => { if ($("v-date").value) { $("v-day").value = ""; $("v-day").dispatchEvent(new CustomEvent("select:sync", { bubbles: true })); } });
let asking = null;   // the volunteer the box "Ask for a report" is about
const openAsk = sheet("help", async () => {
  const report = $("help-report"), what = $("help-what"), day = $("help-day");
  if (!report.value) { report.focus(); return "Choose the report."; }
  if (what.value.trim().length < 5) { what.focus(); return "Say what help you need, in a few words."; }
  if (!day.value) { day.focus(); return "Choose the day."; }
  const result = await act("ask-for-report", { userId: asking.id, reportId: report.value, what: what.value.trim(), day: day.value, from: $("help-from").value, to: $("help-to").value },
    `Sent. ${asking.name} says yes or no, and you get a message.`, { quiet: true });
  return result.ok ? null : result.error || "That did not work. Please try again.";
});
$("vols").addEventListener("click", (e) => {
  const askFor = e.target.closest("[data-ask-for]")?.dataset.askFor;
  if (askFor) {
    asking = data.volunteers.find((v) => String(v.id) === askFor);
    $("help-title").textContent = `Ask ${asking.name}`;
    $("help-free").innerHTML = freeTimes(asking.times) || "<p>They have not said yet when they are free.</p>";
    openAsk();
    return;
  }
  const button = e.target.closest("[data-invite]");
  if (button && $("v-ad").value) act("invite", { userId: button.dataset.invite, adId: $("v-ad").value }, "Invitation sent. They show under Ads if they apply.");
});

// ---------- Volunteer rules (the code calls them policy) ----------
// The text is one block: paragraphs are separated by a blank line; a paragraph's first line is its rule name when it has more lines.
function renderPolicy() {
  const p = data.policy;
  $("pol-ver").textContent = p ? `(version ${p.version})` : "";
  $("pol-updated").textContent = p ? `Published ${p.published}. ${p.changes || ""}` : "This city has no volunteer rules yet. People can only volunteer after they sign them.";
  $("pol-list").innerHTML = p ? p.body.split(/\r?\n\s*\r?\n/).map((part) => {
    const lines = part.trim().split(/\r?\n/);
    return lines.length > 1 ? `<li><strong>${esc(lines[0])}</strong><span>${esc(lines.slice(1).join(" "))}</span></li>` : `<li><span>${esc(lines[0])}</span></li>`;
  }).join("") : "";
}
const openPolicy = sheet("pol", async () => {
  const body = $("pol-body").value.trim(), changes = $("pol-what").value.trim();
  if (!body) { $("pol-body").focus(); return "Write the rules."; }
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
  fillReports($("p-report"), "No report, general help");
  fillReports($("help-report"), "Choose a report");
}
function fillReports(box, none) {
  if (!box) return;
  const chosen = box.selectedOptions[0];
  box.innerHTML = `<option value="">${none}</option>` + data.reports.map((r) => `<option value="${r.id}" data-note="${esc(r.area || "")}">${esc(r.label)}</option>`).join("");
  // A report found by searching is not among the newest ones: it stays chosen all the same.
  if (chosen?.value) {
    if (![...box.options].some((o) => o.value === chosen.value)) box.append(chosen);
    box.value = chosen.value;
  }
}

// Drawing again keeps the lists that were open, and gives the bars their size.
function renderAll() {
  const open = [...document.querySelectorAll("details[data-key][open]")].map((d) => d.dataset.key);
  stats(); renderReportChoices(); renderAds(); renderOffers(); renderMatches(); renderVolunteers(); renderPolicy();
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
