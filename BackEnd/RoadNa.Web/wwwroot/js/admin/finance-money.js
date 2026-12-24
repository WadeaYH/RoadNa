"use strict";

// Budget and costs: the manager sets a budget or moves money, each in its own dialog.
// The server checks everything (own city, a budget on both sides, enough left) and answers JSON.
document.querySelectorAll("[data-opens]").forEach((button) => button.addEventListener("click", () => {
  const box = document.getElementById(button.dataset.opens);
  box.querySelector(".form-error").hidden = true;
  box.showModal();
}));
document.querySelectorAll("[data-money-form]").forEach((form) => {
  form.querySelector("[data-close]").addEventListener("click", () => form.closest("dialog").close());
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const error = form.querySelector(".form-error");
    error.hidden = true;
    const result = await window.RoadNa.post(`/admin/finance/${form.dataset.moneyForm}`, Object.fromEntries(new FormData(form)), { quiet: true });
    if (!result.ok) { error.textContent = result.error || "That did not work. Please try again."; error.hidden = false; return; }
    window.RoadNa.reload(form.dataset.moneyForm === "transfer" ? "The money is moved." : "The budget is saved.");
  });
});
