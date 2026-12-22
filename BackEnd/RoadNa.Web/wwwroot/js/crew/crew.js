"use strict";

// Crew screens (Today, a job). Every crew action is one small POST to /team/task/<action>/<job>. On success the page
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
    const card = document.createElement("div");
    card.className = "toast-card";
    card.innerHTML = '<svg class="icon" width="24" height="24" aria-hidden="true" focusable="false"><use href="#i-alert"/></svg><p class="toast-card__text"><strong></strong><span></span></p><button type="button" class="btn btn--secondary"></button>';
    card.querySelector("strong").textContent = title;
    card.querySelector("span").textContent = text;
    const button = card.querySelector("button");
    button.textContent = retry ? "Try again" : "OK";
    button.addEventListener("click", () => { region.replaceChildren(); retry?.(); });
    region.replaceChildren(card);
  };

  // Shows the new state of the job, and the server's message once the page is back.
  const finish = (message) => {
    try { sessionStorage.setItem(KEEP, message || "Done."); } catch { /* the message is a nicety */ }
    window.location.reload();
  };

  // POST one action for a job. Answers true when it went through.
  const send = (action, orderId, data = {}, what = "That didn't go through.") => window.RoadNa.sending(request(action, orderId, data, what));
  const request = async (action, orderId, data, what) => {
    let reply;
    try {
      const response = await fetch(`/team/task/${action}/${orderId}`, { method: "POST", credentials: "same-origin", body: new URLSearchParams({ ...data, __RequestVerificationToken: csrf() }) });
      reply = await response.json();
    } catch {
      fail(what, "Check your signal and try again.", () => send(action, orderId, data, what));
      return false;
    }
    if (!reply.ok) { fail(what, reply.error || "Please try again."); return false; }
    finish(reply.message);
    return true;
  };

  // The message from the action before the reload
  document.addEventListener("DOMContentLoaded", () => {
    try { const kept = sessionStorage.getItem(KEEP); if (kept) { sessionStorage.removeItem(KEEP); say(kept); } } catch { /* ignore */ }
  });

  // One-tap steps anywhere on a crew screen: <button data-do="on-my-way" data-order="12">, and a member's
  // <button data-tell="Omar" data-order="12">, which leaves a note the leader and the supervisor read.
  document.addEventListener("click", (event) => {
    const button = event.target.closest?.("button[data-do], button[data-tell]");
    if (!button || button.dataset.busy) return;
    if (window.Crew.photoWaiting?.()) { say("Wait until the photo is sent."); return; }
    button.dataset.busy = "1";
    const { do: step, order, tell } = button.dataset;
    const sent = tell ? send("note", order, { body: `Ready to send, ${tell}: the before and after photos are in.` }, "The message didn't go through.") : send(step, order);
    sent.then((ok) => { if (!ok) delete button.dataset.busy; });
  });

  return { send, fail, say, finish, csrf };
})();
