"use strict";

// "For you" on the dashboard: always show, do not show, on and off, and forget. The server decides what stands there;
// after every button this script asks for the card again (/admin/dashboard/for-you).
(() => {
  const SAY = { pin: "This card is always shown.", free: "This card is no longer pinned.", hide: "This card is hidden.", "show-all": "The hidden cards can be shown again.", on: "It is on.", off: "It is off. Nothing is counted.", forget: "What you did is forgotten." };
  const keys = (box) => [...box.querySelectorAll(".mine__act[data-mine='hide']")].map((b) => b.dataset.card);

  const redraw = async (what, card) => {
    const old = document.getElementById("for-you"), had = keys(old);
    let html;
    try {
      const answer = await fetch("/admin/dashboard/for-you", { credentials: "same-origin" });
      if (!answer.ok || answer.redirected) throw new Error();
      html = await answer.text();
    } catch { location.reload(); return; }
    old.outerHTML = html;
    const box = document.getElementById("for-you");
    if (what === "hide" || what === "show-all") box.querySelectorAll(".mine__card").forEach((el, i) => el.classList.toggle("is-new", !had.includes(keys(box)[i])));
    // The keyboard stays where it was: on the same button, or on the first thing that is still there
    const same = card && what !== "hide" ? box.querySelector(`.mine__act[data-card="${card}"]`) : what === "on" || what === "off" ? box.querySelector(".switch input") : null;
    (same ?? box.querySelector(".mine__act, .mine__link, .switch input"))?.focus({ preventScroll: true });
    box.querySelector("[role=status]").textContent = SAY[what];
  };

  const send = (what, card) => window.RoadNa.post("/admin/dashboard/for-you", card ? { what, card } : { what }, { quiet: true });
  document.addEventListener("click", async (event) => {
    const button = event.target.closest("#for-you [data-mine]"), box = button?.closest("#for-you");
    if (!button || box.getAttribute("aria-busy")) return;
    const { mine: what, card } = button.dataset;
    let done;
    if (what === "forget") {
      done = await window.RoadNa.ask({
        title: "Forget what you did?", text: "The counts of what you opened and asked are deleted, with your pinned and hidden cards. RoadNa starts to learn again from today. Your saved chats stay.",
        yes: "Forget it", danger: true, work: () => send(what),
      });
      if (!done) return;
    } else {
      box.setAttribute("aria-busy", "true");
      done = await send(what, card);
      box.removeAttribute("aria-busy");
    }
    if (!done.ok) { if (button.type === "checkbox") button.checked = !button.checked; window.RoadNa.toast(done.error); return; }
    redraw(what, card);
  });
})();
