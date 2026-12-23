"use strict";

// Real map for every 2D map in the preview: Leaflet (shared/vendor/leaflet, BSD-2) with
// OpenStreetMap tiles, locked to Jordan and opening on the signed-in person's city (the page names its centre in
// <meta name="roadna-city-center">; the super admin's is the city they are working in). Tiles need an internet connection.
(() => {
  const L = window.L;
  const JORDAN = [[29.0, 34.8], [33.5, 39.4]];
  // Maps open on this city. Irbid is only the fallback when a page does not say.
  const CITY = (() => {
    const at = document.querySelector('meta[name="roadna-city-center"]')?.content.split(",").map(Number);
    return at?.length === 2 && at.every(Number.isFinite) ? at : [32.5556, 35.85];
  })();
  const TILES = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
  const ATTRIBUTION = '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors';
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  // Radial gradients for the heat layer. Browsers only paint them when they live inside the
  // same SVG as the path, so they are added to the map's own vector layer on first use.
  const HEAT = {
    hot: [["#ff6f64", 0.9], ["#f2a541", 0.5], ["#f2a541", 0]],
    warm: [["#f2a541", 0.8], ["#4fd4cb", 0.36], ["#4fd4cb", 0]],
    mild: [["#4fd4cb", 0.7], ["#4fd4cb", 0.34], ["#4fd4cb", 0]],
  };
  const heatDefs = (key) => {
    const stops = (list) => list.map(([color, opacity], i) => `<stop offset="${[0, 0.5, 1][i]}" stop-color="${color}" stop-opacity="${opacity}"/>`).join("");
    return `<defs class="rn-heat-defs">${Object.entries(HEAT).map(([name, list]) => `<radialGradient id="rn-heat-${key}-${name}">${stops(list)}</radialGradient>`).join("")}</defs>`;
  };

  // On the full window maps the title covers the top of the map, so the note joins the title's row.
  const noteHome = (el) => el.closest(".mapwin")?.querySelector(".mapwin__top") ?? el;
  const showOffline = (el) => {
    el.classList.add("rn-map--offline");
    if (noteHome(el).querySelector(".rn-map__offline")) return;
    const note = document.createElement("p");
    note.className = "rn-map__offline";
    note.setAttribute("role", "status");
    note.textContent = "The street map needs an internet connection. Pins are still shown.";
    noteHome(el).append(note);
  };

  function create(el, opts = {}) {
    if (!L || !el) { el?.classList.add("rn-map--offline"); return null; }
    const still = Boolean(opts.still);
    const map = L.map(el, {
      center: opts.center || CITY,
      zoom: opts.zoom ?? 14,
      minZoom: opts.minZoom ?? 7,
      maxZoom: 18,
      maxBounds: JORDAN,
      maxBoundsViscosity: 1,
      zoomControl: false,
      scrollWheelZoom: opts.wheel ?? false,
      dragging: !still,
      touchZoom: !still,
      doubleClickZoom: !still,
      boxZoom: !still,
      keyboard: !still,
      zoomAnimation: !reduceMotion,
      fadeAnimation: !reduceMotion,
      markerZoomAnimation: !reduceMotion,
    });
    map.attributionControl.setPrefix(false);
    const tiles = L.tileLayer(TILES, { maxZoom: 19, attribution: ATTRIBUTION }).addTo(map);
    let loaded = 0;
    let failed = 0;
    tiles.on("tileload", () => { loaded += 1; el.classList.remove("rn-map--offline"); noteHome(el).querySelector(".rn-map__offline")?.remove(); });
    tiles.on("tileerror", () => { failed += 1; if (!loaded && failed >= 3) showOffline(el); });
    if (still) {
      // A still map is a picture: its attribution link stays visible but out of the tab order.
      el.querySelectorAll(".leaflet-control-attribution a").forEach((link) => { link.tabIndex = -1; });
    } else if (opts.label) {
      el.setAttribute("aria-label", opts.label);
    }
    if ("ResizeObserver" in window) new ResizeObserver(() => map.invalidateSize({ animate: false })).observe(el);
    return map;
  }

  function pin(map, { lat, lng, tone = "teal", icon = "", label = "", size = "md", interactive = true, className = "" }) {
    if (!map) return null;
    const small = size === "sm";
    const glyph = icon ? `<svg class="${icon.startsWith("i-report-") ? "icon ri" : "icon"}" width="15" height="15" aria-hidden="true" focusable="false"><use href="#${icon}"/></svg>` : "";
    const html = small ? `<span class="rn-dot rn-dot--${tone}"></span>` : `<span class="rn-pin rn-pin--${tone}">${glyph}</span>`;
    const marker = L.marker([lat, lng], {
      icon: L.divIcon({ className: `rn-marker ${className}`.trim(), html, iconSize: small ? [18, 18] : [36, 36], iconAnchor: small ? [9, 9] : [18, 18] }),
      interactive,
      keyboard: interactive,
      riseOnHover: interactive,
    }).addTo(map);
    const node = marker.getElement();
    if (node) {
      if (interactive) {
        node.setAttribute("role", "button");
        node.setAttribute("aria-label", label);
        node.title = label;
      } else {
        node.setAttribute("aria-hidden", "true");
      }
    }
    return marker;
  }

  function heat(map, { lat, lng, radius = 400, level = "warm", opacity = 0.8 }) {
    if (!map) return null;
    const key = L.stamp(map);
    const circle = L.circle([lat, lng], { radius, stroke: false, fillColor: `url(#rn-heat-${key}-${level})`, fillOpacity: opacity, className: "rn-heat" });
    circle.on("add", () => {
      const svg = circle.getElement()?.ownerSVGElement;
      if (svg && !svg.querySelector(".rn-heat-defs")) svg.insertAdjacentHTML("afterbegin", heatDefs(key));
    });
    return circle;
  }

  function ring(map, { lat, lng, radius = 260 }) {
    if (!map) return null;
    return L.circle([lat, lng], { radius, color: "var(--accent)", weight: 2, dashArray: "7 6", fill: false, interactive: false, className: "rn-ring" });
  }

  function fit(map, points, padding = 32, maxZoom = 16) {
    if (!map || !points.length) return;
    if (points.length === 1) { map.setView(points[0], maxZoom, { animate: false }); return; }
    // `padding` is a number, or Leaflet's own padding options when panels cover a side of the map.
    map.fitBounds(L.latLngBounds(points), { ...(typeof padding === "number" ? { padding: [padding, padding] } : padding), maxZoom, animate: false });
  }

  // Bring one place to the middle of the part of the map that no panel covers.
  function lookAt(map, at, zoom, pad) {
    if (!map) return;
    const [left, top] = pad?.paddingTopLeft ?? [0, 0], [right, bottom] = pad?.paddingBottomRight ?? [0, 0];
    const target = map.unproject(map.project([at.lat, at.lng], zoom).add([(right - left) / 2, (bottom - top) / 2]), zoom);
    reduceMotion ? map.setView(target, zoom, { animate: false }) : map.flyTo(target, zoom, { duration: 0.6 });
  }

  // The zoom buttons of Views/Shared/_MapZoom.cshtml
  function zoom(map, box, reset) {
    box?.addEventListener("click", (e) => {
      const action = e.target.closest("[data-zoom]")?.dataset.zoom;
      if (action === "in") map?.zoomIn();
      else if (action === "out") map?.zoomOut();
      else if (action) reset();
    });
  }

  // Declarative maps: <div class="rn-map" data-rn-map="still" data-zoom="15">
  //   <span data-pin data-lat=".." data-lng=".." data-tone="amber" data-label=".." data-icon="i-report-road"></span></div>
  function auto() {
    document.querySelectorAll("[data-rn-map]").forEach((el) => {
      const pins = [...el.querySelectorAll("[data-pin]")].map((node) => ({
        lat: Number(node.dataset.lat), lng: Number(node.dataset.lng), tone: node.dataset.tone || "teal", label: node.dataset.label || "", icon: node.dataset.icon || "",
      }));
      el.replaceChildren();
      const still = el.dataset.rnMap === "still";
      const zoom = Number(el.dataset.zoom) || 15;
      const map = create(el, { still, zoom, center: pins[0] ? [pins[0].lat, pins[0].lng] : CITY });
      // A pin with a report icon is the public screens' status pin; without one it is a small dot.
      pins.forEach((p) => pin(map, { ...p, size: p.icon ? "md" : "sm", interactive: !still, className: p.icon ? `status-pin${p.tone === "green" ? " is-fixed" : ""}` : "" }));
      if (pins.length > 1) fit(map, pins.map((p) => [p.lat, p.lng]), 26, zoom);
    });
  }

  window.RoadNaMap = { CITY, JORDAN, create, pin, heat, ring, fit, lookAt, zoom };
  auto();
})();
