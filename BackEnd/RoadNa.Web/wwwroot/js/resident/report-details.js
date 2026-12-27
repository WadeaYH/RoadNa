"use strict";

// The report page. The server draws the report; this script only sends the small actions
// (vote, follow, comment, rate, reopen, edit, withdraw) and then reloads the page to show the new state.
const root = document.querySelector("#main");
const reportId = root.dataset.reportId;
const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
const el = (selector) => document.querySelector(selector);

const toast = el("#toast");
let toastTimer = null;
const showToast = (message) => {
  toast.textContent = message;
  toast.hidden = false;
  window.clearTimeout(toastTimer);
  toastTimer = window.setTimeout(() => { toast.hidden = true; }, 4000);
};

// POST one action. Returns true when the server accepted it; otherwise shows the server's reason.
const send = (action, data = {}) => window.RoadNa.sending(request(action, data));
const request = async (action, data) => {
  const body = new URLSearchParams({ __RequestVerificationToken: token, ...data });
  try {
    const response = await fetch(`/resident/report-details/${action}/${reportId}`, { method: "POST", body, credentials: "same-origin" });
    const result = await response.json();
    if (!result.ok) { showToast(result.error || "That did not work. Please try again."); return false; }
    return true;
  } catch {
    showToast("We could not reach the server. Please try again.");
    return false;
  }
};

// "Me too": only on a neighbour's report
const voteButton = el("#vote-btn");
const wantThis = (n) => (n === 0 ? "No votes yet" : `${n} neighbor${n === 1 ? " wants" : "s want"} this too`);
voteButton?.addEventListener("click", async () => {
  const on = voteButton.getAttribute("aria-pressed") !== "true";
  if (!(await send("vote", { on }))) return;
  voteButton.setAttribute("aria-pressed", String(on));
  voteButton.textContent = on ? "Voted" : "Me too";
  const count = el("#vote-count");
  count.dataset.count = String(Math.max(0, Number(count.dataset.count) + (on ? 1 : -1)));
  window.RoadNa.roll(count, wantThis(Number(count.dataset.count)));
});

// Follow
const followButton = el("#follow-btn");
followButton.addEventListener("click", async () => {
  const on = followButton.getAttribute("aria-pressed") !== "true";
  if (!(await send("follow", { on }))) return;
  followButton.setAttribute("aria-pressed", String(on));
  followButton.querySelector("span").textContent = on ? "Following" : "Follow updates";
});

// Share: copies the link
el("#share-btn").addEventListener("click", async () => {
  try {
    await navigator.clipboard.writeText(window.location.href);
    showToast("Link copied to the clipboard.");
  } catch {
    showToast("Copy the address from your browser to share this report.");
  }
});

// Photos: the thumbnails swap the big picture
const mainPhoto = el("#gallery-img");
document.querySelectorAll("[data-src]").forEach((thumb, _, all) => {
  thumb.addEventListener("click", () => {
    all.forEach((t) => { t.setAttribute("aria-pressed", String(t === thumb)); });
    mainPhoto.src = thumb.dataset.src;
    mainPhoto.alt = thumb.getAttribute("aria-label");
  });
});

// Comment
const commentForm = el("#comment-form");
commentForm.addEventListener("submit", async (event) => {
  event.preventDefault();
  if (!commentForm.reportValidity()) return;
  if (await send("comment", { body: el("#comment-text").value.trim() })) window.location.reload();
});

// Rate
el("#rate-form")?.addEventListener("submit", async (event) => {
  event.preventDefault();
  const stars = event.target.querySelector("input:checked")?.value;
  if (!stars) { showToast("Pick from 1 to 5 stars first."); return; }
  if (await send("rate", { stars })) window.location.reload();
});

// Reopen
const reopenForm = el("#reopen-form");
const reopenButton = el("#reopen-btn");
reopenButton?.addEventListener("click", () => { reopenForm.hidden = false; reopenButton.hidden = true; el("#reopen-why").focus(); });
el("#reopen-cancel")?.addEventListener("click", () => { reopenForm.hidden = true; reopenButton.hidden = false; reopenButton.focus(); });
reopenForm?.addEventListener("submit", async (event) => {
  event.preventDefault();
  if (!reopenForm.reportValidity()) return;
  if (await send("reopen", { reason: el("#reopen-why").value.trim() })) window.location.reload();
});

// Photos (only while the report waits for review)
const moreError = el("#more-error"), photoInputs = [...document.querySelectorAll("[data-photos]")];
photoInputs.forEach((input) => input.addEventListener("change", async () => {
  const files = [...input.files], room = Number(5 - document.querySelectorAll("#report-photos li").length);
  input.value = "";
  if (!files.length) return;
  const wrong = files.some((f) => !/^image\/(png|jpeg)$/.test(f.type) || f.size > 10 * 1024 * 1024) ? "Use JPG or PNG photos up to 10 MB."
    : files.length > room ? `You can add ${room} more.` : "";
  moreError.textContent = wrong;
  moreError.hidden = !wrong;
  if (wrong) return;
  const words = input.closest("label").querySelector("span"), before = words.textContent, body = new FormData();
  files.forEach((f) => body.append("photos", f, f.name));
  photoInputs.forEach((i) => { i.disabled = true; });
  words.textContent = files.length > 1 ? "Sending the photos" : "Sending the photo";
  const done = await window.RoadNa.post(`/resident/report-details/add-photos/${reportId}`, body, { quiet: true });
  if (done.ok) { window.RoadNa.reload(files.length > 1 ? "Photos added." : "Photo added."); return; }
  photoInputs.forEach((i) => { i.disabled = false; });
  words.textContent = before;
  moreError.textContent = done.error;
  moreError.hidden = false;
}));
// From the message "The city asks for a photo": the photos are in view and the camera button is ready.
if (el("#report-photos")?.dataset.asked) {
  const box = el("#report-photos");
  box.scrollIntoView({ block: "center", behavior: "instant" });
  box.tabIndex = -1;
  (el("#take-photo") ?? el("#more-photos") ?? box).focus({ preventScroll: true });
}
el("#report-photos")?.addEventListener("click", async (event) => {
  const button = event.target.closest("[data-remove-photo]");
  if (!button) return;
  const done = await window.RoadNa.ask({
    title: "Remove this photo?", text: "The city and your neighbors no longer see it.", yes: "Remove it", danger: true,
    work: () => window.RoadNa.post(`/resident/report-details/remove-photo/${reportId}`, { photo: button.dataset.removePhoto }),
  });
  if (done) window.RoadNa.reload("Photo removed.");
});

// Edit or withdraw (only while the report waits for review)
const showForm = (name) => {
  el("#manage-actions").hidden = Boolean(name);
  el("#edit-form").hidden = name !== "edit";
  el("#withdraw-form").hidden = name !== "withdraw";
};
el("#edit-btn")?.addEventListener("click", () => { showForm("edit"); el("#edit-text").focus(); });
el("#edit-cancel")?.addEventListener("click", () => showForm(null));
el("#withdraw-btn")?.addEventListener("click", () => showForm("withdraw"));
el("#withdraw-cancel")?.addEventListener("click", () => showForm(null));
el("#edit-form")?.addEventListener("submit", async (event) => {
  event.preventDefault();
  if (!event.target.reportValidity()) return;
  if (await send("edit", { description: el("#edit-text").value.trim() })) window.location.reload();
});
el("#withdraw-form")?.addEventListener("submit", async (event) => {
  event.preventDefault();
  if (await send("withdraw")) window.location.reload();
});
