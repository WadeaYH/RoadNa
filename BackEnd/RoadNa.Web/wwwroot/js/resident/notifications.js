"use strict";

// "Mark all as read" is saved on the server and marks every message, not only the page shown. js/list.js changes pages.
document.addEventListener("click", async (event) => {
  if (!event.target.closest("#mark-all")) return;
  const result = await window.RoadNa.post("/resident/notifications/mark-all-read");
  if (!result.ok) return;
  document.querySelectorAll(".note.is-unread").forEach((note) => { note.classList.remove("is-unread"); note.querySelector(".note__new")?.remove(); });
  document.querySelectorAll(".icon-btn__dot").forEach((dot) => { dot.hidden = true; });
  window.RoadNaLive?.ask();   // the number in the tab
  window.setTimeout(() => {   // after the tick inside the button
    if (new URL(location.href).searchParams.get("show") === "unread") { location.assign("/resident/notifications"); return; }
    document.querySelector("#count-unread").textContent = "";
    document.querySelector("#mark-all").hidden = true;
  }, 900);
});
