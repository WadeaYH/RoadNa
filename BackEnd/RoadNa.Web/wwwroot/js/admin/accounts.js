"use strict";

// Accounts and teams (super admin). The server draws, searches and pages the lists (js/list.js). This script shows the card of the
// person who was picked, and sends the two small POSTs (/admin/accounts/add and /admin/accounts/set-active).
const { post, esc, ask, reload } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const icon = (name, size = 18) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${name}"/></svg>`;

// ---------- The card of one person: beside the list, or right under the person when the page is narrow ----------
const card = $("person-card"), side = $("staff-side"), narrow = new ResizeObserver(() => place());
let chosen = null;
const place = () => {
  const under = chosen?.isConnected && $("panel-staff").clientWidth < 900 && $("panel-staff").clientWidth > 0;
  const home = under ? chosen.parentElement : side;
  if (card.parentElement !== home) { if (under) home.append(card); else side.prepend(card); }
};
narrow.observe($("panel-staff"));
const show = (person) => {
  const d = person.dataset, on = d.active === "true";
  chosen?.setAttribute("aria-expanded", "false");
  chosen = person;
  chosen.setAttribute("aria-expanded", "true");
  const line = (name, value) => (value ? `<div><dt>${name}</dt><dd>${esc(value)}</dd></div>` : "");
  card.innerHTML = `<div class="tile__head"><h2 id="person-name">${esc(d.name)}</h2>${on ? "" : '<span class="chip chip--closed">Turned off</span>'}</div>
    <dl class="card-person__facts">${line("Role", d.roleName)}${line("Job title", d.job)}${line("City", d.city)}${line("Department", d.dept)}${line("Crew", d.team)}${line("Email", d.email)}${line("Last here", d.seen)}</dl>
    ${d.fixed === "true" ? `<p class="look-only">${icon("i-lock")}The super admin account cannot be turned off here.</p>` : `<button class="btn ${on ? "btn--danger" : "btn--primary"} btn--block" type="button" data-toggle>${on ? "Turn this account off" : "Turn this account on"}</button>`}
    ${person.querySelector(".face-photo") ? `<button class="btn btn--outline btn--block card__more" type="button" data-remove-photo>Remove the photo</button>` : ""}`;
  place();
};
// The rows are replaced when the page or the search changes, so the listener sits on the panel.
$("panel-staff").addEventListener("click", (event) => { const person = event.target.closest(".person"); if (person) show(person); });
document.addEventListener("list:swapped", () => {
  const again = chosen && document.querySelector(`#staff-rows .person[data-id="${chosen.dataset.id}"]`);
  if (again) { chosen = again; chosen.setAttribute("aria-expanded", "true"); }
  place();
  keepTab();
});
card.addEventListener("click", async (event) => {
  if (event.target.closest("[data-remove-photo]")) {
    const { id, name } = chosen.dataset;
    if (await ask({ title: `Remove the photo of ${name}?`, text: "Their initials show again. They can add another photo.", yes: "Remove photo", danger: true, work: () => post("/account/remove-photo", { person: id }) })) reload("The photo is removed.");
    return;
  }
  if (!event.target.closest("[data-toggle]")) return;
  const d = chosen.dataset, on = d.active === "true";
  const send = () => post("/admin/accounts/set-active", { userId: d.id, active: !on });
  const done = await ask(on
    ? { title: `Turn off the account of ${d.name}?`, yes: "Turn it off", danger: true, work: send, points: ["They can no longer sign in.", "Their past work, notes and photos stay.", "You can turn the account on again at any time."] }
    : { title: `Turn on the account of ${d.name}?`, yes: "Turn it on", work: send, points: ["They can sign in again with their own password.", `They get back the role ${d.roleName}${d.city ? `, ${d.city}` : ""}.`] });
  if (done) reload(on ? "The account is turned off." : "The account is turned on.");
});

// ---------- Names to look at. The account keeps working, whatever is pressed. ----------
$("names")?.addEventListener("click", async (event) => {
  const row = event.target.closest("li"), data = { userId: row?.dataset.id };
  if (event.target.closest("[data-name-fine]") && (await post("/admin/accounts/name-fine", data)).ok) reload("The name is off the list.");
  if (event.target.closest("[data-name-ask]")) {
    const done = await ask({ title: `Ask ${row.dataset.name} for the real name?`, yes: "Send the message", work: () => post("/admin/accounts/ask-name", data), points: ["They get a message with a link to their profile.", "Their account keeps working."] });
    if (done) reload("The message is sent.");
  }
});

// ---------- Add a person. The departments offered are the ones of the chosen city. ----------
const city = $("add-city"), dept = $("add-dept");
const showDepartments = () => {
  for (const option of dept.options) option.hidden = option.disabled = option.value !== "" && option.dataset.city !== city.value;
  if (dept.selectedOptions[0]?.hidden) dept.value = "";
};
city.addEventListener("change", showDepartments);
showDepartments();
$("add-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  $("add-error").hidden = true;
  const result = await post("/admin/accounts/add", { name: $("add-name").value, email: $("add-email").value, role: $("add-role").value, municipalityId: city.value, departmentId: dept.value, jobTitle: $("add-job").value }, { quiet: true });
  if (!result.ok) { $("add-error").textContent = result.error || "That did not work. Please try again."; $("add-error").hidden = false; return; }
  reload("The account is made. They choose their own password.");
});

// ---------- Tabs (the arrow keys move between them) ----------
const tabs = [...document.querySelectorAll(".acc-tabs [role=tab]")];
// The open tab is in the address too, so Back and a reload come to it again.
const keepTab = () => {
  const url = new URL(location.href), name = tabs.find((t) => t.getAttribute("aria-selected") === "true").dataset.tab;
  if (name === "staff" && !url.searchParams.has("crews")) url.searchParams.delete("tab"); else url.searchParams.set("tab", name);   // "staff" is written only when ?crews= would open the crews
  history.replaceState(history.state, "", url);
};
const select = (tab) => {
  tabs.forEach((t) => { const on = t === tab; t.setAttribute("aria-selected", String(on)); t.tabIndex = on ? 0 : -1; $(t.getAttribute("aria-controls")).hidden = !on; });
  keepTab();
};
tabs.forEach((t, i) => {
  t.addEventListener("click", () => select(t));
  t.addEventListener("keydown", (event) => {
    const step = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
    if (!step) return;
    event.preventDefault();
    const next = tabs[(i + step + tabs.length) % tabs.length];
    next.focus();
    select(next);
  });
});
