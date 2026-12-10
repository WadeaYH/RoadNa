"use strict";

// The security page: add a passkey for this device, or remove one.
const addButton = document.getElementById("passkey-add");
const nameInput = document.getElementById("passkey-name");
const message = document.getElementById("passkey-message");
const show = (text, bad) => { message.textContent = text; message.hidden = !text; message.classList.toggle("account-error", Boolean(bad)); };

if (!window.RoadNaPasskey?.supported()) {
  addButton.disabled = true;
  show("This browser cannot make passkeys. Try a recent Chrome, Edge, Safari or Firefox.", true);
} else {
  addButton.addEventListener("click", async () => {
    show("");
    addButton.disabled = true;
    try {
      await window.RoadNaPasskey.register(nameInput.value);
      window.location.reload();
    } catch (error) {
      show(window.RoadNaPasskey.friendly(error), true);
      addButton.disabled = false;
    }
  });
}

document.querySelectorAll("[data-remove-passkey]").forEach((button) => {
  button.addEventListener("click", async () => {
    button.disabled = true;
    try {
      await window.RoadNaPasskey.remove(button.dataset.removePasskey);
      window.location.reload();
    } catch (error) {
      show(window.RoadNaPasskey.friendly(error), true);
      button.disabled = false;
    }
  });
});
