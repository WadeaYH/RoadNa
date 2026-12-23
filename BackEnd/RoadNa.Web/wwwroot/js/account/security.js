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

// What the "Remove" button of the question does; a problem is said inside the question.
const removal = (id) => () => window.RoadNaPasskey.remove(id).then(() => ({ ok: true }), (error) => ({ ok: false, error: window.RoadNaPasskey.friendly(error) }));

document.querySelectorAll("[data-remove-passkey]").forEach((button) => {
  button.addEventListener("click", async () => {
    if (!await window.RoadNa.ask({ title: `Remove ${button.dataset.name}?`, text: "You can still log in with your password. You can add this device again later.", yes: "Remove", danger: true, work: removal(button.dataset.removePasskey) })) return;
    window.RoadNa.reload("Removed");
  });
});
