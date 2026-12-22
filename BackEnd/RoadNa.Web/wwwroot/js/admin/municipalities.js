"use strict";

// Cities (super admin). The server draws everything. This script shows the card of the city that was picked,
// and "Open this city" makes it the working city (the same POST as the switcher in the menu) and opens its dashboard.
const { post, toast } = window.RoadNa;
const page = document.getElementById("cities");

page.addEventListener("click", async (event) => {
  const pick = event.target.closest("[data-city]"), open = event.target.closest("[data-open]");
  if (pick) {
    page.querySelectorAll("[data-card]").forEach((card) => { card.hidden = card.id !== `m-${pick.dataset.city}`; });
    page.querySelectorAll("[data-city]").forEach((button) => button.setAttribute("aria-pressed", String(button.dataset.city === pick.dataset.city)));
    // On a phone the card is far from the button, so bring it into view.
    document.getElementById(`m-${pick.dataset.city}`).scrollIntoView({ behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "nearest" });
  }
  if (open) {
    const result = await post("/platform/working-city", { id: open.dataset.open });
    if (result.ok) window.location.assign("/admin/dashboard");
    else toast(result.error || "That did not work. Please try again.");
  }
});
