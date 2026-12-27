"use strict";

// Every account form: checks each field before the form is sent, shows the message under it, and goes to the first one that needs work.
// The server checks everything again. validate(scope) checks one part of a form (a register step) or all of it.
(() => {
  const MESSAGES = {
    fullName: "Enter your full name.",
    email: "Enter your email address.",
    password: "Enter a password.",
    newPassword: "Enter a new password.",
    confirmPassword: "Enter your password again.",
    phone: "Enter your mobile number.",
    city: "Choose your city.",
    area: "Choose your area.",
  };
  const message = (form, input) => {
    if (input.type === "radio") return form.querySelector(`[name="${input.name}"]:checked`) ? "" : MESSAGES[input.name];
    if (input.type === "checkbox") return input.checked ? "" : "Please confirm that you live or run a business in the municipality.";
    if (input.required && !input.value.trim()) return MESSAGES[input.name] || "Fill in this field.";
    if (input.validity.typeMismatch) return "Enter an email address such as name@example.com.";
    if (input.minLength > 0 && input.value.length < input.minLength) return `Use at least ${input.minLength} characters.`;
    const source = input.dataset.match && form.querySelector(input.dataset.match);
    if (source && input.value !== source.value) return "Your passwords do not match.";
    if (input.validity.customError && !source) return input.validationMessage;
    if (input.name === "phone" && !/^7[789]\d{7}$/.test(input.value.replace(/\D/g, "").replace(/^(962|0)/, ""))) return "Enter a Jordanian mobile number, such as 79 123 4567.";
    return "";
  };

  window.RoadNaAccount = {};
  document.querySelectorAll("form[data-account-form]").forEach((form) => {
    form.querySelectorAll('button[type="submit"]').forEach((b) => { b.disabled = false; });
    const fieldsIn = (scope) => [...scope.querySelectorAll("input, select")].filter((el) => el.required || el.minLength > 0 || el.dataset.match);
    const summary = form.querySelector("[data-error-summary]");
    const touched = new WeakSet();
    const check = (input) => {
      const error = message(form, input);
      const output = document.getElementById(`${input.id}-error`);
      input.setAttribute("aria-invalid", String(Boolean(error)));
      if (output) { output.textContent = error; output.hidden = !error; }
      return !error;
    };
    const validate = (scope = form) => {
      const fields = fieldsIn(scope);
      fields.forEach((f) => touched.add(f));
      const ok = fields.map(check).every(Boolean);
      // One step of a longer form is short: the words beside the field say enough, and its button stays on the screen.
      if (scope === form) { summary.textContent = ok ? "" : "Please check the highlighted fields."; summary.hidden = ok; }
      else if (ok) summary.hidden = true;
      if (!ok) {
        fields.find((f) => f.getAttribute("aria-invalid") === "true")?.focus();
      }
      return ok;
    };
    fieldsIn(form).forEach((input) => {
      input.addEventListener("blur", () => { if (input.value || touched.has(input)) { touched.add(input); check(input); } });
      input.addEventListener(input.tagName === "SELECT" || input.type === "checkbox" ? "change" : "input", () => {
        if (touched.has(input)) check(input);
        form.querySelectorAll(`[data-match="#${input.id}"]`).forEach((other) => { if (touched.has(other)) check(other); });
        if (!summary.hidden && fieldsIn(form).every((f) => !touched.has(f) || !message(form, f))) summary.hidden = true;
      });
    });
    form.querySelectorAll("input[type=radio]").forEach((radio) => radio.addEventListener("change", () => {
      const first = form.querySelector(`[name="${radio.name}"][required]`);
      if (first && touched.has(first)) check(first);
    }));
    form.noValidate = true;
    form.addEventListener("submit", (event) => {
      if (!validate()) { event.preventDefault(); event.stopImmediatePropagation(); }
    }, true);
    window.RoadNaAccount.validate = validate;
    window.RoadNaAccount.isFilled = (scope) => fieldsIn(scope).every((f) => !message(form, f));   // the same check without a word
  });

  // Show / Hide on the password buttons (ui.js switches the field type)
  document.querySelectorAll("[data-toggle-password]").forEach((button) => {
    button.addEventListener("click", () => { button.textContent = button.getAttribute("aria-pressed") === "true" ? "Hide" : "Show"; });
  });
})();
