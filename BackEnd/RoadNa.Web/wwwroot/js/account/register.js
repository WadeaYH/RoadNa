"use strict";

// Two short steps: your details, then where you live. Continue checks step 1 before moving on;
// the final submit (shared/account.js validation, then ui.js) goes to Log in. Nothing is sent or saved.
const form = document.querySelector(".register-form");
const steps = document.getElementById("steps");
const status = document.getElementById("step-status");
const LABELS = { 1: "Step 1 of 2: your details.", 2: "Step 2 of 2: where you live." };

const road = steps.querySelector(".acct-steps__road");
const measure = () => steps.style.setProperty("--road-w", `${road.clientWidth}px`);
measure();
window.addEventListener("resize", measure);

function show(n) {
  form.querySelectorAll(".acct-step").forEach((step) => { step.hidden = step.dataset.step !== String(n); });
  steps.dataset.at = n;
  steps.querySelectorAll("[data-label]").forEach((label) => label.classList.toggle("is-on", Number(label.dataset.label) <= n));
  status.textContent = LABELS[n];
  form.querySelector(`.acct-step[data-step="${n}"] :is(input, select)`)?.focus();
}
form.querySelector("[data-step-next]").addEventListener("click", () => {
  if (window.RoadNaAccount.validate(form.querySelector('.acct-step[data-step="1"]'))) show(2);
});
form.querySelector("[data-step-back]").addEventListener("click", () => show(1));
// Enter in step 1 continues instead of submitting the whole form
form.querySelector('.acct-step[data-step="1"]').addEventListener("keydown", (event) => {
  if (event.key === "Enter" && event.target.matches("input")) { event.preventDefault(); form.querySelector("[data-step-next]").click(); }
});
// If the final check finds a problem in step 1 (it should not), go back to it
form.addEventListener("submit", () => {
  const bad = form.querySelector('.acct-step[data-step="1"] [aria-invalid="true"]');
  if (bad) show(1);
});

// Password strength: four segments for length, mixed case, a number, and a symbol or 12+ characters
const password = form.elements.password;
const meter = document.getElementById("strength");
password.addEventListener("input", () => {
  const v = password.value;
  const score = v ? [v.length >= 8, /[a-z]/.test(v) && /[A-Z]/.test(v), /\d/.test(v), /[^A-Za-z0-9]/.test(v) || v.length >= 12].filter(Boolean).length : 0;
  meter.dataset.score = score;
});
