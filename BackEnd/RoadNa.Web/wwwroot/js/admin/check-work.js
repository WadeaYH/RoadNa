"use strict";

// Supervisor check of completed work (main flow steps 11-13). The server draws the list and each job's
// photos and notes; this script shows the one you pick and sends the decisions (approve, get a
// reassessment, send back). After a decision it reloads the page, so the lists are always the saved ones.
const main = document.querySelector("#main");
const canAct = main.dataset.canAct === "true";
const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
const $ = (id) => document.getElementById(id);

const buttons = [...document.querySelectorAll(".review-item")];
const boxes = [...document.querySelectorAll("[data-check]")];
let tab = "checking";
let current = null;
let suggestion = null;

const toast = (text) => {
  const el = $("toast");
  el.textContent = text;
  el.hidden = false;
  clearTimeout(toast.timer);
  toast.timer = setTimeout(() => { el.hidden = true; }, 5000);
};
const KEEP = "roadna-check-toast";
try { const kept = sessionStorage.getItem(KEEP); if (kept) { sessionStorage.removeItem(KEEP); toast(kept); } } catch { /* the toast is a nicety */ }

// POST one action and return the server's JSON, or null (after showing why) when it did not work.
const post = (action, data) => window.RoadNa.sending(request(action, data));
const request = async (action, data) => {
  const body = new URLSearchParams({ __RequestVerificationToken: token, ...data });
  try {
    const response = await fetch(`/admin/check-work/${action}/${current.dataset.id}`, { method: "POST", body, credentials: "same-origin" });
    const reply = await response.json();
    if (!reply.ok) { toast(reply.error || "That did not work. Please try again."); return null; }
    return reply;
  } catch {
    toast("We could not reach the server. Please try again.");
    return null;
  }
};
const finish = (reply) => {
  try { sessionStorage.setItem(KEEP, reply.message || "Done."); } catch { /* ignore */ }
  window.location.reload();
};

const part = (id, name) => document.querySelector(`.case-data[data-for="${id}"] [data-part="${name}"]`);

function renderList() {
  document.querySelectorAll("[data-tab]").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.tab === tab)));
  const inTab = buttons.filter((b) => b.dataset.status === tab);
  buttons.forEach((b) => { b.closest("li").hidden = b.dataset.status !== tab; });
  if (!inTab.includes(current)) current = inTab[0] || null;
  buttons.forEach((b) => b.setAttribute("aria-current", String(b === current)));
  const none = $("items-empty");
  none.hidden = inTab.length > 0;
  none.textContent = { checking: "No work is waiting for a check.", sent_back: "No job is out for rework.", approved: "No approved jobs yet." }[tab];
}

// The slider puts the newest before photo and the newest after photo on one frame. It shows only when both exist;
// the full photo lists (who took each one, and when) stay below it.
const slideFrame = $("d-slide-frame");
const slideRange = $("d-slide-range");
slideRange.addEventListener("input", () => slideFrame.style.setProperty("--pos", `${slideRange.value}%`));
function showSlide(id) {
  const before = [...part(id, "before").querySelectorAll("img")].pop();
  const after = [...part(id, "after").querySelectorAll("img")].pop();
  $("d-slide").hidden = !(before && after);
  if (!before || !after) return;
  $("d-slide-before").src = before.getAttribute("src");
  $("d-slide-before").alt = before.alt;
  $("d-slide-after").src = after.getAttribute("src");
  $("d-slide-after").alt = after.alt;
  slideRange.value = "50";
  slideFrame.style.setProperty("--pos", "50%");
}

