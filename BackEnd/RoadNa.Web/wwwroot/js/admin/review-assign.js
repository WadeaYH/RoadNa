"use strict";

// The review screen. The server draws the queue, the AI card data, the banners and the teams board;
// this script selects a report, shows its details, and sends the three actions (assign, reject, merge).
// After an action it reloads the page, so what you see is always what the server saved.
const main = document.querySelector("#main");
const canAct = main.dataset.canAct === "true";
const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
const el = (selector) => document.querySelector(selector);

const items = [...document.querySelectorAll(".q-item")];
const teams = [...document.querySelectorAll(".team-row[data-team-id]")].map((row) => ({
  id: row.dataset.teamId, name: row.dataset.name, dept: row.dataset.dept,
  busy: row.dataset.busy || "", busyLabel: row.dataset.busyLabel || "", canBePulled: row.dataset.pull === "true",
}));
const detail = {
  photo: el("#d-photo"), photoImg: el("#d-photo-img"), id: el("#d-id"), state: el("#d-state"), title: el("#detail-title"),
  desc: el("#d-desc"), place: el("#d-place"), time: el("#d-time"), reporter: el("#d-reporter"),
  flagsRow: el("#d-flags-row"), flags: el("#d-flags"),
  aiCat: el("#d-ai-cat"), aiPrio: el("#d-ai-prio"), aiSummary: el("#d-ai-summary"), aiSummaryRow: el("#d-ai-summary-row"),
  dupRow: el("#d-dup-row"), dup: el("#d-dup"),
};
const catSelect = el("#cat-select");
const deptName = el("#dept-name");
const prioGroup = el("#prio-group");
const overrideNote = el("#override-note");
const rejectBox = el("#reject-box");
const form = el("#decision");
const result = el("#d-result");
const confirmBtn = el("#confirm-btn");
const teamOptions = el("#team-options");
const teamNote = el("#team-note");
const toast = el("#toast");
const search = el("#queue-search");
const empty = el("#queue-empty");
const list = el("#queue-list");
const tabs = [...document.querySelectorAll(".pill-btn")];

const PRIO_LABEL = { critical: "Critical", high: "High", medium: "Medium", low: "Low" };
const EMPTY = {
  review: ["Nothing to review", "New reports appear here as soon as residents submit them."],
  waiting: ["No reports are waiting", "Reports that need a team and have none free will wait here."],
  returned: ["No returned jobs", "When a team cannot finish a job, it comes back here with their reason."],
};
let tab = "review";
let current = null;
let toastTimer = null;

const showToast = (message) => {
  toast.textContent = message;
  toast.hidden = false;
  window.clearTimeout(toastTimer);
  toastTimer = window.setTimeout(() => { toast.hidden = true; }, 5000);
};
// A message that should survive the reload after an action.
const KEEP = "roadna-review-toast";
try { const kept = sessionStorage.getItem(KEEP); if (kept) { sessionStorage.removeItem(KEEP); showToast(kept); } } catch { /* the toast is a nicety */ }

// POST one action. On success remember the server's message and reload; otherwise show the reason.
const send = (action, id, data = {}) => window.RoadNa.sending(request(action, id, data));
const request = async (action, id, data) => {
  const body = new URLSearchParams({ __RequestVerificationToken: token, ...data });
  try {
    const response = await fetch(`/admin/review-assign/${action}/${id}`, { method: "POST", body, credentials: "same-origin" });
    const reply = await response.json();
    if (!reply.ok) { showToast(reply.error || "That did not work. Please try again."); return false; }
    try { sessionStorage.setItem(KEEP, reply.message || "Done."); } catch { /* ignore */ }
    window.location.reload();
    return true;
  } catch {
    showToast("We could not reach the server. Please try again.");
    return false;
  }
};

