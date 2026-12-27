"use strict";

// Photos from the crew's phone: <input type="file" data-photo="before|after" data-order="12">, on Today and on the job page.
// A card shows the photo and how much of it is sent. When the internet is slow or gone, the photo stays in the card
// with Try again, and it goes by itself when the connection comes back. Up to 4 at a time, JPG or PNG under 10 MB.
(() => {
  const STALLED = 45000;   // no part of the photo moved for this long: stop waiting and say so
  const { say, finish, csrf } = window.Crew;
  let job = null;          // the photos in the card: { kind, order, files, preview, failed, xhr }

  const card = document.createElement("section");
  card.className = "sender";
  card.setAttribute("aria-label", "Sending a photo");
  card.hidden = true;
  card.innerHTML = `<div class="sender__top"><img alt="The photo you took" width="64" height="64"><p role="status"><strong></strong><span></span></p></div>
    <div class="sender__bar" role="progressbar" aria-label="Photo sent" aria-valuemin="0" aria-valuemax="100"><i></i></div>
    <div class="sender__do"><button class="go" type="button">Try again</button><button class="btn btn--secondary" type="button">Remove</button></div>`;
  document.body.append(card);
  const [title, text] = card.querySelectorAll("strong, p span");
  const bar = card.querySelector(".sender__bar"), actions = card.querySelector(".sender__do");
  const [again, remove] = actions.children;

  const progress = (part) => {
    bar.firstElementChild.style.transform = `scaleX(${part})`;
    bar.setAttribute("aria-valuenow", String(Math.round(part * 100)));
  };
  const show = (failed, heading, message, retry = true) => {
    card.hidden = false;
    card.classList.toggle("sender--failed", failed);
    title.textContent = heading;
    text.textContent = message;
    bar.hidden = failed;
    actions.hidden = !failed;
    again.hidden = !retry;
  };
  const close = () => {
    if (job) URL.revokeObjectURL(job.preview);
    job = null;
    card.hidden = true;
  };
  const failed = (message, retry = true) => {
    job.failed = true;
    job.xhr = null;
    const many = job.files.length > 1;
    show(true, many ? "The photos were not sent" : "The photo was not sent", message, retry);
  };

  const start = () => {
    const mine = job;
    const count = mine.files.length;
    mine.failed = false;
    progress(0);
    show(false, count > 1 ? `Sending ${count} photos` : `Sending the ${mine.kind} photo`, "Keep this page open.");
    if (!navigator.onLine) { failed("No internet. It is kept here and goes when you are back online."); return; }

    const form = new FormData();
    form.append("kind", mine.kind);
    mine.files.forEach((file) => form.append("photos", file));
    form.append("__RequestVerificationToken", csrf());

    const xhr = mine.xhr = new XMLHttpRequest();
    let timer;
    const alive = () => { clearTimeout(timer); timer = setTimeout(() => xhr.abort(), STALLED); };
    const lost = () => { clearTimeout(timer); if (job === mine) failed("The internet is too slow or gone. It is kept here, so try again."); };
    xhr.upload.addEventListener("progress", (event) => {
      alive();
      if (!event.lengthComputable) return;
      const part = event.loaded / event.total;
      progress(part);
      text.textContent = part < 1 ? `${Math.floor(part * 100)}% sent. Keep this page open.` : "Almost done.";
    });
    xhr.addEventListener("load", () => {
      clearTimeout(timer);
      let reply = null;
      try { reply = JSON.parse(xhr.responseText); } catch { /* not our answer: a proxy or a sign-in page */ }
      if (reply?.ok) { close(); finish(reply.message); return; }
      if (reply) failed(reply.error || "Please try again.", false);          // the server said no: sending it again would not help
      else failed("The site could not save it. It is kept here, so try again.");
    });
    xhr.addEventListener("error", lost);
    xhr.addEventListener("abort", lost);
    xhr.open("POST", `/team/task/photo/${mine.order}`);
    xhr.send(form);
    alive();
  };

  document.addEventListener("change", (event) => {
    const input = event.target.closest?.("[data-photo]");
    if (!input) return;
    const files = [...input.files].slice(0, 4);
    input.value = "";
    if (!files.length) return;
    if (job) { say(job.failed ? "Send or remove the waiting photo first." : "Wait until the photo is sent."); return; }
    if (files.some((file) => !/^image\/(png|jpeg)$/.test(file.type) || file.size > 10 * 1024 * 1024)) { say("Use a JPG or PNG photo under 10 MB."); return; }
    job = { kind: input.dataset.photo, order: input.dataset.order, files, preview: URL.createObjectURL(files[0]) };
    card.querySelector("img").src = job.preview;
    start();
  });
  again.addEventListener("click", () => { if (job?.failed) start(); });
  remove.addEventListener("click", close);
  window.addEventListener("online", () => { if (job?.failed && !again.hidden) start(); });
  // Leaving now would lose the photo, so the browser asks first
  window.addEventListener("beforeunload", (event) => { if (job) event.preventDefault(); });
  window.Crew.photoWaiting = () => job !== null;

  // Taking a photo away: a list with the photos of one side, then one question. The server decides which photo may go.
  document.addEventListener("click", async (event) => {
    const open = event.target.closest?.("[data-remove]"), one = event.target.closest?.(".gone-list [data-remove-photo]");
    if (open) document.getElementById(`remove-${open.dataset.remove}`).showModal();
    if (event.target.closest?.("[data-close-remove]")) event.target.closest("dialog").close();
    if (!one) return;
    const order = document.getElementById("task").dataset.order;
    const done = await window.RoadNa.ask({
      title: "Remove this photo?", text: "Your crew and your supervisor no longer see it.", yes: "Remove it", danger: true,
      work: () => window.RoadNa.post(`/team/task/remove-photo/${order}`, { photo: one.dataset.removePhoto }),
    });
    if (done) finish(done.message);
  });
})();
