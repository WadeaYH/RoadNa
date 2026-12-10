"use strict";

// Finance: the manager sets a budget or moves money. The server checks everything (own city, enough left) and answers JSON.
document.querySelectorAll("[data-money-form]").forEach((form) => {
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const status = form.querySelector("[data-status]");
    const body = new URLSearchParams(new FormData(form));
    body.set("__RequestVerificationToken", document.querySelector('input[name="__RequestVerificationToken"]').value);
    try {
      const response = await fetch(`/admin/finance/${form.dataset.moneyForm}`, { method: "POST", body, credentials: "same-origin" });
      const result = await response.json();
      if (!result.ok) { status.textContent = result.error || "That did not work."; return; }
      window.location.reload();
    } catch {
      status.textContent = "We could not reach the server.";
    }
  });
});
