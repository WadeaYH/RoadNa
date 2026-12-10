"use strict";

// Community proposals (manager). The list is drawn by the server; publishing and deciding are small POSTs
// to /admin/community/<action>, after which the page reloads to show the new state.
const { post, toast } = window.RoadNa;
const form = document.querySelector("#publish-form");
const optionsBox = document.querySelector("#p-options");
const addOption = document.querySelector("#add-option");
const endInput = document.querySelector("#p-end");
const error = document.querySelector("#p-error");
const list = document.querySelector("#props");
const dayMs = 24 * 60 * 60 * 1000;
const fail = (message) => { error.textContent = message; error.hidden = false; };

if (form) {
  const iso = (d) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
  endInput.min = iso(new Date(Date.now() + dayMs));

  addOption.addEventListener("click", () => {
    const count = optionsBox.querySelectorAll("input").length;
    if (count >= 4) return;
    const input = document.createElement("input");
    input.className = "input";
    input.type = "text";
    input.maxLength = 60;
    input.placeholder = `Choice ${count + 1}`;
    input.setAttribute("aria-label", `Choice ${count + 1}`);
    optionsBox.insertBefore(input, addOption);
    input.focus();
    if (count + 1 >= 4) addOption.hidden = true;
  });

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    error.hidden = true;
    const options = [...optionsBox.querySelectorAll("input")].map((i) => i.value.trim()).filter(Boolean);
    const result = await post("/admin/community/publish", {
      question: document.querySelector("#p-title").value.trim(), details: document.querySelector("#p-text").value.trim(), closesOn: endInput.value, options,
    });
    if (!result.ok) return fail(result.error || "That did not work. Please try again.");
    location.reload();
  });
}

// Post a decision on a closed proposal.
list.addEventListener("submit", async (event) => {
  const decide = event.target.closest(".decide");
  if (!decide) return;
  event.preventDefault();
  const choice = decide.querySelector("input:checked");
  const message = decide.querySelector("textarea").value.trim();
  if (!choice) { toast("Choose a decision first."); return; }
  if (!message) { decide.querySelector("textarea").focus(); toast("Add a message for residents."); return; }
  const result = await post("/admin/community/decide", { proposalId: decide.dataset.proposal, choice: choice.value, message });
  if (result.ok) location.reload();
});
