"use strict";

// The review screen. The server draws the reports, the banners and the crews;
// this script opens a report, puts the crews that can fix it first, and sends the three actions (assign, reject, merge).
// After an action it reloads the page, so what you see is always what the server saved.
const main = document.querySelector("#main");
const canAct = main.dataset.canAct === "true";
const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
const el = (selector) => document.querySelector(selector);

const items = [...document.querySelectorAll(".q-item")];
const teams = [...document.querySelectorAll(".crew-opt")].map((row) => ({
  row, input: row.querySelector("input"), name: row.dataset.name, dept: row.dataset.dept,
  busy: Boolean(row.dataset.busy), canBePulled: row.dataset.pull === "true",
}));
const detail = {
  photo: el("#d-photo"), id: el("#d-id"), state: el("#d-state"), title: el("#detail-title"),
  desc: el("#d-desc"), place: el("#d-place"), time: el("#d-time"), reporter: el("#d-reporter"),
  flagsRow: el("#d-flags-row"), flags: el("#d-flags"),
  aiCat: el("#d-ai-cat"), aiPrio: el("#d-ai-prio"), aiSummary: el("#d-ai-summary"),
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
const otherTeams = el("#teams-list");
const teamNote = el("#team-note");
const toast = el("#toast");
const search = el("#queue-search");
const empty = el("#queue-empty");
const list = el("#queue-list");
const tabs = [...document.querySelectorAll("[data-tab]")];

const EMPTY = {
  review: ["Nothing to review", "New reports appear here as soon as residents send them."],
  waiting: ["No report is waiting", "A report waits here when no crew of its department is free."],
  returned: ["No returned jobs", "When a crew cannot finish a job, it comes back here with their reason."],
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
  const [title, text] = q ? ["No report matches", "Try another word, a number or an area."] : EMPTY[tab];
  el("#empty-title").textContent = title;
  el("#empty-text").textContent = text;
};
const showTab = (name) => {
  tab = name;
  tabs.forEach((b) => { const on = b.dataset.tab === name; b.setAttribute("aria-pressed", String(on)); });
  filterList();
};
const firstVisible = () => items.find((i) => i.dataset.status === tab && !i.closest("li").hidden) || null;

// ----- The crews for the open report -----
// The crews of its department come first and the free ones can be chosen; every other crew stays below, to look at.
const renderTeams = () => {
  const own = current ? teams.filter((t) => t.dept === currentDept()) : [];
  const free = own.filter((t) => !t.busy);
  own.sort((a, b) => Number(a.busy) - Number(b.busy));
  teams.forEach((t) => {
    const mine = own.includes(t);
    t.input.disabled = !mine || t.busy || !canAct;
    t.input.checked = false;
    if (!mine) otherTeams.append(t.row);
  });
  own.forEach((t) => teamOptions.append(t.row));
  if (free[0] && canAct) free[0].input.checked = true;
  el("#others").hidden = teams.length > 0 && own.length === teams.length;
  el("#others-title").textContent = current ? "Other crews" : "All crews";
  renderSend(own, free);
};
const renderSend = (own, free) => {
  const waiting = Boolean(current) && current.dataset.status !== "review";
  const emergency = !free.length && currentPriority() === "critical" && own.some((t) => t.canBePulled);
  let note = "", label = "Send the crew", ready = true;
  if (emergency) {
    note = "No crew is free. A crew that is on the way or has just arrived will be sent here, and its current job is paused.";
    label = "Send now (emergency)";
  } else if (!free.length) {
    note = own.length ? "No crew of this department is free now." : "No crew is set up for this department.";
    note += waiting ? " The report keeps waiting." : own.length ? " The report can wait in the list." : "";
    label = waiting ? "Waiting for a crew" : "Add to the waiting list";
    ready = !waiting && own.length > 0;
  }
  teamNote.hidden = !note;
  teamNote.textContent = note;
  teamNote.classList.toggle("is-urgent", emergency);
  confirmBtn.textContent = label;
  confirmBtn.disabled = !canAct || !ready;
  if (free.length) nameCrew();
};
// The button says which crew it sends.
const nameCrew = () => {
  const picked = teams.find((t) => t.input.checked);
  confirmBtn.textContent = picked ? `Send ${picked.name}` : "Send the crew";
};
teams.forEach((t) => t.input.addEventListener("change", nameCrew));

// ----- Where it is: one small map that moves to the open report -----
let map = null, place = null;
const showPlace = (lat, lng) => {
  if (!window.RoadNaMap) return;
  map ??= window.RoadNaMap.create(el("#d-map"), { still: true, zoom: 16, center: [lat, lng] });
  if (!map) return;
  map.setView([lat, lng], 16, { animate: false });
  if (place) place.setLatLng([lat, lng]);
  else place = window.RoadNaMap.pin(map, { lat, lng, tone: "red", size: "sm", interactive: false });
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
  el("#decision-act").hidden = none;
  if (none) { renderTeams(); return; }
  const d = item.dataset;
  detail.photo.hidden = !d.photo;
  if (d.photo) detail.photo.src = d.photo;
  showPlace(Number(d.lat), Number(d.lng));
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
  detail.aiPrio.textContent = aiPrio;
  detail.aiSummary.textContent = d.aiSummary || "";
  detail.dupRow.hidden = !d.dup;
  detail.dup.textContent = d.dup;
  setPriority(d.prio);
  showDepartment();
  showReject(false);
  const returned = d.status === "returned";
  result.hidden = !returned;
  if (returned) result.textContent = `${d.returned}. Give it to another crew, or turn it down.`;
  detail.state.className = d.status === "review" ? "chip chip--submitted" : returned ? "chip chip--reopened" : "chip chip--progress";
  detail.state.textContent = d.status === "review" ? "New" : returned ? "Returned by a crew" : "Waiting for a crew";
  checkOverride();
  renderTeams();
};

const showReject = (open) => { rejectBox.hidden = !open; el("#reject-btn").setAttribute("aria-expanded", String(open)); };
// On a phone the open report is below the list, so go to it.
const goToDetail = () => { if (el("#detail").offsetTop > el(".queue").offsetTop) { el("#detail").scrollIntoView({ block: "start" }); detail.title.focus({ preventScroll: true }); } };
items.forEach((item) => item.addEventListener("click", () => { select(item); goToDetail(); }));
catSelect.addEventListener("change", () => { showDepartment(); renderTeams(); checkOverride(); });
prioGroup.querySelectorAll("button").forEach((b) => b.addEventListener("click", () => { setPriority(b.dataset.prio); renderTeams(); checkOverride(); }));

// ----- Decisions -----
form.addEventListener("submit", (event) => {
  event.preventDefault();
  if (!canAct || !current) return;
  const data = { priority: currentPriority(), categoryId: catSelect.value };
  const picked = form.querySelector('input[name="team"]:checked');
  if (picked) data.teamId = picked.value; // no team = the server picks one, or pulls a crew for an emergency
  send("assign", current.dataset.id, data);
});
el("#reject-btn").addEventListener("click", () => { showReject(rejectBox.hidden); });
el("#reject-confirm").addEventListener("click", () => { if (canAct && current) send("reject", current.dataset.id, { reason: el("#reject-reason").value }); });
el("#merge-btn").addEventListener("click", () => { if (canAct && current) send("merge", current.dataset.id, { intoId: current.dataset.dupId }); });

// ----- Banners -----
const open = (id, name) => {
  const item = items.find((i) => i.dataset.id === id);
  if (!item) return;
  showTab(name || item.dataset.status);
  select(item);
  item.scrollIntoView({ block: "nearest" });
  goToDetail();
};
el("#emergency-go").addEventListener("click", () => open(el("#emergency-banner").dataset.id));
el("#free-go").addEventListener("click", () => open(el("#free-banner").dataset.id));

// ----- Tabs and search -----
tabs.forEach((button) => button.addEventListener("click", () => { showTab(button.dataset.tab); select(firstVisible()); }));
search.addEventListener("input", () => { filterList(); if (!current || current.closest("li").hidden) select(firstVisible()); });
// A query from the top-bar search arrives as ?q=.
const incoming = new URL(window.location.href).searchParams.get("q");
if (incoming) search.value = incoming;

// ----- View only: everyone but the reviewer can look, not change -----
if (!canAct) {
  ["#confirm-btn", "#reject-btn", "#reject-confirm", "#merge-btn"].forEach((selector) => {
    const button = el(selector);
    button.disabled = true;
    button.title = "View only for your role";
  });
}

// A searched report opens in the tab that holds it.
const holds = (tab) => { showTab(tab); return firstVisible(); };
if (!incoming || !["review", "waiting", "returned"].some(holds)) showTab("review");
select(firstVisible());