function renderDetail() {
  $("detail").hidden = !current;
  if (!current) return;
  const d = current.dataset;
  $("d-ids").textContent = `${d.code} · Report ${d.ref}`;
  $("d-title").textContent = d.title;
  $("d-meta").textContent = `${d.place} · ${d.team}, ${d.prio} priority`;
  $("d-status").textContent = d.statusLabel;
  $("d-status").className = `chip chip--${d.tone}`;
  $("d-before").innerHTML = part(d.id, "before").innerHTML;
  $("d-after").innerHTML = part(d.id, "after").innerHTML;
  $("d-notes").innerHTML = part(d.id, "notes").innerHTML;
  showSlide(d.id);
  window.RoadNa.reportHelp($("d-help"), d.report);
  $("d-reopened").hidden = !d.reopened;
  $("d-reopened").textContent = d.reopened ? `${d.reopened}. Check the repair again and send the team back if needed.` : "";

  const waiting = d.status === "checking";
  $("d-decide").hidden = !waiting;
  $("sendback-form").hidden = true;
  $("ai-box").hidden = true;
  // Rework limit: a second send-back also escalates the job to the manager
  const reworks = Number(d.sendbacks);
  $("rework-note").hidden = !waiting || !reworks;
  $("rework-note").textContent = `Sent back ${reworks === 1 ? "once" : `${reworks} times`} already. Sending it back again also escalates it to the manager.`;
  boxes.forEach((box) => { box.checked = false; });
  updateApprove();

  $("d-sentback").hidden = d.status !== "sent_back";
  $("d-sentback").innerHTML = d.status === "sent_back" ? part(d.id, "sentback").innerHTML : "";
  $("d-result").hidden = d.status !== "approved";
  $("d-result").className = "review-result";
  $("d-result").textContent = d.result || "";
}

function updateApprove() {
  const missing = boxes.filter((box) => !box.checked).length;
  $("approve-btn").setAttribute("aria-disabled", String(missing > 0));
  $("approve-why").textContent = missing ? `Approve opens when all ${boxes.length} checks are ticked (${missing} left).` : "";
}

const render = () => { renderList(); renderDetail(); };

document.querySelectorAll("[data-tab]").forEach((button) => button.addEventListener("click", () => { tab = button.dataset.tab; current = null; render(); }));
$("items").addEventListener("click", (event) => {
  const item = event.target.closest(".review-item");
  if (!item) return;
  current = item;
  render();
  $("d-title").focus?.();
});
boxes.forEach((box) => box.addEventListener("change", updateApprove));

// Step 12: approve -> report closed and archived.
$("approve-btn").addEventListener("click", async () => {
  if (!canAct || !current) return;
  if ($("approve-btn").getAttribute("aria-disabled") === "true") { toast($("approve-why").textContent); return; }
  const reply = await post("approve", {});
  if (reply) finish(reply);
});

// Step 13: send back -> a suggestion the supervisor can edit -> rework.
$("sendback-btn").addEventListener("click", () => {
  $("sendback-form").hidden = false;
  $("ai-box").hidden = true;
  $("sb-reason").focus();
});
$("sendback-cancel").addEventListener("click", () => { $("sendback-form").hidden = true; });
$("sendback-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  if (!canAct || !current) return;
  const reason = $("sb-reason").value.trim();
  if (reason.length < 5) { $("sb-reason").reportValidity(); return; }
  const reply = await post("reassess", { reason });
  if (!reply) return;
  suggestion = { reason, ...reply };
  $("ai-risk").textContent = reply.risk;
  $("ai-priority").textContent = reply.priority;
  $("ai-work").textContent = reply.work;
  $("ai-note").value = reply.note;
  $("sendback-form").hidden = true;
  $("ai-box").hidden = false;
  $("ai-note").focus();
});
$("ai-cancel").addEventListener("click", () => { $("ai-box").hidden = true; $("sendback-form").hidden = false; });
$("sendback-confirm").addEventListener("click", async () => {
  if (!canAct || !current || !suggestion) return;
  const reply = await post("send-back", { reason: suggestion.reason, note: $("ai-note").value.trim() });
  if (reply) finish(reply);
});

// View only: everyone but the crew's supervisor can look, not decide.
if (!canAct) {
  ["approve-btn", "sendback-btn", "sendback-confirm"].forEach((id) => { $(id).disabled = true; $(id).title = "View only for your role"; });
}

render();
