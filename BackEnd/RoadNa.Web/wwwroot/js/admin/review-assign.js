"use strict";

// The review screen. The server draws the reports (a page at a time, js/list.js), the banners and the crews;
// this script opens a report, puts the crews that can fix it first, and sends the three actions (assign, reject, merge).
// After an action it reloads the page, so what you see is always what the server saved.
const main = document.querySelector("#main");
const canAct = main.dataset.canAct === "true";
const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
const el = (selector) => document.querySelector(selector);

const items = () => [...document.querySelectorAll(".q-item")];   // the list is replaced by a search, a tab or a page
const teams = [...document.querySelectorAll(".crew-opt")].map((row) => ({
  row, id: row.dataset.teamId, input: row.querySelector("input"), name: row.dataset.name, dept: row.dataset.dept,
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
const queue = el(".queue");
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
  const body = new URLSearchParams({ __RequestVerificationToken: token, photos: current.dataset.seen, ...data });
  try {
    const response = await fetch(`/admin/review-assign/${action}/${id}`, { method: "POST", body, credentials: "same-origin" });
    const reply = await response.json();
    if (reply.look) {
      // The resident changed the photos while this page was open: nothing was saved. The same report opens again with the new ones.
      try { sessionStorage.setItem(KEEP, reply.error); } catch { /* the new photos show anyway */ }
      window.location.assign(`/admin/review-assign?q=${encodeURIComponent(current.dataset.ref)}`);
      return false;
    }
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

// ----- The crews for the open report -----
// The crews of its department come first and the free ones can be chosen; every other crew stays below, to look at.
// The crew that just had the job comes after the other free ones, so it is not offered again first.
const renderTeams = () => {
  const own = current ? teams.filter((t) => t.dept === currentDept()) : [];
  const had = (t) => t.id === current?.dataset.returnedTeam;
  own.sort((a, b) => Number(a.busy) - Number(b.busy) || Number(had(a)) - Number(had(b)));
  const free = own.filter((t) => !t.busy);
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
  const d = current?.dataset, is = (cat, prio) => catSelect.value === cat && currentPriority() === prio;
  overrideNote.hidden = !current || is(d.cat, d.prio) || is(d.cardCat, d.cardPrio);
  document.dispatchEvent(new CustomEvent("review:form"));   // for the AI card (review-card.js)
};
const showDepartment = () => { deptName.textContent = catSelect.selectedOptions[0]?.dataset.deptName || ""; };

// ----- All photos of the resident. One added after the report was sent says so. -----
const showPhotos = (photos) => {
  const box = el("#d-photos"), row = box.querySelector(".detail__thumbs"), note = el("#d-photo-note"), later = photos.filter((p) => p.added).length;
  detail.photo.hidden = !photos.length;
  box.hidden = photos.length < 2 && !later;
  row.hidden = photos.length < 2;
  const show = (at) => {
    if (!photos.length) return;
    detail.photo.src = photos[at].url;
    note.textContent = photos[at].added ? `Added later, ${photos[at].added}` : later ? "Sent with the report" : "";
    [...row.children].forEach((b, i) => b.setAttribute("aria-pressed", String(i === at)));
  };
  row.replaceChildren(...photos.map((p, i) => {
    const button = Object.assign(document.createElement("button"), { type: "button" });
    button.setAttribute("aria-label", `Photo ${i + 1}${p.added ? ", added later" : ""}`);
    button.append(Object.assign(new Image(72, 54), { src: p.url, alt: "" }));
    button.addEventListener("click", () => show(i));
    return button;
  }));
  show(0);
};

// ----- Ask the resident for another photo (while the report is new, once a day) -----
const askBox = el("#ask-box"), askButton = el("#ask-btn");
const showAsk = (open) => { askBox.hidden = !open; askButton.setAttribute("aria-expanded", String(open)); };
const renderAsk = () => {
  const d = current.dataset, said = [d.asked, d.newPhoto].filter(Boolean).join(". ");
  askButton.hidden = !canAct || d.mayAsk === "false";
  el("#ask-said").textContent = said;
  el("#d-ask").hidden = d.status !== "review" || (askButton.hidden && !said);
};
askButton.addEventListener("click", () => showAsk(askBox.hidden));
el("#ask-send").addEventListener("click", async () => {
  const item = current, send = el("#ask-send");
  send.disabled = true;
  const reply = await window.RoadNa.post(`/admin/review-assign/ask-photo/${item.dataset.id}`, { reason: askBox.querySelector("input:checked").value });
  send.disabled = false;
  if (!reply.ok) return;
  item.dataset.asked = reply.message;
  item.dataset.mayAsk = "false";
  item.dataset.newPhoto = "";
  item.querySelector(".q-item__new")?.remove();
  if (item !== current) return;
  showAsk(false);
  renderAsk();
  detail.title.focus({ preventScroll: true });
});

// ----- Selecting a report -----
const markSelected = () => items().forEach((i) => { i.classList.toggle("is-selected", i === current); i.setAttribute("aria-pressed", String(i === current)); });
const select = (item) => {
  current = item;
  markSelected();
  const none = !item;
  el("#detail").hidden = none;
  el("#decision-act").hidden = none;
  if (none) { renderTeams(); document.dispatchEvent(new CustomEvent("review:open", { detail: { id: null } })); return; }
  const d = item.dataset;
  showPhotos(JSON.parse(d.photos || "[]"));
  showAsk(false);
  askBox.querySelector('input[value=""]').checked = true;
  renderAsk();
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
  detail.state.textContent = d.status === "review" ? "New" : returned ? "Back from a crew" : "Waiting for a crew";
  checkOverride();
  renderTeams();
  document.dispatchEvent(new CustomEvent("review:open", { detail: { id: d.id } }));
};

const showReject = (open) => { rejectBox.hidden = !open; el("#reject-btn").setAttribute("aria-expanded", String(open)); };
// On a phone the open report is below the list, so go to it.
const goToDetail = () => { if (el("#detail").offsetTop > el(".queue").offsetTop) { el("#detail").scrollIntoView({ block: "start" }); detail.title.focus({ preventScroll: true }); } };
queue.addEventListener("click", (event) => {
  const item = event.target.closest(".q-item");
  if (item) { select(item); goToDetail(); }
});
catSelect.addEventListener("change", () => { showDepartment(); renderTeams(); checkOverride(); });
prioGroup.querySelectorAll("button").forEach((b) => b.addEventListener("click", () => { setPriority(b.dataset.prio); renderTeams(); checkOverride(); }));

// "Use this" on the AI card: the same as choosing both by hand.
document.addEventListener("review:use", ({ detail: { categoryId, priority } }) => {
  catSelect.value = categoryId;
  setPriority(priority);
  showDepartment(); renderTeams(); checkOverride();
});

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
// The report of a banner may be on another tab or page: then the server searches for it by its number.
const open = (banner) => {
  const item = items().find((i) => i.dataset.id === banner.dataset.id);
  if (!item) { window.location.assign(banner.dataset.href); return; }
  select(item);
  item.scrollIntoView({ block: "nearest" });
  goToDetail();
};
el("#emergency-go").addEventListener("click", () => open(el("#emergency-banner")));
el("#free-go").addEventListener("click", () => open(el("#free-banner")));

// ----- A new tab, search or page -----
document.addEventListener("list:swapped", () => {
  const kept = items().find((i) => i.dataset.id === current?.dataset.id);
  if (!kept) { select(items()[0] ?? null); return; }
  current = kept;   // the same report stays open, with what the reviewer already changed
  markSelected();
});

// ----- View only: everyone but the reviewer can look, not change -----
if (!canAct) {
  ["#confirm-btn", "#reject-btn", "#reject-confirm", "#merge-btn"].forEach((selector) => {
    const button = el(selector);
    button.disabled = true;
    button.title = "View only for your role";
  });
}

select(items()[0] ?? null);
