"use strict";

// Community votes (manager). The server draws the page. This script opens the question form, and sends the small POSTs:
// /admin/community/publish, /admin/community/decide, /admin/community/picture and /admin/community/end. Ending a vote for good asks first.
const { post, ask, reload, picture, withPicture, pictureSheet } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const say = (line, text) => { line.textContent = text; line.hidden = false; };

// ---------- Ask the city a question ----------
const sheet = $("ask-dialog");
if (sheet) {
  const form = $("publish-form"), box = $("p-options"), add = $("add-option"), end = $("p-end"), error = $("p-error");
  const photo = picture(form);
  const tomorrow = new Date(Date.now() + 24 * 60 * 60 * 1000);
  end.min = `${tomorrow.getFullYear()}-${String(tomorrow.getMonth() + 1).padStart(2, "0")}-${String(tomorrow.getDate()).padStart(2, "0")}`;

  $("ask-open").addEventListener("click", () => { error.hidden = true; sheet.showModal(); $("p-title").focus(); });
  sheet.querySelector("[data-close]").addEventListener("click", () => sheet.close());

  add.addEventListener("click", () => {
    const count = box.querySelectorAll("input").length + 1;
    if (count > 4) return;
    const input = Object.assign(document.createElement("input"), { className: "input", type: "text", maxLength: 60 });
    input.setAttribute("aria-label", `Choice ${count}`);
    add.before(input);
    input.focus();
    add.hidden = count === 4;
  });

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    error.hidden = true;
    const result = await post("/admin/community/publish", withPicture({
      question: $("p-title").value.trim(), details: $("p-text").value.trim(), closesOn: end.value,
      options: [...box.querySelectorAll("input")].map((i) => i.value.trim()).filter(Boolean),
    }, photo()), { quiet: true });
    if (!result.ok) { say(error, result.error || "That did not work. Please try again."); return; }
    reload("Your question is open. Residents can vote now.");
  });
}

// ---------- Another picture on an open vote, or none ----------
const openPicture = pictureSheet();
document.querySelectorAll("[data-picture-of]").forEach((button) => button.addEventListener("click", () => {
  const { pictureOf, photo, name } = button.dataset;
  openPicture({ url: "/admin/community/picture", data: { proposalId: pictureOf }, name, photo, done: reload });
}));

// ---------- End an open vote early, or cancel it: a reason, then the question once more ----------
const endBox = $("end-dialog");
if (endBox) {
  const words = {
    early: {
      title: "End this vote early", what: "Voting stops now. The answers count, and you post a decision as usual. This cannot be undone.",
      sure: "End the vote now?", points: ["Nobody can vote or change a vote after this.", "Everybody who voted gets one message with your reason.", "This cannot be undone, and you cannot cancel the vote later."],
      yes: "Yes, end it", done: "The vote has ended. Its result waits for your decision.", go: "End early",
    },
    cancelled: {
      title: "Cancel this vote", what: "Voting stops for good, without a result and without a decision. The question stays on the page as cancelled. This cannot be undone.",
      sure: "Cancel the vote for good?", points: ["Nobody sees a result, not even you.", "Everybody who voted gets one message with your reason.", "This cannot be undone."],
      yes: "Yes, cancel it", done: "The vote is cancelled. Residents can read why.", go: "Cancel the vote",
    },
  };
  const form = $("end-form"), reason = $("end-reason"), error = form.querySelector(".form-error");
  let now = null;   // which vote, and what happens to it
  document.querySelectorAll("[data-end]").forEach((button) => button.addEventListener("click", () => {
    const { end, proposal, name } = button.dataset;
    if (now?.proposal !== proposal || now.end !== end) reason.value = "";
    now = { end, proposal, name };
    error.hidden = true;
    $("end-title").textContent = words[end].title;
    $("end-name").textContent = name;
    $("end-what").textContent = words[end].what;
    form.querySelector("[type=submit]").textContent = words[end].go;
    endBox.showModal();
    reason.focus();
  }));
  form.querySelector("[data-close]").addEventListener("click", () => endBox.close());
  reason.addEventListener("input", () => { error.hidden = true; });
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    error.hidden = true;
    if (reason.value.trim().length < 5) { say(error, "Write the reason, at least 5 characters. Residents will read it."); reason.focus(); return; }
    const w = words[now.end];
    const done = await ask({
      title: w.sure, text: now.name, points: w.points, yes: w.yes, danger: true,
      work: () => post("/admin/community/end", { proposalId: now.proposal, kind: now.end, reason: reason.value.trim() }, { quiet: true }),
    });
    if (done) reload(w.done);
  });
}

// ---------- Decide on a closed vote ----------
document.querySelectorAll(".decide").forEach((form) => form.addEventListener("submit", async (event) => {
  event.preventDefault();
  const error = form.querySelector(".form-error"), message = form.querySelector("textarea");
  const choice = form.querySelector("input:checked"), votes = Number(form.dataset.votes);
  error.hidden = true;
  if (!choice) { say(error, "Choose what happens: go ahead, not now or change the plan."); form.querySelector("input").focus(); return; }
  if (message.value.trim().length < 5) { say(error, "Write a short message, so residents know what happens next."); message.focus(); return; }
  const done = await ask({
    title: `Post "${choice.nextElementSibling.textContent}"?`,
    text: form.dataset.question,
    points: [
      votes === 0 ? "Nobody voted, so nobody gets a message. The decision shows on the community page." : `Your message goes to ${votes === 1 ? "the 1 resident" : `all ${votes.toLocaleString("en")} residents`} who voted.`,
      "This ends the vote for good. You cannot change the decision or the message later.",
    ],
    yes: "Post the decision",
    work: () => post("/admin/community/decide", { proposalId: form.dataset.proposal, choice: choice.value, message: message.value.trim() }),
  });
  if (done) reload(votes ? "Decision posted. Everyone who voted was told." : "Decision posted.");
}));
