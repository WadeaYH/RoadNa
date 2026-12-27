"use strict";

// The mark of several reports in the same place and the list it opens, the same on every map (css/map-groups.css).
// Which reports share a mark is decided in js/map-groups.js. Each map only says where things stand and how it comes closer.
window.RoadNaGroupView = (() => {
  const Rule = window.RoadNaGroups;
  const esc = (s) => String(s ?? "").replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const icon = (id, size) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${id}"/></svg>`;
  const count = (n) => `${n} report${n === 1 ? "" : "s"}`;
  const noCrew = (status) => status === "review" || status === "waiting";

  // "2 late, 1 too long": the same two words as a single pin (js/map-pins.js).
  const hurry = (items) => {
    const long = items.filter((i) => i.late && noCrew(i.status)).length, late = items.filter((i) => i.late).length - long;
    return [late && `${late} late`, long && `${long} too long`].filter(Boolean).join(", ");
  };
  const label = (items) => [count(items.length), hurry(items)].filter(Boolean).join(", ");

  // The ring: one part for each state, in the order of the filters, with a small gap between two parts.
  function ring(items, states) {
    const parts = Rule.parts(items, states), gap = parts.length > 1 ? 3 : 0;
    let from = 0;
    return parts.map(({ state, count: n }) => {
      const share = (n / items.length) * 100, long = Math.max(1.5, share - gap), at = from;
      from += share;
      return `<circle data-state="${esc(state)}" cx="26" cy="26" r="21.5" pathLength="100" stroke-dasharray="${long.toFixed(2)} ${(100 - long).toFixed(2)}" stroke-dashoffset="${(-at - gap / 2).toFixed(2)}"/>`;
    }).join("");
  }
  const face = (items, states) => `<svg class="mgroup__ring" viewBox="0 0 52 52" aria-hidden="true" focusable="false">${ring(items, states)}</svg>`
    + `<span class="mgroup__count" aria-hidden="true">${items.length}</span>${items.some((i) => i.late) ? '<span class="mpin__late" aria-hidden="true">!</span>' : ""}`;

  /**
   * One for each map.
   *   host      the element the list opens in
   *   states    the states in the order of the filters
   *   where(r)  { x, y } of a report in pixels at the zoom the map is at
   *   closest() true when the map cannot come closer
   *   openId()  the id of the report that is open, or null
   *   put(el, id, dx, dy)   stands an element on the place of report `id`, dx and dy pixels beside it; returns { move(id, dx, dy), remove() }
   *   pin(id, shown, dx, dy) shows or hides the report's own pin
   *   row(r)    { pin, title, state, time } for the list, `pin` is markup
   *   pick(r)   opens a report
   *   zoomIn(reports) takes the map to them
   *   near      pixels, when this map needs more room than a flat one
   */
  function create({ host, states, where, closest, openId, put, pin, row, pick, zoomIn, near }) {
    const marks = new Map(), fans = new Map(), pins = new Map();
    let items = new Map(), groups = [];

    // ----- The marks -----
    function draw({ landed = [], zoomed = false } = {}) {
      const plan = Rule.group([...items.values()].map((r) => ({ id: r.id, ...where(r) })), { near, open: openId(), closest: closest() });
      const now = new Map(plan.singles.map((s) => [s.id, s]));
      // Only what is different is touched, so a mark that stays never blinks.
      for (const id of pins.keys()) if (!items.has(id)) { pins.delete(id); pin(id, false, 0, 0); }
      for (const id of items.keys()) {
        const s = now.get(id), look = s ? `${s.dx},${s.dy}` : "";
        if (pins.get(id) === look) continue;
        pins.set(id, look);
        pin(id, Boolean(s), s?.dx ?? 0, s?.dy ?? 0);
      }
      groups = plan.groups.map((g) => ({ ...g, items: g.ids.map((id) => items.get(id)) }));
      keep(marks, groups, (g) => {
        const el = document.createElement("button");
        el.type = "button";
        el.className = "mgroup";
        el.dataset.group = g.key;
        if (zoomed) el.classList.add("is-new");
        el.addEventListener("click", (e) => { e.stopPropagation(); openList(g.key); });
        // A map moves on two presses; two quick presses on a mark are for the mark.
        el.addEventListener("dblclick", (e) => e.stopPropagation());
        return el;
      }, (el, g) => {
        const look = face(g.items, states), words = label(g.items);
        if (el.look !== look) { el.look = look; el.innerHTML = look; el.classList.toggle("is-many", g.items.length > 99); }
        if (el.title !== words) { el.title = words; el.setAttribute("aria-label", words); }
        el.setAttribute("aria-haspopup", "dialog");
        el.setAttribute("aria-expanded", String(list.key === g.key));
        if (g.ids.some((id) => landed.includes(id))) bump(el);
      });
      keep(fans, plan.fans, (f) => {
        const el = document.createElement("span");
        el.className = "mfan";
        el.setAttribute("aria-hidden", "true");
        el.innerHTML = `<svg width="1" height="1" focusable="false">${f.pins.map((p) => `<line x1="0" y1="0" x2="${p.dx}" y2="${p.dy}"/>`).join("")}<circle r="5"/></svg>`;
        return el;
      });
      if (list.key) fill();
    }
    function keep(kept, wanted, make, paint) {
      const keys = new Set(wanted.map((w) => w.key));
      for (const [key, k] of kept) if (!keys.has(key)) { k.spot.remove(); kept.delete(key); }
      for (const w of wanted) {
        const dx = w.dx ?? 0, dy = w.dy ?? 0, place = `${w.at},${dx},${dy},${w.pins?.length ?? 0}`;
        let k = kept.get(w.key);
        if (k && w.pins && k.place !== place) { k.spot.remove(); k = null; }
        if (!k) { const el = make(w); k = { el, place, spot: put(el, w.at, dx, dy) }; kept.set(w.key, k); }
        else if (k.place !== place) { k.place = place; k.spot.move(w.at, dx, dy); }
        paint?.(k.el, w);
      }
    }
    // A new report inside a group: the mark shows it once.
    function bump(el) {
      el.classList.remove("is-new", "is-landing");
      void el.offsetWidth;
      el.classList.add("is-landing");
      setTimeout(() => el.classList.remove("is-landing"), 1100);
    }

    // ----- The list -----
    const box = document.createElement("section"), list = { key: null, ids: [], drawn: "" };
    box.className = "mlist";
    box.hidden = true;
    box.setAttribute("role", "dialog");
    box.setAttribute("aria-label", "Reports in the same place");
    box.innerHTML = `<header class="mlist__head"><div><h2 tabindex="-1"></h2><p></p></div><button class="mlist__close" type="button" aria-label="Close the list">${icon("i-close", 18)}</button></header>`
      + `<ul class="mlist__rows"></ul><footer class="mlist__foot"><button class="btn btn--primary" type="button">${icon("i-plus", 18)}Zoom in</button></footer>`;
    host.append(box);
    const [title, sub, rows, foot, zoomButton] = ["h2", "p", "ul", "footer", "footer button"].map((s) => box.querySelector(s));

    const say = (el, words) => { if (el.textContent !== words) el.textContent = words; };
    // The list follows its mark. When the map moved closer or a filter changed and the mark is gone, it keeps the reports it had.
    function fill() {
      const group = groups.find((g) => g.key === list.key);
      if (group) list.ids = group.ids;
      const shown = list.ids.map((id) => items.get(id)).filter(Boolean);
      if (!shown.length) { closeList(); return; }
      // Late first, then the newest.
      shown.sort((a, b) => Boolean(b.late) - Boolean(a.late) || b.id - a.id);
      const html = shown.map((r) => {
        const { pin: look, title: name, state, time } = row(r);
        return `<li><button class="mlist__row" type="button" data-id="${esc(r.id)}"><span class="mlist__pin" aria-hidden="true">${look}</span><span class="mlist__words"><strong>${esc(name)}</strong><span>${esc(state)}</span></span><span class="mlist__time">${esc(time)}</span></button></li>`;
      }).join("");
      say(title, `${count(shown.length)} in one place`);
      say(sub, hurry(shown));
      sub.hidden = !sub.textContent;
      foot.hidden = closest();
      if (html === list.drawn) return;
      list.drawn = html;
      const focus = rows.contains(document.activeElement) ? document.activeElement.dataset.id : null, top = rows.scrollTop;
      rows.innerHTML = html;
      rows.scrollTop = top;
      if (focus) (rows.querySelector(`[data-id="${CSS.escape(focus)}"]`) ?? title).focus({ preventScroll: true });
    }
    function openList(key) {
      list.key = key; list.drawn = "";
      box.hidden = false;
      host.classList.add("has-group-list");
      marks.forEach((k, name) => k.el.setAttribute("aria-expanded", String(name === key)));
      fill();
      rows.scrollTop = 0;
      title.focus({ preventScroll: true });
    }
    function closeList({ focus = false } = {}) {
      if (box.hidden) return;
      const mark = marks.get(list.key)?.el;
      list.key = null; list.ids = [];
      box.hidden = true;
      host.classList.remove("has-group-list");
      mark?.setAttribute("aria-expanded", "false");
      if (focus) mark?.focus({ preventScroll: true });
    }
    box.querySelector(".mlist__close").addEventListener("click", () => closeList({ focus: true }));
    box.addEventListener("keydown", (e) => { if (e.key === "Escape") { e.stopPropagation(); closeList({ focus: true }); } });
    rows.addEventListener("click", (e) => {
      const r = items.get(Number(e.target.closest("[data-id]")?.dataset.id));
      if (!r) return;
      closeList();
      pick(r);
    });
    zoomButton.addEventListener("click", () => {
      const shown = list.ids.map((id) => items.get(id)).filter(Boolean);
      closeList();
      zoomIn(shown);
    });

    return {
      /** The reports the filters show now. `landed`: ids that are new to this browser. */
      show(reports, options) { items = new Map(reports.map((r) => [r.id, r])); draw(options); },
      /** The zoom or the open report is different; the reports are the same. */
      again: (options) => draw(options),
      closeList,
      /** The ids under marks now, for code that asks whether a report has its own pin. */
      hidden: () => new Set(groups.flatMap((g) => g.ids)),
      land(id) { const g = groups.find((x) => x.ids.includes(id)); if (g) bump(marks.get(g.key).el); return Boolean(g); },
      get groups() { return groups; },
    };
  }

  // ----- The flat maps (Leaflet, js/map.js) -----
  /** `markers`: report id -> its own Leaflet marker. `reports()`: report id -> report. `room()`: what the panels cover. The rest as in `create`. */
  function leaflet({ map, markers, reports, ...rest }) {
    const L = window.L, TOP = 18;
    const spot = (id) => reports().get(id);
    const beside = (id, dx, dy) => { const r = spot(id); return dx || dy ? map.unproject(map.project([r.lat, r.lng]).add([dx, dy])) : [r.lat, r.lng]; };
    const closest = () => map.getZoom() >= TOP;
    const view = create({
      ...rest,
      where: (r) => Rule.pixels(r.lat, r.lng, map.getZoom()),
      closest,
      put(el, id, dx, dy) {
        const marker = L.marker(beside(id, dx, dy), { icon: L.divIcon({ className: "rn-marker rn-marker--group", html: el, iconSize: [0, 0] }), interactive: false, keyboard: false, zIndexOffset: el.classList.contains("mfan") ? -900 : 650 }).addTo(map);
        return { move: (to, x, y) => marker.setLatLng(beside(to, x, y)), remove: () => marker.remove() };
      },
      pin(id, shown, dx, dy) {
        const marker = markers.get(id);
        if (!marker) return;
        if (!shown) { marker.remove(); return; }
        marker.setLatLng(beside(id, dx, dy)).addTo(map);
      },
      zoomIn(list) {
        const room = rest.room?.() ?? { paddingTopLeft: [60, 60], paddingBottomRight: [60, 60] };
        const bounds = L.latLngBounds(list.map((r) => [r.lat, r.lng]));
        // At least two steps closer, so the press always does something.
        const zoom = Math.min(TOP, Math.max(map.getBoundsZoom(bounds, false, L.point(room.paddingTopLeft).add(room.paddingBottomRight)), map.getZoom() + 2));
        window.RoadNaMap.lookAt(map, bounds.getCenter(), zoom, room);
      },
    });
    map.on("zoomend", () => view.again({ zoomed: true }));
    return view;
  }

  return { create, leaflet, label };
})();
