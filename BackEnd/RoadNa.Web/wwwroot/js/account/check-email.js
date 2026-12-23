"use strict";

// "Send it again" waits a little after each send, so nobody sends ten emails by pressing fast. The page reloads after every send.
const button = document.getElementById("resend-btn");
if (button) {
  const label = button.textContent;
  let left = 47;
  const show = () => { button.disabled = left > 0; button.textContent = left > 0 ? `${label} (${left}s)` : label; };
  const timer = setInterval(() => { left -= 1; show(); if (left <= 0) clearInterval(timer); }, 1000);
  show();
}
