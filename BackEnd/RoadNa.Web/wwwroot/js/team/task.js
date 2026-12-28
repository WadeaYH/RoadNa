"use strict";

// The crew's job page. The server draws the job; crew.js sends the one-tap steps and photos.js the photos.
// This script adds the rest: the step bar, the still map, copy address, notes with ready phrases and "Can't finish".
(() => {
  const box = document.getElementById("task");
  const { order: orderId, place } = box.dataset;
  const lat = Number(box.dataset.lat), lng = Number(box.dataset.lng);
  const $ = (id) => document.getElementById(id);
  const { send, say } = window.Crew;

  // The step bar fills once to the new step after the job moved, then rests. Opening the page again moves nothing.
  const bar = $("steps");
  const at = Number(bar.dataset.at), key = `roadna-step-${orderId}`;
  let before = null;
  try { before = sessionStorage.getItem(key); sessionStorage.setItem(key, String(at)); } catch { /* the bar just shows the step */ }
  if (before !== null && Number(before) !== at) {
    const steps = [...bar.querySelectorAll(".step")];
    const was = Number(before);
    if (was < at) { steps[was]?.classList.add("was-current", "is-filling"); steps.slice(was + 1, at).forEach((step) => step.classList.add("is-filling")); }
    steps[at]?.classList.add("is-filling");
  }

  // Place: a still map with the pin; directions are a plain link to the maps app.
  const map = window.RoadNaMap?.create($("t-map"), { still: true, zoom: 16, center: [lat, lng] });
  window.RoadNaMap?.pin(map, { lat, lng, tone: "amber", icon: box.dataset.icon, label: place, interactive: false });
  $("copy-place")?.addEventListener("click", async () => {
    try { await navigator.clipboard.writeText(place); say("Address copied."); }
    catch { say("Select the address and copy it by hand."); }
  });

  // The bar with the next step grows with the text of the phone: the page leaves that much more room under it (--dock-more in crew.css).
  const dock = $("step-dock");
  if (dock) new ResizeObserver(() => document.documentElement.style.setProperty("--dock-more", `${Math.max(0, dock.offsetHeight - 124)}px`)).observe(dock);

  // "After photo needed first": shows where the camera is
  document.querySelector("[data-show-camera]")?.addEventListener("click", (event) => {
    const input = document.querySelector(`.shot--take [data-photo="${event.currentTarget.dataset.showCamera}"]`);
    input?.closest(".shot").scrollIntoView({ block: "center", behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth" });
    input?.focus({ preventScroll: true });
  });

  // Ready notes: a press puts the phrase in the note, a second press takes it out, so nobody types with gloves on.
  const text = $("note-text");
  const chips = [...document.querySelectorAll("[data-quick]")];
  const sync = () => chips.forEach((chip) => chip.setAttribute("aria-pressed", String(text.value.includes(chip.dataset.quick))));
  chips.forEach((chip) => chip.addEventListener("click", () => {
    const phrase = chip.dataset.quick;
    text.value = (text.value.includes(phrase) ? text.value.replace(phrase, "") : `${text.value} ${phrase}`).replace(/\s+/g, " ").trim();
    sync();
  }));
  text?.addEventListener("input", sync);
  $("note-form")?.addEventListener("submit", (event) => {
    event.preventDefault();
    const body = text.value.trim();
    if (!body) { say("Press a ready note or write one first."); text.focus(); return; }
    if (window.Crew.photoWaiting?.()) { say("Wait until the photo is sent."); return; }
    send("note", orderId, { body }, "The note didn't go through.");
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
})();
