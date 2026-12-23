"use strict";

// Log in. The email and password are an ordinary form the server checks (the button in the form posts it).
// This file only adds the passkey button: shown when the browser supports passkeys, it opens Face ID,
// the fingerprint reader or Windows Hello and then goes to the person's first screen.
const passkeyArea = document.getElementById("passkey-area");
const passkeyButton = document.getElementById("passkey-login");
const passkeyError = document.getElementById("passkey-error");

if (window.RoadNaPasskey?.supported()) {
  passkeyArea.hidden = false;
  passkeyButton.addEventListener("click", async () => {
    passkeyError.hidden = true;
    passkeyButton.disabled = true;
    try {
      window.location.assign(await window.RoadNaPasskey.signIn());
    } catch (error) {
      passkeyError.textContent = window.RoadNaPasskey.friendly(error);
      passkeyError.hidden = false;
      passkeyButton.disabled = false;
    }
  });
}
