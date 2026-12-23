"use strict";

// The strip filters the messages the server drew; "Mark all as read" is saved on the server.
const strip = [...document.querySelectorAll("[data-filter]")];
const notes = [...document.querySelectorAll(".note")];
const empty = document.querySelector("#empty");
const markAll = document.querySelector("#mark-all");
let filter = "all";

const apply = () => {
  const isNew = (note) => note.classList.contains("is-unread");
  notes.forEach((note) => { note.hidden = filter === "unread" && !isNew(note); });
  document.querySelectorAll("#list section").forEach((day) => { day.hidden = !day.querySelector(".note:not([hidden])"); });
  empty.hidden = notes.some((note) => !note.hidden);
  const left = notes.filter(isNew).length;
  document.querySelector("#count-unread").textContent = left || "";
  markAll.hidden = left === 0;
  document.querySelectorAll(".icon-btn__dot").forEach((dot) => { dot.hidden = left === 0; });
};

strip.forEach((button) => button.addEventListener("click", () => {
  filter = button.dataset.filter;
  strip.forEach((b) => b.setAttribute("aria-pressed", String(b === button)));
  apply();
}));

markAll.addEventListener("click", async () => {
  const result = await window.RoadNa.post("/resident/notifications/mark-all-read");
  if (!result.ok) return;
  notes.forEach((note) => { note.classList.remove("is-unread"); note.querySelector(".note__new")?.remove(); });
  window.setTimeout(apply, 900);   // after the tick inside the button
});
