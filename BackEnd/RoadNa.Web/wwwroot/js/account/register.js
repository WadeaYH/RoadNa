"use strict";

// Two short steps in one form: about you, then where you live. Step 1 is checked before step 2 opens; only the last button sends the form.
const form = document.querySelector(".register-form");
const tabs = [...document.querySelectorAll("[data-tab]")];
const status = document.getElementById("step-status");
const step = (n) => form.querySelector(`.acct-step[data-step="${n}"]`);

function show(n) {
  form.querySelectorAll(".acct-step").forEach((part) => { part.hidden = part !== step(n); });
  tabs.forEach((tab) => { if (tab.dataset.tab === String(n)) tab.setAttribute("aria-current", "step"); else tab.removeAttribute("aria-current"); });
  status.textContent = step(n).querySelector("legend").textContent;
  step(n).querySelector("input:checked, input:not([type=radio]), select, input")?.focus();
}
const next = () => { if (window.RoadNaAccount.validate(step(1))) show(2); };

form.querySelector("[data-step-next]").addEventListener("click", next);
tabs[0].addEventListener("click", () => show(1));
tabs[1].addEventListener("click", () => { if (step(2).hidden) next(); });
// Enter in step 1 goes on to step 2 instead of sending the form
step(1).addEventListener("keydown", (event) => {
  if (event.key === "Enter" && event.target.matches("input")) { event.preventDefault(); next(); }
});
// If the last check finds a problem in step 1, go back to it
document.addEventListener("submit", () => { if (step(1).querySelector('[aria-invalid="true"]')) show(1); }, true);

// Password strength: four parts for length, both cases, a number, and a symbol
const meter = document.getElementById("strength");
form.elements.password.addEventListener("input", (event) => {
  const v = event.target.value;
  meter.dataset.score = v ? [v.length >= 8, /[a-z]/.test(v) && /[A-Z]/.test(v), /\d/.test(v), /[^A-Za-z0-9]/.test(v)].filter(Boolean).length : 0;
});
