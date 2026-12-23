"use strict";

// Presentation only: a live strength meter and the four password rules. The password is never stored
// or sent; shared/account.js shows the message below the field; ASP.NET will own the real update.
const input = document.querySelector("#new-password");
const meter = document.querySelector("#strength");
const meterText = document.querySelector("#strength-text");
const rules = {
  length: (v) => v.length >= 8,
  case: (v) => /[a-z]/.test(v) && /[A-Z]/.test(v),
  number: (v) => /\d/.test(v),
  symbol: (v) => /[^A-Za-z0-9]/.test(v),
};
const LABELS = ["not entered yet", "weak", "fair", "good", "strong"];

const update = () => {
  const value = input.value;
  let met = 0;
  document.querySelectorAll("#requirements li").forEach((item) => {
    const ok = rules[item.dataset.rule](value);
    item.classList.toggle("is-met", ok);
    if (ok) met += 1;
  });
  const level = value ? Math.max(1, met) : 0;
  meter.dataset.score = String(level);
  meterText.textContent = LABELS[level];
  input.setCustomValidity(value && met < Object.keys(rules).length ? "Use upper and lower case letters, a number and a symbol." : "");
};
input.addEventListener("input", update);
update();
