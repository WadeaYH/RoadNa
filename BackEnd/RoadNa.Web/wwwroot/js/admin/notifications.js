"use strict";

// "Mark all as read" on the staff notifications page. The server marks them; the page only updates what it shows.
(() => {
  const button = document.getElementById("mark-all");
  const csrf = document.querySelector('meta[name="roadna-csrf"]')?.content;
  if (!button) return;
  button.addEventListener("click", async () => {
    button.disabled = true;
    try {
      const response = await window.RoadNa.sending(fetch("/admin/notifications/mark-all-read", { method: "POST", headers: { RequestVerificationToken: csrf ?? "" } }));
      if (!response.ok) throw new Error("failed");
      document.querySelectorAll(".note.is-unread").forEach((li) => { li.classList.remove("is-unread"); li.querySelector(".note__dot")?.remove(); });
      document.querySelectorAll(".menu-bell__dot").forEach((dot) => dot.remove());   // the menu has a bell, and so has the phone's top bar
      document.getElementById("notes-status").textContent = "You have read everything.";
      button.remove();
    } catch {
      button.disabled = false;
      document.getElementById("notes-status").textContent = "Could not mark them as read. Try again.";
    }
  });
})();
