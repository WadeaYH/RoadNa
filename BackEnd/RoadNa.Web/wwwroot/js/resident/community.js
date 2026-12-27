"use strict";

// Votes (resident). Choosing an answer shows the Vote button; a window says what is saved and when it can be changed, then a small POST goes to /resident/community/vote.
// A vote can be changed once every 24 hours until the question closes; the server decides and gives the sentence for it.
// The list is filtered and paged by the server (js/list.js), so the forms are watched from the page.
const { post, ask } = window.RoadNa;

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
  const answer = choice.closest("label").textContent.trim();
  const result = await ask({
    title: form.dataset.mine ? "Change your vote?" : "Save your vote?",
    text: `You vote for "${answer}". ${form.dataset.rule}`,
    yes: "Save my vote",
    work: () => post("/resident/community/vote", { proposalId: form.dataset.proposal, optionId: choice.value }, { quiet: true }),
  });
  if (!result) return;
  form.dataset.mine = choice.value;
  button.hidden = true;
  form.querySelectorAll("input").forEach((input) => { input.disabled = true; });
  note.textContent = `Your vote is in. ${result.note}`;
  note.tabIndex = -1;
  note.focus({ preventScroll: true });   // the button that had the focus is gone
});
