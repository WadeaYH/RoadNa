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
      document.querySelectorAll(".note-list__item.is-unread").forEach((li) => li.classList.remove("is-unread"));
      document.querySelector(".icon-btn__dot")?.remove();
      document.getElementById("notes-status").textContent = "You are all caught up.";
      button.remove();
    } catch {
      button.disabled = false;
      document.getElementById("notes-status").textContent = "Could not mark them as read. Try again.";
    }
  });
})();
