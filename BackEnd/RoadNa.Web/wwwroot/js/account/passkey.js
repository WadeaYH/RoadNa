"use strict";

// Passkeys: Face ID, a fingerprint or Windows Hello instead of a password.
// The browser asks the phone or laptop to unlock a key with the face or finger. The server never sees a face,
// only a public key that belongs to one account. This file talks to /account/passkey/* (PasskeyController).
(() => {
  const supported = () => Boolean(window.PublicKeyCredential
    && PublicKeyCredential.parseCreationOptionsFromJSON && PublicKeyCredential.parseRequestOptionsFromJSON);

  // This device itself can check a face, a finger or Windows Hello.
  const ready = async () => supported() && await PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable().catch(() => false);

  // Every POST carries the anti-forgery token the page was given.
  const post = (url, body) => fetch(url, {
    method: "POST",
    credentials: "same-origin",
    headers: { "Content-Type": "application/json", RequestVerificationToken: document.querySelector('input[name="__RequestVerificationToken"]')?.value || "" },
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  const friendly = (error) => {
    if (error?.name === "NotAllowedError") return "The passkey was cancelled or timed out. Try again.";
    if (error?.name === "InvalidStateError") return "This device already has a passkey for your account.";
    return error?.message || "Something went wrong. Try again.";
  };

  // Add a passkey to the signed-in account. Resolves when it is saved.
  async function register(name) {
    const start = await post("/account/passkey/registration-options");
    if (!start.ok) throw new Error("Could not start. Log in again and retry.");
    const options = PublicKeyCredential.parseCreationOptionsFromJSON(await start.json());
    const credential = await navigator.credentials.create({ publicKey: options });
    const saved = await post("/account/passkey/register", { credential: JSON.stringify(credential), name });
    if (!saved.ok) throw new Error((await saved.json().catch(() => ({}))).error || "The passkey was not saved.");
  }

  // Sign in with a passkey. Resolves with the address to open next.
  async function signIn() {
    const start = await post("/account/passkey/login-options");
    if (!start.ok) throw new Error("Could not start. Try again.");
    const options = PublicKeyCredential.parseRequestOptionsFromJSON(await start.json());
    const credential = await navigator.credentials.get({ publicKey: options });
    const done = await post("/account/passkey/login", { credential: JSON.stringify(credential) });
    const result = await done.json().catch(() => ({}));
    if (!done.ok) throw new Error(result.error || "This passkey is not known here.");
    return result.redirect || "/account/continue";
  }

  async function remove(id) {
    const done = await post("/account/passkey/remove", { id });
    if (!done.ok) throw new Error("The passkey could not be removed.");
  }

  const busy = (work) => (...args) => window.RoadNa.sending(work(...args));     // the pressed button shows it (ui.js)
  window.RoadNaPasskey = { supported, ready, register: busy(register), signIn: busy(signIn), remove: busy(remove), friendly };
})();
