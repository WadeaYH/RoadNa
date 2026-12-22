"use strict";

// SLA & work orders. The server draws the table. This script filters and searches it, lets a supervisor
// escalate a job (POST /admin/sla-orders/escalate) and a manager save the SLA targets (POST .../settarget).
const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
const rows = [...document.querySelectorAll("#orders tbody tr")];
const tabs = [...document.querySelectorAll(".tab")];
const search = document.querySelector("#orders-search");
const wrap = document.querySelector("#orders-wrap");
const empty = document.querySelector("#orders-empty");
const toast = document.querySelector("#toast");
let filter = "all";
let toastTimer = null;

const showToast = (message) => {
  toast.textContent = message;
  toast.hidden = false;
  window.clearTimeout(toastTimer);
  toastTimer = window.setTimeout(() => { toast.hidden = true; }, 3600);
};

const post = (action, data) => window.RoadNa.sending(request(action, data));
const request = async (action, data) => {
  try {
    const response = await fetch(`/admin/sla-orders/${action}`, { method: "POST", credentials: "same-origin", body: new URLSearchParams({ __RequestVerificationToken: token, ...data }) });
    const result = await response.json();
    if (!result.ok) showToast(result.error || "That did not work. Please try again.");
    return result.ok;
  } catch {
    showToast("We could not reach the server. Please try again.");
    return false;
  }
};

const apply = () => {
  const q = search.value.trim().toLowerCase();
  let shown = 0;
  rows.forEach((row) => {
    const ok = (filter === "all" || row.dataset.sla === filter) && (!q || row.textContent.toLowerCase().includes(q));
    row.classList.toggle("is-hidden", !ok);
    if (ok) shown += 1;
  });
  wrap.hidden = shown === 0;
  empty.hidden = shown !== 0;
  // Say how much of the list is on screen, so the counts in the health card always add up.
  const foot = document.querySelector("#orders-foot");
  if (foot) {
    const total = rows.length, noun = total === 1 ? "work order" : "work orders";
    foot.textContent = shown === total ? `Showing all ${total} open ${noun}. The health counts above use the same list.` : `Showing ${shown} of the ${total} open ${noun}.`;
  }
};

tabs.forEach((tab) => tab.addEventListener("click", () => {
  filter = tab.dataset.filter;
  tabs.forEach((t) => { const on = t === tab; t.classList.toggle("is-active", on); t.setAttribute("aria-pressed", String(on)); });
  apply();
}));
search.addEventListener("input", apply);

// Escalate (supervisor): the manager of the city gets the job with the reason
const escDialog = document.querySelector("#esc-dialog");
if (escDialog) {
  const escReason = document.querySelector("#esc-reason");
  let escRow = null;
  document.querySelectorAll("[data-escalate]").forEach((button) => {
    button.addEventListener("click", () => {
      escRow = button.closest("tr");
      document.querySelector("#esc-about").textContent = `${escRow.querySelector("strong").textContent} goes to the city manager with your reason. They can move a crew or extend the deadline.`;
      escReason.value = "";
      escDialog.showModal();
      escReason.focus();
    });
  });
  document.querySelector("#esc-cancel").addEventListener("click", () => escDialog.close());
  document.querySelector("#esc-form").addEventListener("submit", async (event) => {
    event.preventDefault();
    const reason = escReason.value.trim();
    if (reason.length < 5) { escReason.focus(); return; }
    if (!(await post("escalate", { orderId: escRow.dataset.order, reason }))) return;
    escDialog.close();
    escRow.querySelector("[data-escalate]").closest("td").innerHTML = '<span class="chip chip--escalated">Escalated</span>';
    const done = document.querySelector("#esc-done");
    document.querySelector("#esc-done-text").textContent = `${escRow.querySelector(".mono").textContent.split(" · ")[0]} was escalated to the manager.`;
    done.hidden = false;
  });
}

// Edit / save the SLA targets (manager)
const editButton = document.querySelector("#edit-targets");
if (editButton) {
  const inputs = [...document.querySelectorAll("#targets-form .input")];
  let editing = false;
  editButton.addEventListener("click", async () => {
    if (!editing) {
      editing = true;
      inputs.forEach((input) => { input.readOnly = false; });
      editButton.querySelector("span").textContent = "Save";
      inputs[0]?.focus();
      return;
    }
    let ok = true;
    for (const target of document.querySelectorAll("#targets-form .target")) {
      const [respond, fix] = [...target.querySelectorAll(".input")].map((i) => i.value);
      ok = (await post("set-target", { priority: target.dataset.priority, respondHours: respond, fixHours: fix })) && ok;
    }
    if (!ok) return;
    editing = false;
    inputs.forEach((input) => { input.readOnly = true; });
    editButton.querySelector("span").textContent = "Edit";
    showToast("SLA targets saved. New deadlines use them from now on.");
  });
}
