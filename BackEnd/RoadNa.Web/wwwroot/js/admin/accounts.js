"use strict";

// Accounts and teams (super admin). The tables are drawn by the server. This script filters the staff table, switches tabs,
// and sends the two small POSTs (/admin/accounts/add and /admin/accounts/set-active), then reloads to show the new state.
const { post, toast } = window.RoadNa;
const $ = (id) => document.getElementById(id);

// Search
$("staff-search").addEventListener("input", () => {
  const q = $("staff-search").value.trim().toLowerCase();
  let shown = 0;
  for (const row of $("staff-rows").rows) { const match = !q || row.dataset.search.includes(q); row.hidden = !match; if (match) shown += 1; }
  $("staff-empty").hidden = shown > 0;
});

// Turn an account off or on
$("staff-rows").addEventListener("click", async (e) => {
  const button = e.target.closest("[data-toggle]");
  if (!button) return;
  const turnOn = button.dataset.active !== "true";
  const result = await post("/admin/accounts/set-active", { userId: button.closest("tr").dataset.id, active: turnOn });
  if (result.ok) location.reload();
});

// Add an account. The departments offered are the ones of the chosen city.
const city = $("add-city"), dept = $("add-dept");
const showDepartments = () => {
  for (const option of dept.options) option.hidden = option.value !== "" && option.dataset.city !== city.value;
  if (dept.selectedOptions[0]?.hidden) dept.value = "";
};
city.addEventListener("change", showDepartments);
showDepartments();
$("add-form").addEventListener("submit", async (e) => {
  e.preventDefault();
  $("add-error").hidden = true;
  const result = await post("/admin/accounts/add", { name: $("add-name").value, email: $("add-email").value, role: $("add-role").value, municipalityId: city.value, departmentId: dept.value, jobTitle: $("add-job").value });
  if (!result.ok) { $("add-error").textContent = result.error || "That did not work."; $("add-error").hidden = false; return; }
  toast("Account created. The person was emailed a link to choose a password.");
  setTimeout(() => location.reload(), 900);
});

// Tabs (arrow keys move between them)
const tabs = [...document.querySelectorAll(".acc-tabs [role=tab]")];
const select = (tab) => tabs.forEach((t) => {
  const on = t === tab;
  t.setAttribute("aria-selected", String(on));
  t.tabIndex = on ? 0 : -1;
  $(t.getAttribute("aria-controls")).hidden = !on;
});
tabs.forEach((t, i) => {
  t.addEventListener("click", () => select(t));
  t.addEventListener("keydown", (e) => {
    if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return;
    e.preventDefault();
    const next = tabs[(i + (e.key === "ArrowRight" ? 1 : tabs.length - 1)) % tabs.length];
    next.focus();
    select(next);
  });
});
