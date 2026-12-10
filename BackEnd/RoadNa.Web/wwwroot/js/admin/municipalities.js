"use strict";

// Municipalities (super admin). The cards are drawn by the server; this script only puts a pin for each city on the map
// (the pins come from #pins-data) and brings a card into view when its pin is picked.
const M = window.RoadNaMap;
const pins = JSON.parse(document.getElementById("pins-data").textContent);
const map = M?.create(document.getElementById("plat-map"), { zoom: 7, minZoom: 6, center: [31.3, 36.0], wheel: true, label: "Map of the municipalities on RoadNa" });
if (map && pins.length) {
  pins.forEach((m) => {
    const marker = M.pin(map, { lat: m.lat, lng: m.lng, tone: m.live ? "teal" : "slate", label: `${m.name}${m.live ? "" : ", setting up"}` });
    marker?.on("click", () => {
      const card = document.getElementById(`m-${m.id}`);
      card.scrollIntoView({ behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "center" });
      card.classList.remove("is-flash");
      void card.offsetWidth;
      card.classList.add("is-flash");
    });
  });
  const all = pins.map((m) => [m.lat, m.lng]);
  M.fit(map, all, 30, 9);
  window.setTimeout(() => { map.invalidateSize({ animate: false }); M.fit(map, all, 30, 9); }, 300);
}
