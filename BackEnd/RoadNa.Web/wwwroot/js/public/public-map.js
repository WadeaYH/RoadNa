"use strict";

// The public map. The server filters the reports and draws one page of the list (js/list.js); this file makes a pin for every
// report that matches (#pm-data) and fills the card of the picked one. "Me too" is the same vote as on the report's own page.
(() => {
  const $ = (id) => document.getElementById(id);
  const page = $("main"), box = $("guest-map"), card = $("picked"), panel = document.querySelector(".pm__panel"), meToo = $("me-too");
  const rows = () => [...document.querySelectorAll(".pm__row")];   // the list is replaced by a filter or a page
  const rowOf = (id) => rows().find((row) => row.dataset.id === id);
  const read = () => new Map(Object.entries(JSON.parse($("pm-data").textContent)));
  let reports = read();
  const phone = matchMedia("(max-width: 859.98px)");
  const place = (report) => ({ lat: Number(report.lat), lng: Number(report.lng) });
  let picked = null;

  // ---- the map ----
  const center = (box.dataset.center || "").split(",").map(Number);
  const map = window.RoadNaMap?.create(box, {
    center: center.length === 2 ? center : undefined, zoom: 13, wheel: true,
    label: "Map of the reports. The list has the same reports. Use the arrow keys to move the map, plus and minus to zoom.",
  }) ?? null;
  const pins = new Map();
  // Reports in the same place share one mark (js/map-groups.js). The groups count with numbers, the list and the address with words.
  const byNumber = new Map(), pinByNumber = new Map();
  const statusPin = (r) => `<span class="status-pin"><span class="rn-pin rn-pin--${r.tone}"><svg class="icon ri${r.status === "resolved" ? " is-fixed" : ""}" width="20" height="20" aria-hidden="true" focusable="false"><use href="#${r.icon}"/></svg></span></span>`;
  const together = map && window.RoadNaGroupView.leaflet({
    map, host: page, states: ["submitted", "progress", "resolved"], markers: pinByNumber, reports: () => byNumber,
    openId: () => (picked ? Number(picked) : null),
    row: (r) => ({ pin: statusPin(r), title: r.title, state: r.label, time: r.ago }),
    pick: (r) => pick(String(r.id), { focus: true }),
    room: () => free(),
  });
  const drawPins = () => {
    pins.forEach((pin) => pin?.remove());
    pins.clear(); byNumber.clear(); pinByNumber.clear();
    reports.forEach((report, id) => {
      const pin = window.RoadNaMap?.pin(map, { ...place(report), tone: report.tone, icon: report.icon, label: `${report.label}: ${report.title}`, className: report.status === "resolved" ? "status-pin is-fixed" : "status-pin" });
      pin?.on("click", () => pick(id));
      pins.set(id, pin);
      pinByNumber.set(Number(id), pin);
      byNumber.set(Number(id), { ...report, ...place(report), id: Number(id) });
    });
    together?.show([...byNumber.values()]);
  };
  // The part of the map that no panel covers
  const free = () => {
    if (phone.matches) return { paddingTopLeft: [30, panel.getBoundingClientRect().bottom + 30], paddingBottomRight: [30, picked ? innerHeight - card.getBoundingClientRect().top + 30 : 130] };
    return { paddingTopLeft: [440, 130], paddingBottomRight: [picked ? 430 : 70, 60] };
  };
  const showAll = () => window.RoadNaMap?.fit(map, [...reports.values()].map((r) => [Number(r.lat), Number(r.lng)]), free(), 15);

  // ---- the picked report ----
  const wantText = (n) => (n === 0 ? "No votes yet" : `${n} neighbor${n === 1 ? " wants" : "s want"} this too`);
  function fill(d) {
    const fixed = d.status === "resolved", votes = Number(d.votes);
    $("picked-title").textContent = d.title;
    $("picked-place").textContent = `${d.place}. ${d.when}`;
    card.dataset.status = d.status;
    $("picked-road").setAttribute("aria-label", `Status: ${d.label}`);
    $("picked-votes").textContent = d.me === "mine" ? `This is your report. ${wantText(votes).replace(" too", "")}` : fixed && !votes ? "This one is done" : wantText(votes);
    if ($("picked-more")) { $("picked-more").hidden = !d.more; $("picked-more").href = d.more; }
    if (!meToo) return;
    meToo.hidden = fixed || d.me === "mine" || d.me === "away";
    if (d.me === "guest") { meToo.href = d.login; return; }
    meToo.setAttribute("aria-pressed", String(d.me === "voted"));
    meToo.textContent = d.me === "voted" ? "Voted" : "Me too";
  }
  // The picked report is named in the address, beside the filters and the page.
  const keepPicked = () => {
    const url = new URL(location.href);
    if (picked) url.searchParams.set("report", picked); else url.searchParams.delete("report");
    history.replaceState(history.state, "", url);
  };
  const mark = () => {
    rows().forEach((row) => (row.dataset.id === picked ? row.setAttribute("aria-current", "true") : row.removeAttribute("aria-current")));
    pins.forEach((pin, key) => { pin?.getElement()?.classList.toggle("is-active", key === picked); pin?.setZIndexOffset(key === picked ? 1000 : 0); });
  };
  function pick(id, { move = true, focus = false } = {}) {
    const report = reports.get(String(id ?? ""));
    const before = picked;
    picked = report ? String(id) : null;
    together?.again();
    mark();
    card.hidden = !report;
    keepPicked();
    if (!report) { if (focus) rowOf(before)?.focus(); return; }
    fill(report);
    view("map");
    if (!phone.matches) rowOf(picked)?.scrollIntoView({ block: "nearest" });
    if (move) window.RoadNaMap?.lookAt(map, place(report), Math.max(map?.getZoom() ?? 15, 15), free());
    if (focus) $("picked-title").focus({ preventScroll: true });
  }
  document.addEventListener("click", (event) => {
    const row = event.target.closest(".pm__row");
    if (!row || event.ctrlKey || event.metaKey || event.shiftKey) return;
    event.preventDefault();
    pick(row.dataset.id, { focus: event.detail === 0 || phone.matches });      // a keyboard press or a phone moves on to the card
  });
  $("picked-close").addEventListener("click", () => pick(null, { focus: true }));
  card.addEventListener("keydown", (event) => { if (event.key === "Escape") pick(null, { focus: true }); });

  if (meToo?.matches("button")) meToo.addEventListener("click", async () => {
    const report = reports.get(picked);
    if (!report || meToo.disabled) return;
    const id = picked, on = report.me !== "voted";
    meToo.disabled = true;
    const answer = await window.RoadNa.post(`/resident/report-details/vote/${id}`, { on });
    meToo.disabled = false;
    if (!answer?.ok) return;
    report.me = on ? "voted" : "free";
    report.votes = Number(report.votes) + (on ? 1 : -1);
    if (id === picked) fill(report);
  });

  // ---- a new filter or page: the pins change only when the filter did ----
  document.addEventListener("list:swapped", () => {
    const before = [...reports.keys()].join();
    reports = read();
    const changed = before !== [...reports.keys()].join();
    if (changed) drawPins();
    if (picked && !reports.has(picked)) pick(null); else { mark(); keepPicked(); }
    if (changed && !picked) showAll();
  });

  // ---- phones: the map or the list ----
  new ResizeObserver(() => page.style.setProperty("--panel", `${panel.offsetHeight}px`)).observe(panel);      // the map's credit line stands under it
  const switches = [...document.querySelectorAll("[data-show]")];
  function view(name) {
    page.dataset.view = name;
    switches.forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.show === name)));
  }
  switches.forEach((b) => b.addEventListener("click", () => view(b.dataset.show)));

  // ---- start: ?report=12 picks that report ----
  drawPins();
  window.RoadNaMap?.zoom(map, $("map-zoom"), showAll);
  showAll();
  if (box.dataset.picked && reports.has(box.dataset.picked)) pick(box.dataset.picked);
})();
