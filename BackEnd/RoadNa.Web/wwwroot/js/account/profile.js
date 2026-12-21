"use strict";

// Staff and crew profile (/team/profile, /admin/profile). The page is drawn by the server; each form is a small POST
// (data-post) answered with { ok, error }. ui.js gives RoadNa.post, RoadNa.toast and the show-password buttons.
const { post, toast } = window.RoadNa;

document.querySelectorAll("form[data-post]").forEach((form) => {
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    const data = Object.fromEntries(new FormData(form).entries());
    if (data.confirmPassword !== undefined && data.confirmPassword !== data.newPassword) { toast("The two new passwords are not the same."); return; }
    delete data.confirmPassword;
    const button = form.querySelector('[type="submit"]');
    button.disabled = true;
    const result = await post(form.dataset.post, data);
    button.disabled = false;
    if (!result.ok) return;
    toast(form.dataset.done);
    if (form.querySelector('[type="password"]')) { form.reset(); showPassword(false); }
    else form.querySelectorAll("input").forEach((input) => { input.defaultValue = input.value; }); // Cancel now goes back to the saved values
  });
});

// "Change password" opens the password form under it.
const opener = document.getElementById("password-open");
const passwordForm = document.getElementById("password-form");
const showPassword = (open) => {
  if (!opener || !passwordForm) return;
  passwordForm.hidden = !open;
  opener.setAttribute("aria-expanded", String(open));
  if (open) passwordForm.querySelector("input")?.focus();
};
opener?.addEventListener("click", () => showPassword(passwordForm.hidden));
