"use strict";

// Votes (resident). Choosing an answer shows the Vote button; sending it is a small POST to /resident/community/vote.
// A vote can be changed until the question closes. The list is filtered and paged by the server (js/list.js), so the forms are watched from the page.
const { post } = window.RoadNa;

document.addEventListener("change", (event) => {
  const form = event.target.closest(".vote__form"), button = form?.querySelector("button");
  if (!button) return;
  button.hidden = event.target.value === form.dataset.mine;
  button.textContent = form.dataset.mine ? "Change my vote" : "Vote";
});
document.addEventListener("submit", async (event) => {
  const form = event.target.closest(".vote__form");
  if (!form) return;
  event.preventDefault();
  const button = form.querySelector("button"), note = form.querySelector('[role="status"]'), choice = form.querySelector("input:checked");
  if (!button || !choice || button.hidden) return;
  const result = await post("/resident/community/vote", { proposalId: form.dataset.proposal, optionId: choice.value }, { quiet: true });
  if (!result.ok) { note.textContent = result.error || "Your vote was not saved. Try again."; return; }
  form.dataset.mine = choice.value;
  note.textContent = "Your vote is in. You can still change it.";
  window.setTimeout(() => { button.hidden = form.querySelector("input:checked").value === form.dataset.mine; }, 900);   // after the tick inside the button
});
