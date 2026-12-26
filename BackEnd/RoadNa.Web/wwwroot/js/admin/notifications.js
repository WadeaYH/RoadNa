"use strict";

// The staff and crew notifications page: "Mark all as read" and the email switches. The server keeps both.
(() => {
  const root = document.getElementById("notes");
  if (!root) return;
  const base = root.dataset.base;

  // Reading can change what needs the person, so the page is drawn again by the server.
  document.getElementById("mark-all")?.addEventListener("click", async () => {
    const result = await window.RoadNa.post(`${base}/mark-all-read`);
    if (result?.ok) location.reload();
  });

  root.addEventListener("click", async (event) => {
    const button = event.target.closest("[data-email]");
    if (!button) return;
    const on = button.getAttribute("aria-pressed") !== "true";
    const result = await window.RoadNa.post(`${base}/email`, { key: button.dataset.email, on });
    if (!result?.ok) return;   // the shared post says what went wrong, and the switch stays as it was
    button.setAttribute("aria-pressed", String(on));
    document.getElementById("tell-status").textContent = `${button.getAttribute("aria-label")}: ${on ? "on" : "off"}.`;
  });
})();
