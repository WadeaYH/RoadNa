"use strict";

// Field crew job page (main flow steps 5 to 10). The server draws the job; crew.js sends the one-tap steps
// (on my way, arrived, start, submit, each a button with data-do). This script adds the rest: the still map,
// copy address, photos from the phone camera, notes with quick phrases, "Tell the leader it's ready" and Can't finish.
const box = document.getElementById("task");
const orderId = box.dataset.order;
const lat = Number(box.dataset.lat);
const lng = Number(box.dataset.lng);
const place = box.dataset.place;
const canAct = box.dataset.canAct === "true";
const $ = (id) => document.getElementById(id);
const { send, say } = window.Crew;

// Place: a still map with the pin; directions are a plain link to the maps app.
const map = window.RoadNaMap?.create($("t-map"), { still: true, zoom: 16, center: [lat, lng] });
window.RoadNaMap?.pin(map, { lat, lng, tone: "amber", icon: "i-construction", label: place, interactive: false });
$("copy-place")?.addEventListener("click", async () => {
  try { await navigator.clipboard.writeText(place); say("Address copied."); }
  catch { say("Select the address and copy it by hand."); }
});

if (canAct) {
  // Photos from the phone camera (or a file picker on a computer). Up to 4 at a time, JPG or PNG under 10 MB.
  document.addEventListener("change", (event) => {
    const input = event.target.closest?.("[data-photo]");
    if (!input) return;
    const files = [...input.files].slice(0, 4);
    input.value = "";
    if (!files.length) return;
    if (files.some((file) => !/^image\/(png|jpeg)$/.test(file.type) || file.size > 10 * 1024 * 1024)) { say("Use a JPG or PNG photo under 10 MB."); return; }
    const form = new FormData();
    form.append("kind", input.dataset.photo);
    files.forEach((file) => form.append("photos", file));
    say(files.length === 1 ? "Sending the photo..." : "Sending the photos...");
    send("photo", orderId, form, input.dataset.photo === "before" ? "The before photo didn't upload." : "The after photo didn't upload.");
  });

  // Quick notes: one tap adds a ready phrase, so nobody types with gloves on.
  document.querySelectorAll("[data-quick]").forEach((button) => button.addEventListener("click", () => {
    const text = $("note-text");
    text.value = text.value.trim() ? `${text.value.trim()} ${button.dataset.quick}` : button.dataset.quick;
    text.focus();
  }));
  $("note-form")?.addEventListener("submit", (event) => {
    event.preventDefault();
    const text = $("note-text").value.trim();
    if (!text) { $("note-text").focus(); return; }
    send("note", orderId, { body: text }, "The note didn't go through.");
  });

  // A member cannot submit: they tell the leader the job is ready, as a team note the leader and the supervisor read.
  $("ready-btn")?.addEventListener("click", (event) => {
    const button = event.currentTarget;
    button.disabled = true;
    send("note", orderId, { body: `Ready to submit, ${button.dataset.leader}: the before and after photos are in.` }, "The message didn't go through.")
      .then((ok) => { if (!ok) button.disabled = false; });
  });

  // A job the crew cannot finish goes back to the reviewer (the leader decides).
  const dialog = $("cant-dialog");
  $("cant-btn")?.addEventListener("click", () => dialog.showModal());
  $("cant-cancel")?.addEventListener("click", () => dialog.close());
  $("cant-form")?.addEventListener("submit", (event) => {
    event.preventDefault();
    const why = $("cant-form").elements.why.value;
    const note = $("cant-note").value.trim();
    dialog.close();
    send("cant-finish", orderId, { reason: note ? `${why} (${note})` : why }, "The job was not returned.");
  });
}
