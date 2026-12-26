"use strict";

// The staff's job page: the still map, one more hour, and taking the job back from its crew. The messages are in /js/job-talk.js.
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

  const dialog = document.getElementById("crew-dialog");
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
