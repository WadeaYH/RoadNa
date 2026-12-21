"use strict";

// The super admin's "Working in" switcher. Picking a city saves it on the server (POST /platform/working-city) and reloads the page,
// so every screen shows, and changes, that city's data. Nothing is decided in the browser.
(() => {
  const button = document.getElementById("muni-btn");
  const menu = document.getElementById("muni-menu");
  const csrf = document.querySelector('meta[name="roadna-csrf"]')?.content;
  if (!button || !menu) return;

  const toggle = (open) => {
    menu.hidden = !open;
    button.setAttribute("aria-expanded", String(open));
    if (open) menu.querySelector('[aria-current="true"], .muni__opt')?.focus({ preventScroll: true });
  };

  button.addEventListener("click", () => toggle(menu.hidden));
  document.addEventListener("pointerdown", (e) => { if (!button.parentElement.contains(e.target)) toggle(false); });
  button.parentElement.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && !menu.hidden) { e.preventDefault(); toggle(false); button.focus(); }
  });

  menu.addEventListener("click", async (e) => {
    const option = e.target.closest("button[data-city]");
    if (!option) return;
    if (option.getAttribute("aria-current") === "true") { toggle(false); return; }
    option.disabled = true;
    try {
      const response = await fetch("/platform/working-city", {
        method: "POST",
        headers: { "Content-Type": "application/x-www-form-urlencoded", RequestVerificationToken: csrf ?? "" },
        body: new URLSearchParams({ id: option.dataset.city }),
      });
      if (!response.ok) throw new Error("switch failed");
      location.reload();
    } catch {
      option.disabled = false;
      option.querySelector("strong").textContent = "Could not switch. Try again.";
    }
  });
})();
