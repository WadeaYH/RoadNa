"use strict";

// Four short steps in one form. "Next" checks only its own step; only the last button sends the form.
// Each step is a place in the browser's history, so the phone's own back button goes one step back and keeps what was written.
// Without this file the page still works: all steps show under each other, and the areas are grouped under their city.
const form = document.querySelector(".register-form");
const steps = [...form.querySelectorAll(".acct-step")], line = document.getElementById("step-name"), bars = [...document.querySelectorAll(".acct-steps i")];
const { validate, isFilled } = window.RoadNaAccount;
let at = 0, pushed = 0;

function show(n, focus = true) {
  at = n;
  steps.forEach((part, i) => { part.hidden = i !== n; });
  bars.forEach((bar, i) => bar.classList.toggle("is-on", i <= n));
  line.textContent = `Step ${n + 1} of ${steps.length}, ${steps[n].dataset.name}`;
  if (!focus) return;
  const field = steps[n].querySelector("input:checked, input:not([type=radio], [type=hidden]), select, input:not([type=hidden])");
  field?.focus();
}
// Never past a step that still misses something (after a reload the password is gone).
const reach = (n) => { const missing = steps.findIndex((part) => !isFilled(part)); return missing === -1 ? n : Math.min(n, missing); };
const next = () => {
  if (!validate(steps[at])) return;
  history.pushState({ step: at + 1 }, "");
  pushed++;
  show(at + 1);
};
const back = () => { if (pushed > 0) history.back(); else show(at - 1); };
window.addEventListener("popstate", (event) => {
  if (event.state?.step === undefined) return;
  pushed = Math.max(0, pushed + (event.state.step < at ? -1 : 1));
  show(reach(event.state.step));
});
form.querySelectorAll("[data-step-next]").forEach((button) => button.addEventListener("click", next));
form.querySelectorAll("[data-step-back]").forEach((button) => button.addEventListener("click", back));
form.addEventListener("keydown", (event) => {
  if (event.key !== "Enter" || !event.target.matches("input:not([role])") || at === steps.length - 1) return;
  event.preventDefault();
  next();
});
// Before it goes: the first step that misses something opens, with the words beside the field.
document.addEventListener("submit", (event) => {
  const missing = steps.findIndex((part) => !isFilled(part));
  if (missing === -1) return;
  event.preventDefault();
  event.stopImmediatePropagation();
  if (missing !== at) show(missing);
  validate(steps[missing]);
}, true);

// The areas follow the chosen city. The other cities' areas are put away, so they are neither checked nor sent.
const city = () => form.querySelector('input[name="city"]:checked, input[type=hidden][name="city"], select[name="city"]');
const list = form.querySelector("select#area"), lists = [...list.querySelectorAll("optgroup")];
const certify = form.querySelector("[data-certify-city]");

function showCity() {
  const mine = city(), picked = list.value;
  // Taken out rather than hidden: not every browser hides an option group.
  lists.forEach((group) => { if (group.dataset.city === mine?.value) list.append(group); else group.remove(); });
  list.value = [...list.options].some((o) => o.value === picked) ? picked : "";
  certify.textContent = (mine?.selectedOptions?.[0] ?? mine)?.dataset.name ?? "the city I chose";
}
form.querySelectorAll('[name="city"]').forEach((field) => field.addEventListener("change", () => { showCity(); form.elements.certify.checked = false; }));
showCity();
const first = Number(form.dataset.stepOpen) - 1;
history.replaceState({ step: first }, "");
show(first, !form.querySelector("[data-error-summary]").hidden);
form.dataset.ready = "true";

// Password strength: four parts for length, both cases, a number, and a symbol
const meter = document.getElementById("strength");
form.elements.password.addEventListener("input", (event) => {
  const v = event.target.value;
  meter.dataset.score = v ? [v.length >= 8, /[a-z]/.test(v) && /[A-Z]/.test(v), /\d/.test(v), /[^A-Za-z0-9]/.test(v)].filter(Boolean).length : 0;
});
