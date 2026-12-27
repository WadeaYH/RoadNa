"use strict";

// The staff's job page: the still map, one more hour, taking the job back from its crew, its costs, and its photos on the home page.
// The messages are in /js/job-talk.js.
(() => {
  const job = document.getElementById("main").dataset.job;
  const spot = document.getElementById("job-map");
  const lat = Number(spot.dataset.lat), lng = Number(spot.dataset.lng);
  const map = window.RoadNaMap?.create(spot, { still: true, zoom: 16, center: [lat, lng] });
  window.RoadNaMap?.pin(map, { lat, lng, tone: "amber", icon: spot.dataset.icon, label: spot.dataset.place, interactive: false });

  document.querySelector("[data-hour]")?.addEventListener("click", async (event) => {
    const until = event.currentTarget.dataset.hour;
    const done = await window.RoadNa.ask({
      title: "Give 1 more hour?", text: `The new deadline is ${until}.`, yes: "Give 1 more hour",
      points: ["The crew sees the new time on the job.", "The resident is not told."],
      work: () => window.RoadNa.post(`/admin/job/more-time/${job}`),
    });
    if (done) window.RoadNa.reload(`The new deadline is ${until}.`);
  });

  const $ = (id) => document.getElementById(id);
  const say = (el, text) => { el.textContent = text ?? ""; el.hidden = !text; };
  const closes = (box) => box.querySelector("[data-close]").addEventListener("click", () => box.close());

  // ---- costs: the form stays open and empty after saving, because one job often has several ----
  const costs = $("costs");
  if (costs) {
    const HIGH = 10000;
    const add = $("cost-form"), open = $("cost-open"), error = $("cost-error"), said = $("cost-said");
    // "1,250" and Arabic digits, only to ask about a very high amount. The server reads the amount itself.
    const jod = (text) => Number(text.replace(/[\u0660-\u0669]/g, (d) => d.charCodeAt(0) - 0x660).replace(/[,\u066C]/g, "").replace("\u066B", "."));
    const post = async (url, data) => {
      const amount = data.cancel === "true" ? 0 : jod(data.amount);
      const send = () => window.RoadNa.post(url, data, { quiet: true });
      if (!(amount >= HIGH)) return send();
      return window.RoadNa.ask({ title: `Is ${amount.toLocaleString("en-US")} JOD right?`, text: "That is a very high amount for one line.", yes: "Yes, save it", work: send });
    };
    const missing = (form) => (!form.kind.value ? ["Choose what the cost is for.", form.kind] : !form.amount.value.trim() ? ["Write the amount.", form.amount] : null);
    // The list comes new from the server, so the total is always the saved one.
    const refresh = async () => {
      try {
        const page = new DOMParser().parseFromString(await (await fetch(location.pathname, { credentials: "same-origin" })).text(), "text/html");
        costs.querySelector("[data-costs]").replaceWith(page.querySelector("[data-costs]"));
      } catch { window.RoadNa.reload(); }
    };
    const show = (on) => { add.hidden = !on; open.hidden = on; open.setAttribute("aria-expanded", String(on)); (on ? add.kind : open).focus(); };
    open.addEventListener("click", () => { said.textContent = ""; show(true); });
    $("cost-close").addEventListener("click", () => { add.reset(); say(error); show(false); });
    add.addEventListener("submit", async (event) => {
      event.preventDefault();
      said.textContent = "";
      const wrong = missing(add);
      say(error, wrong?.[0]);
      if (wrong) { wrong[1].focus(); return; }
      const result = await post(`/admin/job/cost/${job}`, Object.fromEntries(new FormData(add)));
      if (!result) return;                       // "Go back" on the high amount: everything written stays
      if (!result.ok) { say(error, result.error); add.amount.focus(); return; }
      add.reset();
      said.textContent = "Saved. You can add another cost.";
      add.kind.focus();
      refresh();
    });

    // ---- a wrong cost: another line in its place, or cancelled ----
    const box = $("correct-dialog"), form = $("correct-form"), wrongText = $("correct-error"), save = $("correct-save");
    const cancels = () => form.cancel.value === "true";
    const way = () => { $("correct-right").hidden = cancels(); save.textContent = cancels() ? "Cancel this cost" : "Save the right cost"; };
    form.addEventListener("change", way);
    closes(box);
    costs.addEventListener("click", (event) => {
      const button = event.target.closest("[data-correct]");
      if (!button) return;
      form.reset();
      say(wrongText);
      const { correct, kind, amount, note } = button.dataset;
      form.dataset.cost = correct;
      [form.kind.value, form.amount.value, form.note.value] = [kind, amount, note ?? ""];
      $("correct-about").textContent = `${kind[0].toUpperCase()}${kind.slice(1)}, ${Number(amount).toLocaleString("en-US", { minimumFractionDigits: 2 })} JOD.`;
      way();
      box.showModal();
      form.amount.select();
    });
    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      const wrong = (cancels() ? null : missing(form)) ?? (form.reason.value.trim().length < 3 ? ["Write why, in a few words.", form.reason] : null);
      say(wrongText, wrong?.[0]);
      if (wrong) { wrong[1].focus(); return; }
      const result = await post(`/admin/job/correct-cost/${form.dataset.cost}`, Object.fromEntries(new FormData(form)));
      if (!result) return;
      if (!result.ok) { say(wrongText, result.error); refresh(); return; }
      const text = cancels() ? "The cost is cancelled." : "The cost is corrected.";
      box.close();
      await refresh();
      window.RoadNa.toast(text);
      costs.focus({ preventScroll: true });
    });
  }

  // ---- the two photos on the home page ----
  document.querySelector("[data-home-off]")?.addEventListener("click", async () => {
    const done = await window.RoadNa.ask({
      title: "Take the photos off the home page?", text: "They are gone from there at once. The job keeps them.", yes: "Take them off",
      work: () => window.RoadNa.post(`/admin/job/home-photos/${job}`),
    });
    if (done) window.RoadNa.reload("The photos are off the home page.");
  });
  const home = $("home-dialog");
  if (home) {
    closes(home);
    document.querySelector("[data-home-on]")?.addEventListener("click", () => { say($("home-error")); home.showModal(); });
    $("home-form").addEventListener("submit", async (event) => {
      event.preventDefault();
      const result = await window.RoadNa.post(`/admin/job/home-photos/${job}`, Object.fromEntries(new FormData(event.target)), { quiet: true });
      if (result.ok) window.RoadNa.reload("The two photos are on the home page."); else say($("home-error"), result.error);
    });
  }

  const dialog = $("crew-dialog");
  if (!dialog) return;
  const why = document.getElementById("crew-why"), error = document.getElementById("crew-error");
  document.querySelector("[data-change-crew]").addEventListener("click", () => { error.hidden = true; dialog.showModal(); why.focus(); });
  dialog.querySelector("[data-close]").addEventListener("click", () => dialog.close());
  document.getElementById("crew-form").addEventListener("submit", async (event) => {
    event.preventDefault();
    error.hidden = true;
    const result = await window.RoadNa.post(`/admin/job/take-back/${job}`, { reason: why.value.trim() }, { quiet: true });
    if (result.ok) { window.RoadNa.reload("The job went back to the reviewer."); return; }
    error.textContent = result.error;
    error.hidden = false;
  });
})();
