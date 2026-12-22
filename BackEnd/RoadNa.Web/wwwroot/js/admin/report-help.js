"use strict";

// "Volunteers on this report" for the screens that open a report without loading a new page (review, check work, archive).
// RoadNa.reportHelp(box, reportId) fills the box with the server's list and hides it when nobody was accepted.
window.RoadNa.reportHelp = async (box, reportId) => {
  if (!box) return;
  box.hidden = true;
  box.dataset.report = reportId;
  let html = "";
  try {
    const response = await fetch(`/admin/volunteers/report-help?reportId=${reportId}`, { credentials: "same-origin" });
    if (response.ok) html = (await response.text()).trim();
  } catch { /* the report itself still works without this list */ }
  if (box.dataset.report !== String(reportId)) return; // another report was opened meanwhile
  box.innerHTML = html;
  box.hidden = !html;
};
