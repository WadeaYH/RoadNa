"use strict";

// The archive. The server draws one page of cards (js/list.js changes pages and filters); this script draws a small map
// on the cards without a photo when they come into view, and opens one report with its history from /admin/archive/history.
const $ = (id) => document.getElementById(id);

// ----- Where it was, for reports without a photo -----
const seen = new IntersectionObserver((entries) => entries.forEach(({ target, isIntersecting }) => {
  if (!isIntersecting) return;
  seen.unobserve(target);
  const lat = Number(target.dataset.lat), lng = Number(target.dataset.lng);
  const map = window.RoadNaMap?.create(target, { still: true, zoom: 15, center: [lat, lng] });
  if (map) window.RoadNaMap.pin(map, { lat, lng, tone: target.dataset.tone, size: "sm", interactive: false });
}), { rootMargin: "200px" });
const watch = () => { seen.disconnect(); document.querySelectorAll(".arch-card__map").forEach((el) => seen.observe(el)); };
watch();
document.addEventListener("list:swapped", watch);

// ----- One report -----
const dialog = $("detail");
const node = (tag, text) => Object.assign(document.createElement(tag), { textContent: text });
const photo = (id, url) => { const img = $(id); img.closest("figure").hidden = !url; if (url) img.src = url; else img.removeAttribute("src"); };

async function show(card) {
  const d = card.dataset;
  $("detail-title").textContent = card.querySelector(".arch-card__open").textContent;
  $("detail-sub").textContent = [d.ref, d.area, d.category].filter(Boolean).join(", ");
  $("detail-pics").hidden = !d.before && !d.after;
  photo("detail-before", d.before);
  photo("detail-after", d.after);
  const facts = [["Outcome", d.label], ["Closed by", d.outcome === "fixed" ? d.closer : ""], ["Department", d.dept], ["Closed", d.finished], ["Open for", d.open], ["Resident rating", d.rating]];
  $("detail-facts").replaceChildren(...facts.filter(([, v]) => v).map(([k, v]) => { const row = node("div", ""); row.append(node("dt", k), node("dd", v)); return row; }));
  const history = $("detail-history");
  history.classList.toggle("is-rejected", d.outcome !== "fixed");
  history.replaceChildren(node("li", "Loading the history"));
  window.RoadNa.reportHelp($("d-help"), d.id);
  dialog.dataset.id = d.id;
  dialog.showModal();
  dialog.scrollTop = 0;
  let lines = null;
  try {
    const response = await fetch(`/admin/archive/history?id=${d.id}`, { credentials: "same-origin" });
    if (response.ok) lines = await response.json();
  } catch { /* said below */ }
  if (dialog.dataset.id !== d.id) return; // another report was opened meanwhile
  if (!lines?.length) { history.replaceChildren(node("li", lines ? "No history was saved for this report." : "We could not load the history. Close this window and try again.")); return; }
  history.replaceChildren(...lines.map((l) => { const li = node("li", l.what); li.append(node("small", [l.who, l.at].filter(Boolean).join(", "))); return li; }));
}
document.addEventListener("click", (e) => { if (e.target.closest(".arch-card__open")) show(e.target.closest(".arch-card")); });
$("detail-close").addEventListener("click", () => dialog.close());
dialog.addEventListener("click", (e) => { if (e.target === dialog) dialog.close(); });