const setPriority = (value) => prioGroup.querySelectorAll("button").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.prio === value)));
const currentPriority = () => prioGroup.querySelector('[aria-pressed="true"]')?.dataset.prio;
const currentDept = () => catSelect.selectedOptions[0]?.dataset.dept || "";
const teamsOf = (dept) => teams.filter((t) => t.dept === dept);

// ----- Lists and tabs -----
const filterList = () => {
  const q = search.value.trim().toLowerCase();
  let shown = 0;
  items.forEach((item) => {
    const ok = item.dataset.status === tab && (!q || item.textContent.toLowerCase().includes(q));
    item.closest("li").hidden = !ok;
    if (ok) shown += 1;
  });
  list.hidden = shown === 0;
  empty.hidden = shown !== 0;
  el("#empty-title").textContent = EMPTY[tab][0];
  el("#empty-text").textContent = EMPTY[tab][1];
};
const showTab = (name) => {
  tab = name;
  tabs.forEach((b) => { const on = b.dataset.tab === name; b.classList.toggle("is-active", on); b.setAttribute("aria-pressed", String(on)); });
  filterList();
};
const firstVisible = () => items.find((i) => i.dataset.status === tab && !i.closest("li").hidden) || null;

// ----- Team options for the selected report -----
const renderTeamOptions = () => {
  const list = teamsOf(currentDept());
  teamOptions.textContent = "";
  const free = list.filter((t) => !t.busy);
  const pullable = list.some((t) => t.canBePulled);
  const urgent = currentPriority() === "critical";
  const alreadyWaiting = current && current.dataset.status !== "review";
  list.forEach((team) => {
    const label = document.createElement("label");
    label.className = "team-opt";
    const input = document.createElement("input");
    input.type = "radio";
    input.name = "team";
    input.value = team.id;
    input.disabled = Boolean(team.busy);
    if (!team.busy && team === free[0]) input.checked = true;
    const box = document.createElement("span");
    const strong = document.createElement("strong");
    strong.textContent = team.name;
    const small = document.createElement("small");
    small.textContent = team.busy ? `${team.busyLabel} · ${team.busy}` : "Free now";
    box.append(strong, small);
    label.append(input, box);
    teamOptions.append(label);
  });
  confirmBtn.dataset.emergency = "false";
  if (free.length) {
    teamNote.hidden = true;
    confirmBtn.disabled = false;
    confirmBtn.textContent = "Confirm & assign team";
  } else if (urgent && pullable) {
    teamNote.hidden = false;
    teamNote.textContent = "Emergency: no crew is free, so a crew that is only on the way or has just arrived is pulled. Its current job goes back to \"assigned\" and its leader is told.";
    confirmBtn.disabled = false;
    confirmBtn.dataset.emergency = "true";
    confirmBtn.textContent = "Assign now (emergency)";
  } else {
    teamNote.hidden = false;
    teamNote.textContent = `${list.length ? "No team of this department is free right now." : "No team is set up for this department."} ${alreadyWaiting ? "This report stays on the waiting list until one is free." : "Confirming puts the report on the Waiting for a team list."}`;
    confirmBtn.disabled = alreadyWaiting || !list.length;
    confirmBtn.textContent = alreadyWaiting ? "Waiting for a team" : "Confirm & add to waiting list";
  }
  if (!canAct) confirmBtn.disabled = true;
};

const checkOverride = () => {
  overrideNote.hidden = !current || (catSelect.value === current.dataset.cat && currentPriority() === current.dataset.prio);
};
const showDepartment = () => { deptName.textContent = catSelect.selectedOptions[0]?.dataset.deptName || ""; };

