"use strict";

// Deadlines. The server draws the jobs. This script filters and searches them, gives a job more time (extend),
// lets a supervisor escalate one, and lets a manager save the times the city promises (set-target).
const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
const $ = (id) => document.getElementById(id);
const rows = [...document.querySelectorAll(".due-row")];
const filters = [...document.querySelectorAll("[data-filter]")];
let filter = "all";

const toast = (text) => {
  $("toast").textContent = text;
  $("toast").hidden = false;
  clearTimeout(toast.timer);
  toast.timer = setTimeout(() => { $("toast").hidden = true; }, 4500);
};
const KEEP = "roadna-sla-toast";
try { const kept = sessionStorage.getItem(KEEP); if (kept) { sessionStorage.removeItem(KEEP); toast(kept); } } catch { /* the toast is a nicety */ }
const reloadWith = (text) => { try { sessionStorage.setItem(KEEP, text); } catch { /* ignore */ } window.location.reload(); };

const post = (action, data) => window.RoadNa.sending(request(action, data));
const request = async (action, data) => {
  try {
    const response = await fetch(`/admin/sla-orders/${action}`, { method: "POST", credentials: "same-origin", body: new URLSearchParams({ __RequestVerificationToken: token, ...data }) });
    const result = await response.json();
    if (!result.ok) toast(result.error || "That did not work. Please try again.");
    return result.ok;
  } catch {
    toast("We could not reach the server. Please try again.");
    return false;
  }
};

// ----- Filter and search -----
const apply = () => {
  const q = $("orders-search").value.trim().toLowerCase();
  let shown = 0;
  rows.forEach((row) => {
    const ok = (filter === "all" || row.dataset.sla === filter) && (!q || row.textContent.toLowerCase().includes(q));
    row.hidden = !ok;
    if (ok) shown += 1;
  });
  $("orders-wrap").hidden = shown === 0;
  $("orders-empty").hidden = shown > 0;
  $("orders-foot").textContent = shown === rows.length ? `${rows.length} open ${rows.length === 1 ? "job" : "jobs"}.` : `${shown} of ${rows.length} open jobs.`;
};
filters.forEach((button) => button.addEventListener("click", () => {
  filter = button.dataset.filter;
  filters.forEach((b) => b.setAttribute("aria-pressed", String(b === button)));
  apply();
}));
$("orders-search").addEventListener("input", apply);
apply();
// The time axis under the list leaves the same room for the buttons as the rows do.
const acts = rows[0]?.querySelector(".due-row__acts");
if (acts) new ResizeObserver(() => { const row = rows.find((r) => !r.hidden); if (row) $("orders-wrap").style.setProperty("--acts", `${row.querySelector(".due-row__acts").offsetWidth}px`); }).observe($("orders-wrap"));

// ----- Windows -----
let picked = null;
document.querySelectorAll("dialog [data-close]").forEach((b) => b.addEventListener("click", () => b.closest("dialog").close()));

// More time: counted from the deadline, or from now when the job is already late.
const amman = new Intl.DateTimeFormat("en-GB", { timeZone: "Asia/Amman", day: "numeric", month: "short", hour: "numeric", minute: "2-digit", hour12: true });
const newDue = (hours) => new Date(Math.max(new Date(picked.dataset.due).getTime(), Date.now()) + hours * 3600000);
document.querySelectorAll("[data-more]").forEach((button) => button.addEventListener("click", () => {
  picked = button.closest(".due-row");
  $("more-form").reset();
  $("more-about").textContent = `${picked.dataset.title}, ${picked.dataset.code}`;
  document.querySelectorAll('#more-form [name="hours"]').forEach((radio) => { radio.closest("label").querySelector("small").textContent = `until ${amman.format(newDue(Number(radio.value)))}`; });
  $("more-dialog").showModal();
}));
$("more-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  const hours = Number(new FormData(event.target).get("hours"));
  const ok = await post("extend", {
    orderId: picked.dataset.order, newDueAt: newDue(hours).toISOString().slice(0, 19), // UTC, as the server keeps it
    reason: $("more-reason").value, note: $("more-note").value.trim(), residentsTold: String($("more-tell").checked),
  });
  if (ok) reloadWith(`${picked.dataset.code} has a new deadline.`);
});

// Escalate (supervisor): the manager of the city gets the job with the reason.
document.querySelectorAll("[data-escalate]").forEach((button) => button.addEventListener("click", () => {
  picked = button.closest(".due-row");
  $("esc-about").textContent = `${picked.dataset.title} goes to the city manager with your reason.`;
  $("esc-reason").value = "";
  $("esc-dialog").showModal();
  $("esc-reason").focus();
}));
$("esc-form")?.addEventListener("submit", async (event) => {
  event.preventDefault();
  const reason = $("esc-reason").value.trim();
  if (reason.length < 5) { $("esc-reason").focus(); return; }
  if (!(await post("escalate", { orderId: picked.dataset.order, reason }))) return;
  $("esc-dialog").close();
  picked.querySelector("[data-escalate]").replaceWith(Object.assign(document.createElement("span"), { className: "chip chip--escalated", textContent: "Escalated" }));
  $("esc-done-text").textContent = `${picked.dataset.code} was escalated to the manager.`;
  $("esc-done").hidden = false;
});

// ----- The times we promise (manager) -----
const form = $("targets-form");
const save = $("targets-save");
if (form && save) {
  const targets = [...form.querySelectorAll(".target")];
  const field = (target, name) => target.querySelector(`[name="${name}"]`);
  const changed = (target) => ["respond", "fix"].some((n) => field(target, n).value !== field(target, n).defaultValue);
  const problem = (target) => {
    const respond = Number(field(target, "respond").value), fix = Number(field(target, "fix").value);
    if (![respond, fix].every((n) => Number.isInteger(n) && n >= 1)) return "Use whole hours, 1 or more.";
    if (fix < respond) return "The time to fix cannot be shorter than the time to answer.";
    return fix > 2160 ? "The longest time is 2160 hours (90 days)." : "";
  };
  const check = () => {
    targets.forEach((t) => { const text = problem(t), line = t.querySelector(".target__error"); line.textContent = text; line.hidden = !text; });
    save.hidden = !targets.some(changed);
    return targets.every((t) => !problem(t));
  };
  form.addEventListener("input", check);
  form.addEventListener("reset", () => setTimeout(check));
  form.addEventListener("click", (event) => {
    const button = event.target.closest("[data-step]");
    if (!button) return;
    const input = button.parentElement.querySelector("input"), now = Number(input.value) || 1;
    // One hour at a time up to a day, then half a day at a time.
    const down = button.dataset.step === "-1", size = now > 24 || (now === 24 && !down) ? 12 : 1;
    input.value = String(Math.min(2160, Math.max(1, now + (down ? -size : size))));
    check();
  });
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!check()) return;
    const work = targets.filter(changed);
    const saveAll = async () => {
      for (const t of work) if (!(await request("set-target", { priority: t.dataset.priority, respondHours: field(t, "respond").value, fixHours: field(t, "fix").value }))) return false;
      return true;
    };
    if (!(await window.RoadNa.sending(saveAll()))) return;
    work.forEach((t) => ["respond", "fix"].forEach((n) => { field(t, n).defaultValue = field(t, n).value; }));
    setTimeout(check, 900); // after the tick on the button
    toast("Saved. New jobs use the new times.");
  });
}
