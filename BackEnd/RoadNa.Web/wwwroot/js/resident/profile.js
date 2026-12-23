"use strict";

// Profile (resident). The page is drawn by the server. Each form is a small POST (details, password), and the two privacy
// switches save as soon as they are flipped (/resident/profile/<action>).
const { post, toast } = window.RoadNa;

document.querySelectorAll("form[data-post]").forEach((form) => {
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    const data = Object.fromEntries(new FormData(form).entries());
    if (data.confirmPassword !== undefined && data.confirmPassword !== data.newPassword) { toast("The two new passwords are not the same."); return; }
    delete data.confirmPassword;
    const result = await post(form.dataset.post, data);
    if (!result.ok) return;
    toast(form.dataset.done);
    if (form.querySelector('[type="password"]')) form.reset();
  });
});

// Privacy switches
const privacy = [...document.querySelectorAll("[data-privacy]")];
privacy.forEach((box) => box.addEventListener("change", async () => {
  const result = await post("/resident/profile/privacy", { showFirstName: document.querySelector("#show-name").checked, allowContact: document.querySelector("#allow-contact").checked });
  if (result.ok) toast("Saved.");
  else box.checked = !box.checked;
}));

// Language: Arabic previews the right-to-left layout; the English copy stays English until translations are connected.
const langButtons = [...document.querySelectorAll("[data-lang]")];
langButtons.forEach((button) => {
  button.addEventListener("click", () => {
    langButtons.forEach((b) => b.setAttribute("aria-pressed", String(b === button)));
    document.documentElement.lang = "en";
    document.documentElement.dir = button.dataset.lang === "ar" ? "rtl" : "ltr";
  });
});

// Computers have room for the details, so they stand open there. A link to #password opens that part.
if (window.matchMedia("(min-width: 1024px)").matches) document.querySelector("#details").open = true;
document.querySelectorAll(".me-list details").forEach((part) => { if (location.hash === `#${part.id}`) part.open = true; });
