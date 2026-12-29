"use strict";

// The letter on Contact us. The server checks everything again (Services/Contact); here a mistake is only said sooner.
// "Your letter is with us" shows only when the server says that the email was really sent. When it was not, every word stays in its field.
(() => {
  const form = document.getElementById("letter-form"), sent = document.getElementById("letter-sent");
  if (!form || !sent) return;
  const $ = (id) => document.getElementById(id);
  const fields = $("letter-fields"), street = $("letter-street"), extra = $("letter-extra"), failure = $("letter-error"), button = form.querySelector("[type=submit]");
  const EXTRA = {
    report: { label: "Report number", hint: "RN-2026-0015", missing: "Write the number of your report." },
    city: { label: "Your city, and your job there", hint: "Salt, head of public works", missing: "Write your city, and your job there." },
  };
  const kind = () => form.elements.kind.value;

  const say = (name, words) => {
    const line = $(`${name}-error`), field = form.elements[name];
    line.textContent = words ?? "";
    line.hidden = !words;
    if (field instanceof Element) { if (words) field.setAttribute("aria-invalid", "true"); else field.removeAttribute("aria-invalid"); }
  };
  const fail = (words) => { failure.textContent = words ?? ""; failure.hidden = !words; };

  const show = () => {
    const now = kind(), more = EXTRA[now];
    street.hidden = now !== "street";
    fields.hidden = now === "street";
    extra.hidden = !more;
    if (more) { extra.querySelector("label").textContent = more.label; form.elements.extra.placeholder = more.hint; }
  };
  form.addEventListener("change", (event) => {
    if (event.target.name !== "kind") return;
    say("kind"); say("extra"); fail();
    form.elements.extra.value = "";      // a report number is not a city
    show();
  });
  form.addEventListener("input", (event) => { if (event.target.hasAttribute("aria-invalid")) say(event.target.name); });
  show();                                // the browser may keep the choice after Back

  const problems = () => {
    const text = (name) => form.elements[name].value.trim(), message = form.elements.message, found = [];
    if (!kind()) found.push(["kind", "Choose what your letter is about."]);
    if (text("name").length < 2) found.push(["name", "Write your name."]);
    if (!/^[^\s@<>,;"]+@[^\s@<>,;"]+\.[^\s@<>,;".]{2,}$/.test(text("email"))) found.push(["email", "Write a full email address, like name@example.com."]);
    if (!extra.hidden && text("extra").length < 2) found.push(["extra", EXTRA[kind()].missing]);
    if (text("message").length < Number(message.dataset.least)) found.push(["message", `Write a little more, at least ${message.dataset.least} characters.`]);
    return found;
  };
  const point = (name) => (name === "kind" ? form.querySelector("[name=kind]") : form.elements[name])?.focus();

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (button.getAttribute("aria-busy") === "true" || kind() === "street") return;
    ["kind", "name", "email", "extra", "message"].forEach((name) => say(name));
    fail();
    const wrong = problems();
    if (wrong.length) { wrong.forEach(([name, words]) => say(name, words)); point(wrong[0][0]); return; }

    button.textContent = "Sending...";
    const answer = await window.RoadNa.post(form.action, Object.fromEntries(new FormData(form)), { quiet: true });
    button.textContent = "Send the letter";
    if (answer.ok === true) {
      form.elements.message.value = form.elements.extra.value = "";
      form.hidden = true;
      sent.hidden = false;
      sent.querySelector("h2").focus({ preventScroll: true });
      sent.closest(".envelope").scrollIntoView({ block: "nearest" });
      return;
    }
    if (answer.field) { say(answer.field, answer.error); point(answer.field); }
    else fail(answer.error || "Your letter was not sent. Your text is still here, so please try again in a few minutes.");
  });

  $("letter-again").addEventListener("click", () => {
    sent.hidden = true;
    form.hidden = false;
    form.elements.message.focus();
  });
})();
