"use strict";

// Profile (resident). The page is drawn by the server. Each form is a small POST (details, password), and the two privacy
// switches save as soon as they are flipped (/resident/profile/<action>).
const { post, toast, ask, reload, findPlace } = window.RoadNa;

document.querySelectorAll("form[data-post]").forEach((form) => {
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    const data = Object.fromEntries(new FormData(form).entries());
    if (data.confirmPassword !== undefined && data.confirmPassword !== data.newPassword) { toast("The two new passwords are not the same."); return; }
    delete data.confirmPassword;
    let result = await post(form.dataset.post, data);
    if (!result.ok) return;
    // Nothing is saved yet: the name looks unusual, and the person says whether it is right.
    if (result.askName) {
      result = await ask({ title: "Is this your full name?", text: `${data.fullName.trim()}. The city uses it when it answers you.`, yes: "Yes, it is", work: () => post(form.dataset.post, { ...data, nameIsRight: true }) });
      if (!result) { form.elements.fullName.focus(); return; }
    }
    if (data.fullName !== undefined) { reload(form.dataset.done); return; }   // the name also stands at the top of the page
    toast(form.dataset.done);
    if (form.querySelector('[type="password"]')) form.reset();
  });
});

// "Find my city", only for someone who chose their city by hand
const find = document.getElementById("find-city");
find?.addEventListener("click", async () => {
  const answer = document.getElementById("find-answer");
  answer.textContent = "Looking for your city.";
  const found = await findPlace("/account/find-place", "Try again on your phone.");
  answer.textContent = found.ok ? found.said : found.error;
  if (found.ok) for (const old of [...find.parentElement.children]) if (old !== answer) old.remove();      // "You chose it by hand" is no longer so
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
