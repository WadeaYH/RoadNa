"use strict";

// Community votes (resident). The list is drawn by the server. Voting is a small POST to /resident/community/vote;
// a vote can be changed until voting closes. The tabs only filter the list.
const { post } = window.RoadNa;
const props = [...document.querySelectorAll(".prop")];
const tabs = [...document.querySelectorAll(".tab")];

tabs.forEach((tab) => {
  tab.addEventListener("click", () => {
    const filter = tab.dataset.filter;
    tabs.forEach((t) => {
      const on = t === tab;
      t.classList.toggle("is-active", on);
      t.setAttribute("aria-pressed", String(on));
    });
    props.forEach((prop) => { prop.hidden = filter !== "all" && prop.dataset.state !== filter; });
  });
});

document.querySelectorAll(".prop__vote").forEach((form) => {
  const button = form.querySelector('button[type="submit"]');
  const meta = form.querySelector(".prop__meta");
  if (!button) return;
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const choice = form.querySelector("input:checked");
    if (!choice) { meta.textContent = "Choose one option first."; return; }
    const result = await post("/resident/community/vote", { proposalId: form.dataset.proposal, optionId: choice.value });
    if (!result.ok) { meta.textContent = result.error || "Your vote was not saved."; return; }
    button.firstChild.textContent = "Change my vote";
    button.classList.remove("btn--primary");
    button.classList.add("btn--outline");
    meta.textContent = `You voted: ${choice.nextElementSibling.textContent}. You can change it until ${form.dataset.end}.`;
  });
});