// ----- Selecting a report -----
const select = (item) => {
  current = item;
  items.forEach((i) => { i.classList.toggle("is-selected", i === item); i.setAttribute("aria-pressed", String(i === item)); });
  const none = !item;
  el("#detail").hidden = none;
  form.hidden = none;
  if (none) { result.hidden = true; return; }
  const d = item.dataset;
  detail.photo.dataset.kind = d.icon;
  detail.photoImg.hidden = !d.photo;
  if (d.photo) detail.photoImg.src = d.photo;
  window.RoadNa.reportHelp(el("#d-help"), d.id);
  detail.id.textContent = d.ref;
  detail.title.textContent = d.title;
  detail.desc.textContent = d.desc;
  detail.place.textContent = d.place;
  detail.time.textContent = d.time;
  detail.reporter.textContent = d.reporter;
  detail.flagsRow.hidden = !d.flags;
  detail.flags.textContent = d.flags;
  catSelect.value = d.cat;
  detail.aiCat.textContent = catSelect.selectedOptions[0]?.textContent || "";
  const aiPrio = d.aiPrio || d.prio;
  detail.aiPrio.textContent = PRIO_LABEL[aiPrio] || aiPrio;
  detail.aiPrio.className = "";
  detail.aiSummaryRow.hidden = !d.aiSummary;
  detail.aiSummary.textContent = d.aiSummary || "";
  detail.dupRow.hidden = !d.dup;
  detail.dup.textContent = d.dup;
  setPriority(d.prio);
  showDepartment();
  rejectBox.hidden = true;
  const returned = d.status === "returned";
  result.hidden = !returned;
  if (returned) result.textContent = `${d.returned}. Give it to another team, or reject it.`;
  detail.state.className = d.status === "review" ? "chip chip--submitted" : returned ? "chip chip--reopened" : "chip chip--progress";
  detail.state.textContent = d.status === "review" ? "To review" : returned ? "Returned by a team" : "Waiting for a team";
  checkOverride();
  renderTeamOptions();
};

items.forEach((item) => item.addEventListener("click", () => select(item)));
catSelect.addEventListener("change", () => { showDepartment(); renderTeamOptions(); checkOverride(); });
prioGroup.querySelectorAll("button").forEach((b) => b.addEventListener("click", () => { setPriority(b.dataset.prio); renderTeamOptions(); checkOverride(); }));

// ----- Decisions -----
form.addEventListener("submit", (event) => {
  event.preventDefault();
  if (!canAct || !current) return;
  const data = { priority: currentPriority(), categoryId: catSelect.value };
  const picked = form.querySelector('input[name="team"]:checked');
  if (picked) data.teamId = picked.value; // no team = the server picks one, or pulls a crew for an emergency
  send("assign", current.dataset.id, data);
});
el("#reject-btn").addEventListener("click", () => { rejectBox.hidden = !rejectBox.hidden; });
el("#reject-confirm").addEventListener("click", () => { if (canAct && current) send("reject", current.dataset.id, { reason: el("#reject-reason").value }); });
el("#merge-btn").addEventListener("click", () => { if (canAct && current) send("merge", current.dataset.id, { intoId: current.dataset.dupId }); });

// ----- Banners -----
const open = (id, name) => {
  const item = items.find((i) => i.dataset.id === id);
  if (!item) return;
  showTab(name || item.dataset.status);
  select(item);
  item.scrollIntoView({ block: "nearest" });
};
el("#emergency-go").addEventListener("click", () => open(el("#emergency-banner").dataset.id));
el("#free-go").addEventListener("click", () => { open(el("#free-banner").dataset.id); confirmBtn.focus(); });

// ----- Tabs and search -----
tabs.forEach((button) => button.addEventListener("click", () => { showTab(button.dataset.tab); select(firstVisible()); }));
search.addEventListener("input", () => { filterList(); if (!current || current.closest("li").hidden) select(firstVisible()); });
// A query from the top-bar search arrives as ?q=.
const incoming = new URL(window.location.href).searchParams.get("q");
if (incoming) search.value = incoming;

// ----- View only: everyone but the reviewer can look, not change -----
if (!canAct) {
  ["#confirm-btn", "#reject-btn", "#reject-confirm", "#merge-btn", "#free-go"].forEach((selector) => {
    const button = el(selector);
    button.disabled = true;
    button.title = "View only for your role";
  });
}

showTab("review");
select(firstVisible());
