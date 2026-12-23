"use strict";

// The four password rules turn green while you type. The server has the same four rules.
const input = document.getElementById("new-password");
const rules = {
  length: (v) => v.length >= 8,
  case: (v) => /[a-z]/.test(v) && /[A-Z]/.test(v),
  number: (v) => /\d/.test(v),
  symbol: (v) => /[^A-Za-z0-9]/.test(v),
};
const items = [...document.querySelectorAll("#requirements li")];
const update = () => {
  items.forEach((item) => {
    const met = rules[item.dataset.rule](input.value);
    item.classList.toggle("is-met", met);
    item.querySelector("[data-met]").textContent = met ? ", done" : "";
  });
  input.setCustomValidity(input.value && items.some((i) => !i.matches(".is-met")) ? "Use big and small letters, a number and a symbol." : "");
};
input.addEventListener("input", update);
update();
