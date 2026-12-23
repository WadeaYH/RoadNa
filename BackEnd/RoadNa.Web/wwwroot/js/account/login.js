"use strict";

// Log in. The email and password are an ordinary form the server checks. This file only adds the face or fingerprint button:
// it shows when this device has a face or fingerprint reader (or Windows Hello), and then goes where the person was going.
(async () => {
  const area = document.getElementById("passkey-area");
  const button = document.getElementById("passkey-login");
  const error = document.getElementById("passkey-error");
  if (!await window.RoadNaPasskey?.ready()) return;
  area.hidden = false;
  button.addEventListener("click", async () => {
    error.hidden = true;
    button.disabled = true;
    try {
      const to = await window.RoadNaPasskey.signIn();
      const next = document.querySelector('.acct-form [name="next"]').value;
      window.location.assign(next ? `${to}?next=${encodeURIComponent(next)}` : to);
    } catch (problem) {
      error.textContent = window.RoadNaPasskey.friendly(problem);
      error.hidden = false;
      button.disabled = false;
    }
  });
})();
