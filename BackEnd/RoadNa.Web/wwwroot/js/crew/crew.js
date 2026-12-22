"use strict";

// Crew screens (Today, Task). Every crew action is one small POST to /team/task/<action>/<job>. On success the page
// reloads, so what the crew sees is always what the server saved, and the server's message shows after the reload.
// When the phone has no signal, a card says what did not go through, with Try again. ui.js (RoadNa.toast) loads first.
window.Crew = (() => {
  const KEEP = "roadna-crew-toast";
  const csrf = () => document.querySelector('meta[name="roadna-csrf"]')?.content || "";
  const say = (text) => window.RoadNa?.toast(text);

  // The error card: what went wrong, why, and Try again when trying again can help.
  let region = null;
  const fail = (title, text, retry) => {
    if (!region) {
      region = document.createElement("div");
      region.className = "toast-region";
      region.setAttribute("role", "alert");
      document.body.append(region);
    }
    region.replaceChildren();
    const card = document.createElement("div");
    card.className = "toast-card";
    card.innerHTML = '<svg class="icon" width="22" height="22" aria-hidden="true" focusable="false"><use href="#i-alert"/></svg><p class="toast-card__text"><strong></strong><span></span></p>';
    card.querySelector("strong").textContent = title;
    card.querySelector("span").textContent = text;
    const button = (label, onClick, cls) => {
      const b = document.createElement("button");
      b.type = "button";
      b.className = cls;
      b.textContent = label;
      b.addEventListener("click", () => { region.replaceChildren(); onClick?.(); });
      card.append(b);
    };
    if (retry) button("Try again", retry, "btn btn--secondary");
    else button("OK", null, "btn btn--quiet");
    region.append(card);
  };

  // POST one action for a job. data may be an object or FormData (photos). Answers true when it went through.
  const send = (action, orderId, data = {}, what = "That didn't go through.") => window.RoadNa.sending(request(action, orderId, data, what));
  const request = async (action, orderId, data, what) => {
    const body = data instanceof FormData ? new FormData() : new URLSearchParams();
    for (const [key, value] of data instanceof FormData ? data.entries() : Object.entries(data)) body.append(key, value);
    body.append("__RequestVerificationToken", csrf());
    let reply;
    try {
      const response = await fetch(`/team/task/${action}/${orderId}`, { method: "POST", body, credentials: "same-origin" });
      reply = await response.json();
    } catch {
      fail(what, "Check your signal and try again.", () => send(action, orderId, data, what));
      return false;
    }
    if (!reply.ok) { fail(what, reply.error || "Please try again."); return false; }
    try { sessionStorage.setItem(KEEP, reply.message || "Done."); } catch { /* the message is a nicety */ }
    window.location.reload();
    return true;
  };

  // The message from the action before the reload
  document.addEventListener("DOMContentLoaded", () => {
    try { const kept = sessionStorage.getItem(KEEP); if (kept) { sessionStorage.removeItem(KEEP); say(kept); } } catch { /* ignore */ }
  });

  // One-tap steps anywhere on a crew screen: <button data-do="on-my-way" data-order="12">.
  // A button marked aria-disabled says why instead (its reason is the element named by aria-describedby).
  document.addEventListener("click", (event) => {
    const button = event.target.closest?.("button[data-do]");
    if (!button) return;
    if (button.getAttribute("aria-disabled") === "true") {
      const why = document.getElementById(button.getAttribute("aria-describedby") || "");
      say(why?.textContent.trim() || "Not yet.");
      return;
    }
    if (button.dataset.busy) return;
    button.dataset.busy = "1";
    send(button.dataset.do, button.dataset.order).then((ok) => { if (!ok) delete button.dataset.busy; });
  });

  return { send, fail, say };
})();
