"use strict";

// Votes (resident). Choosing an answer shows the Vote button; sending it is a small POST to /resident/community/vote.
// A vote can be changed until the question closes. The strip only filters the list.
const { post } = window.RoadNa;
const votes = [...document.querySelectorAll(".vote")];
const filters = [...document.querySelectorAll("[data-filter]")];

filters.forEach((button) => button.addEventListener("click", () => {
  filters.forEach((b) => b.setAttribute("aria-pressed", String(b === button)));
  votes.forEach((vote) => { vote.hidden = button.dataset.filter !== "all" && vote.dataset.state !== button.dataset.filter; });
}));

document.querySelectorAll(".vote__form").forEach((form) => {
  const button = form.querySelector("button"), note = form.querySelector('[role="status"]');
  if (!button) return;
  form.addEventListener("change", (event) => {
    button.hidden = event.target.value === form.dataset.mine;
    button.textContent = form.dataset.mine ? "Change my vote" : "Vote";
  });
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const choice = form.querySelector("input:checked");
    if (!choice || button.hidden) return;
    const result = await post("/resident/community/vote", { proposalId: form.dataset.proposal, optionId: choice.value });
    if (!result.ok) { note.textContent = result.error || "Your vote was not saved. Try again."; return; }
    form.dataset.mine = choice.value;
    note.textContent = "Your vote is in. You can still change it.";
    window.setTimeout(() => { button.hidden = form.querySelector("input:checked").value === form.dataset.mine; }, 900);   // after the tick inside the button
  });
});
