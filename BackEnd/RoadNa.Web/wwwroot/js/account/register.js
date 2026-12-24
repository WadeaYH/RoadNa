"use strict";

// Two short steps in one form: about you, then where you live. Step 1 is checked before step 2 opens; only the last button sends the form.
// Without this file the page still works: both steps show, and the areas are grouped under their city.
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
// Both steps are in the page; only the first shows until "Next" (no focus yet: nobody has pressed anything).
const show1 = () => form.querySelectorAll(".acct-step").forEach((part) => { part.hidden = part !== step(1); });

form.querySelector("[data-step-next]").addEventListener("click", next);
tabs[0].addEventListener("click", () => show(1));
tabs[1].addEventListener("click", () => { if (step(2).hidden) next(); });
// Enter in step 1 goes on to step 2 instead of sending the form
step(1).addEventListener("keydown", (event) => {
  if (event.key === "Enter" && event.target.matches("input")) { event.preventDefault(); next(); }
});
// If the last check finds a problem in step 1, go back to it
document.addEventListener("submit", () => { if (step(1).querySelector('[aria-invalid="true"]')) show(1); }, true);

// The areas follow the chosen city. The other cities' areas are put away, so they are neither checked nor sent.
const cities = [...form.querySelectorAll('input[name="city"]')];
const radioGroups = [...form.querySelectorAll("fieldset[data-city]")];
const list = form.querySelector("select#area");
const lists = list ? [...list.querySelectorAll("optgroup")] : [];
const certify = form.querySelector("[data-certify-city]");

function showCity() {
  const city = cities.find((c) => c.checked);
  radioGroups.forEach((group) => {
    const mine = group.dataset.city === city?.value;
    group.hidden = !mine;
    group.querySelectorAll("input").forEach((radio, i) => {
      radio.disabled = !mine;
      if (!mine) radio.checked = false;
      // The first area of the chosen city carries the check and the error message.
      radio.required = mine && i === 0;
      if (mine && i === 0) radio.id = "area";
      else if (radio.id === "area") radio.id = `area-${radio.value}`;
    });
  });
  if (list) {
    // Taken out rather than hidden: not every browser hides an option group.
    const picked = list.value;
    lists.forEach((group) => { if (group.dataset.city === city?.value) list.append(group); else group.remove(); });
    list.value = [...list.options].some((o) => o.value === picked) ? picked : "";
  }
  if (certify) certify.textContent = city?.dataset.name ?? "the city I chose";
}
cities.forEach((radio) => radio.addEventListener("change", () => { showCity(); form.elements.certify.checked = false; }));
showCity();
show1();
form.dataset.ready = "true";

// Password strength: four parts for length, both cases, a number, and a symbol
const meter = document.getElementById("strength");
form.elements.password.addEventListener("input", (event) => {
  const v = event.target.value;
  meter.dataset.score = v ? [v.length >= 8, /[a-z]/.test(v) && /[A-Z]/.test(v), /\d/.test(v), /[^A-Za-z0-9]/.test(v)].filter(Boolean).length : 0;
});
