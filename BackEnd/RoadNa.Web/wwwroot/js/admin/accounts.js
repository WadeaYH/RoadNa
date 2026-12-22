"use strict";

// Accounts and teams (super admin). The lists are drawn by the server. This script filters the people, shows the card of the
// person who was picked, and sends the two small POSTs (/admin/accounts/add and /admin/accounts/set-active).
const { post, esc, ask, reload } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const icon = (name, size = 18) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${name}"/></svg>`;

// ---------- Search and the role pills. A long list starts with the first ten. ----------
const FIRST = 10, rows = [...$("staff-rows").children], pills = [...document.querySelectorAll("[data-roles]")];
let all = false;
const list = () => {
  const q = $("staff-search").value.trim().toLowerCase(), roles = pills.find((p) => p.getAttribute("aria-pressed") === "true").dataset.roles;
  const found = rows.filter((row) => (!roles || roles.split(" ").includes(row.dataset.role)) && (!q || row.dataset.search.includes(q)));
  rows.forEach((row) => { const at = found.indexOf(row); row.hidden = at < 0 || (!all && at >= FIRST); });
  $("staff-empty").hidden = found.length > 0;
  $("staff-more").hidden = found.length <= FIRST;
  $("staff-more").textContent = all ? "Show fewer" : `Show all ${found.length}`;
};
$("staff-search").addEventListener("input", list);
$("staff-more").addEventListener("click", () => { all = !all; list(); });
pills.forEach((pill) => pill.addEventListener("click", () => { pills.forEach((p) => p.setAttribute("aria-pressed", String(p === pill))); list(); }));
list();

// ---------- The card of one person: beside the list, or right under the person when the page is narrow ----------
const card = $("person-card"), side = $("staff-side"), narrow = new ResizeObserver(() => place());
let chosen = null;
const place = () => {
  const under = chosen && $("panel-staff").clientWidth < 900 && $("panel-staff").clientWidth > 0;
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
    <dl class="card-person__facts">${line("Role", d.roleName)}${line("Job title", d.job)}${line("City", d.city)}${line("Department", d.dept)}${line("Crew", d.team)}${line("Email", d.email)}</dl>
    ${d.fixed === "true" ? `<p class="look-only">${icon("i-lock")}The super admin account cannot be turned off here.</p>` : `<button class="btn ${on ? "btn--danger" : "btn--primary"} btn--block" type="button" data-toggle>${on ? "Turn this account off" : "Turn this account on"}</button>`}`;
  place();
};
$("staff-rows").addEventListener("click", (event) => { const person = event.target.closest(".person"); if (person) show(person); });
card.addEventListener("click", async (event) => {
  if (!event.target.closest("[data-toggle]")) return;
  const d = chosen.dataset, on = d.active === "true";
  const send = () => post("/admin/accounts/set-active", { userId: d.id, active: !on });
  const done = await ask(on
    ? { title: `Turn off the account of ${d.name}?`, yes: "Turn it off", danger: true, work: send, points: ["They can no longer sign in.", "Their past work, notes and photos stay.", "You can turn the account on again at any time."] }
    : { title: `Turn on the account of ${d.name}?`, yes: "Turn it on", work: send, points: ["They can sign in again with their own password.", `They get back the role ${d.roleName}${d.city ? `, ${d.city}` : ""}.`] });
  if (done) reload(on ? "The account is turned off." : "The account is turned on.");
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
  const result = await post("/admin/accounts/add", { name: $("add-name").value, email: $("add-email").value, role: $("add-role").value, municipalityId: city.value, departmentId: dept.value, jobTitle: $("add-job").value });
  if (!result.ok) { $("add-error").textContent = result.error || "That did not work. Please try again."; $("add-error").hidden = false; return; }
  reload("The account is made. They choose their own password.");
});

// ---------- Tabs (the arrow keys move between them) ----------
const tabs = [...document.querySelectorAll(".acc-tabs [role=tab]")];
const select = (tab) => tabs.forEach((t) => { const on = t === tab; t.setAttribute("aria-selected", String(on)); t.tabIndex = on ? 0 : -1; $(t.getAttribute("aria-controls")).hidden = !on; });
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
