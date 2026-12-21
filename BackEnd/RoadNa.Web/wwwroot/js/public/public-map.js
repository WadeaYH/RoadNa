"use strict";

// The cards are the city's real reports, drawn by the server. Each card carries its own place, so the
// pins are made from the cards. Filtering, sorting and the map controls act on those cards.

const cards = [...document.querySelectorAll(".report-card")];
const list = document.querySelector("#reports");
const searchInput = document.querySelector("#report-search");
const categorySelect = document.querySelector("#category-filter");
const pills = [...document.querySelectorAll(".pill")];
const resultCount = document.querySelector("#result-count");
const emptyState = document.querySelector("#empty-state");
const sortButton = document.querySelector("#sort-btn");
const mapNode = document.querySelector("#guest-map");
const guestMap = window.RoadNaMap?.create(mapNode, { zoom: 14, wheel: true, label: "Map of reported issues. Use the arrow keys to pan and plus or minus to zoom." });
const markers = Object.fromEntries(cards.map((card) => [card.dataset.id, window.RoadNaMap?.pin(guestMap, {
  lat: Number(card.dataset.lat), lng: Number(card.dataset.lng), tone: card.dataset.tone, icon: card.dataset.icon, label: card.dataset.label,
})]));
const pinNode = (id) => markers[id]?.getElement();
const allPoints = cards.map((card) => [Number(card.dataset.lat), Number(card.dataset.lng)]);
const resetView = () => { if (allPoints.length) window.RoadNaMap?.fit(guestMap, allPoints, 60, 15); };
resetView();
const city = resultCount.dataset.city;
const noun = (n) => (n === 1 ? "report" : "reports");

const STATUS_LABEL = { submitted: "Received", progress: "In progress", resolved: "Fixed" };
let activeStatus = "all";

// Dismissible guest notice
document.querySelectorAll("[data-dismiss]").forEach((button) => {
  button.addEventListener("click", () => {
    const target = document.querySelector(button.dataset.dismiss);
    if (target) target.hidden = true;
  });
});

// Status / category / search filtering
const applyFilters = () => {
  const query = searchInput.value.trim().toLowerCase();
  const category = categorySelect.value;
  let visible = 0;

  cards.forEach((card) => {
    const text = card.textContent.toLowerCase();
    const show =
      (activeStatus === "all" || card.dataset.status === activeStatus) &&
      (category === "all" || card.dataset.category === category) &&
      (!query || text.includes(query));
    card.closest("li").hidden = !show;
    pinNode(card.dataset.id)?.classList.toggle("is-hidden", !show);
    if (show) visible += 1;
  });

  const filtered = activeStatus !== "all" || category !== "all" || query;
  resultCount.textContent = filtered
    ? `Showing ${visible} ${activeStatus === "all" ? "matching" : STATUS_LABEL[activeStatus].toLowerCase()} ${noun(visible)}`
    : `Showing ${visible} ${noun(visible)} in ${city}`;
  emptyState.hidden = visible !== 0 || cards.length === 0;
};

pills.forEach((pill) => {
  pill.addEventListener("click", () => {
    activeStatus = pill.dataset.status;
    pills.forEach((p) => {
      const on = p === pill;
      p.classList.toggle("is-active", on);
      p.setAttribute("aria-pressed", String(on));
    });
    applyFilters();
  });
});
searchInput.addEventListener("input", applyFilters);
categorySelect.addEventListener("change", applyFilters);

applyFilters();

// Sort between newest (the order the server sends) and most voted
sortButton.addEventListener("click", () => {
  const toVotes = sortButton.dataset.sort === "newest";
  sortButton.dataset.sort = toVotes ? "votes" : "newest";
  sortButton.firstChild.textContent = `Sort: ${toVotes ? "Most voted" : "Newest"} `;
  const key = toVotes ? "votes" : "age";
  const sorted = [...list.children].sort((a, b) => {
    const A = Number(a.querySelector(".report-card").dataset[key]);
    const B = Number(b.querySelector(".report-card").dataset[key]);
    return toVotes ? B - A : A - B;
  });
  sorted.forEach((li) => list.appendChild(li));
});

// Cards <-> map pins
const setActive = (pinId) => {
  Object.keys(markers).forEach((id) => pinNode(id)?.classList.toggle("is-active", id === pinId));
  cards.forEach((card) => card.classList.toggle("is-active", card.dataset.id === pinId));
};
Object.entries(markers).forEach(([id, marker]) => {
  marker?.on("click", () => {
    setActive(id);
    const card = cards.find((c) => c.dataset.id === id);
    if (card) card.scrollIntoView({ block: "nearest", behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth" });
  });
});
cards.forEach((card) => {
  card.addEventListener("mouseenter", () => setActive(card.dataset.id));
  card.addEventListener("focusin", () => setActive(card.dataset.id));
  card.addEventListener("mouseleave", () => setActive(null));
});

// Map zoom controls
document.querySelectorAll("[data-zoom]").forEach((button) => {
  button.addEventListener("click", () => {
    const action = button.dataset.zoom;
    if (action === "in") guestMap?.zoomIn();
    else if (action === "out") guestMap?.zoomOut();
    else resetView();
  });
});

// /public/public-map?report=12 (from the landing page): pick that report and show it.
const picked = mapNode?.dataset.picked;
if (picked && markers[picked]) {
  setActive(picked);
  const card = cards.find((c) => c.dataset.id === picked);
  card?.scrollIntoView({ block: "center" });
  guestMap?.setView([Number(card.dataset.lat), Number(card.dataset.lng)], 16);
}

// /public/public-map?category=Water%20%26%20Drains (from the landing page footer): start with that category.
const wanted = new URLSearchParams(location.search).get("category");
if (wanted && [...categorySelect.options].some((o) => o.value === wanted)) {
  categorySelect.value = wanted;
  applyFilters();
}
