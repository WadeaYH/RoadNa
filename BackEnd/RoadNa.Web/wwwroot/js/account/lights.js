"use strict";

// The street lamps behind the account pages: a button stops them, and they hold still while somebody types. The moves themselves are in css/account.css.
(() => {
  const KEY = "roadna-lights", REST = 4000;   // so long after the last key the lamps go on
  const root = document.documentElement, button = document.querySelector("[data-lights-button]");
  if (!button) return;
  let on = true, timer = 0;
  try { on = localStorage.getItem(KEY) !== "off"; } catch { /* private window: the choice lasts for this page */ }

  const show = () => {
    root.toggleAttribute("data-lights-off", !on);
    button.textContent = on ? "Stop the lights" : "Start the lights";
  };
  button.addEventListener("click", () => {
    on = !on;
    try { on ? localStorage.removeItem(KEY) : localStorage.setItem(KEY, "off"); } catch { /* the same */ }
    show();
  });
  const typing = (event) => {
    if (!event.target.closest?.("input, textarea, select")) return;
    root.toggleAttribute("data-typing", true);
    clearTimeout(timer);
    timer = setTimeout(() => root.removeAttribute("data-typing"), REST);
  };
  document.addEventListener("keydown", typing);
  document.addEventListener("input", typing);
  show();
  button.hidden = false;   // without scripts there is no button; with reduced motion the style sheet keeps it away
})();
