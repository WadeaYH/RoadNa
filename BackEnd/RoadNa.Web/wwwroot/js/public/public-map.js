"use strict";

// The public map. The server draws one row for each real report; this file makes the pins from the rows, filters and sorts them,
// and fills the card of the picked report. "Me too" is the same vote as on the report's own page.
(() => {
  const $ = (id) => document.getElementById(id);
  const page = $("main"), box = $("guest-map"), list = $("reports"), card = $("picked"), panel = document.querySelector(".pm__panel"), count = $("result-count");
  const search = $("report-search"), category = $("category-filter"), sort = $("sort"), meToo = $("me-too");
  const rows = [...list.querySelectorAll(".pm__row")];
  const byId = new Map(rows.map((row) => [row.dataset.id, row]));
  const phone = matchMedia("(max-width: 859.98px)");
  const place = (row) => ({ lat: Number(row.dataset.lat), lng: Number(row.dataset.lng) });
  const COLOR = { submitted: "teal", progress: "amber", resolved: "green" };
  let status = "all", picked = null;

  // ---- the map ----
  const center = (box.dataset.center || "").split(",").map(Number);
  const map = window.RoadNaMap?.create(box, {
    center: center.length === 2 ? center : undefined, zoom: 13, wheel: true,
    label: "Map of the reports. The list has the same reports. Use the arrow keys to move the map, plus and minus to zoom.",
  }) ?? null;
  const pins = new Map(rows.map((row) => {
    const pin = window.RoadNaMap?.pin(map, { ...place(row), tone: COLOR[row.dataset.status], icon: row.dataset.icon, label: `${row.dataset.label}: ${row.dataset.title}`, className: "pm-pin" });
    pin?.on("click", () => pick(row.dataset.id));
    return [row.dataset.id, pin];
  }));
  // The part of the map that no panel covers
  const free = () => {
    if (phone.matches) return { paddingTopLeft: [30, panel.getBoundingClientRect().bottom + 30], paddingBottomRight: [30, picked ? innerHeight - card.getBoundingClientRect().top + 30 : 130] };
    return { paddingTopLeft: [440, 130], paddingBottomRight: [picked ? 430 : 70, 60] };
  };
  const shown = () => rows.filter((row) => !row.parentElement.hidden);
  const showAll = () => window.RoadNaMap?.fit(map, shown().map((row) => { const p = place(row); return [p.lat, p.lng]; }), free(), 15);

  // ---- the picked report ----
  const wantText = (n) => (n === 0 ? "No votes yet" : `${n} neighbor${n === 1 ? " wants" : "s want"} this too`);
  function fill(row) {
    const d = row.dataset, fixed = d.status === "resolved", votes = Number(d.votes);
    $("picked-title").textContent = d.title;
    $("picked-place").textContent = `${d.place}. ${d.when}`;
    card.dataset.status = d.status;
    $("picked-road").setAttribute("aria-label", `Status: ${d.label}`);
    $("picked-votes").textContent = d.me === "mine" ? `This is your report. ${wantText(votes).replace(" too", "")}` : fixed && !votes ? "This one is done" : wantText(votes);
    if ($("picked-more")) $("picked-more").href = d.more;
    if (!meToo) return;
    meToo.hidden = fixed || d.me === "mine";
    if (d.me === "guest") { meToo.href = d.login; return; }
    meToo.setAttribute("aria-pressed", String(d.me === "voted"));
    meToo.textContent = d.me === "voted" ? "Voted" : "Me too";
  }
  function pick(id, { move = true, focus = false } = {}) {
    const row = byId.get(String(id ?? "")) ?? null;
    const before = picked;
    picked = row?.dataset.id ?? null;
    rows.forEach((r) => (r === row ? r.setAttribute("aria-current", "true") : r.removeAttribute("aria-current")));
    pins.forEach((pin, key) => { pin?.getElement()?.classList.toggle("is-active", key === picked); pin?.setZIndexOffset(key === picked ? 1000 : 0); });
    card.hidden = !row;
    history.replaceState(null, "", picked ? `?report=${picked}` : location.pathname);
    if (!row) { if (focus) byId.get(before)?.focus(); return; }
    fill(row);
    view("map");
    if (!phone.matches) row.scrollIntoView({ block: "nearest" });
    if (move) window.RoadNaMap?.lookAt(map, place(row), Math.max(map?.getZoom() ?? 15, 15), free());
    if (focus) $("picked-title").focus({ preventScroll: true });
  }
  list.addEventListener("click", (event) => {
    const row = event.target.closest(".pm__row");
    if (!row || event.ctrlKey || event.metaKey || event.shiftKey) return;
    event.preventDefault();
    pick(row.dataset.id, { focus: event.detail === 0 || phone.matches });      // a keyboard press or a phone moves on to the card
  });
  $("picked-close").addEventListener("click", () => pick(null, { focus: true }));
  card.addEventListener("keydown", (event) => { if (event.key === "Escape") pick(null, { focus: true }); });

  if (meToo?.matches("button")) meToo.addEventListener("click", async () => {
    const row = byId.get(picked);
    if (!row || meToo.disabled) return;
    const on = row.dataset.me !== "voted";
    meToo.disabled = true;
    const answer = await window.RoadNa.post(`/resident/report-details/vote/${picked}`, { on });
    meToo.disabled = false;
    if (!answer?.ok) return;
    row.dataset.me = on ? "voted" : "free";
    row.dataset.votes = Number(row.dataset.votes) + (on ? 1 : -1);
    if (row.dataset.id === picked) fill(row);
  });

  // ---- filters and order ----
  function apply() {
    const words = search.value.trim().toLowerCase().split(/\s+/).filter(Boolean);
    rows.forEach((row) => {
      const text = `${row.textContent} ${row.dataset.category} ${row.dataset.label}`.toLowerCase();
      const show = (status === "all" || row.dataset.status === status) && (category.value === "all" || row.dataset.category === category.value) && words.every((w) => text.includes(w));
      row.parentElement.hidden = !show;
      pins.get(row.dataset.id)?.getElement()?.classList.toggle("is-hidden", !show);
    });
    const n = shown().length, fixed = status === "resolved" && n > 0 ? ` ${count.dataset.fixed}` : "";
    count.textContent = rows.length ? `${n} ${n === 1 ? "report" : "reports"}.${fixed}` : "";
    $("empty-state").hidden = n > 0;
    if (picked && byId.get(picked).parentElement.hidden) pick(null);
  }
  const tabs = [...document.querySelectorAll("[data-status][aria-pressed]")];
  tabs.forEach((tab) => tab.addEventListener("click", () => {
    status = tab.dataset.status;
    tabs.forEach((t) => t.setAttribute("aria-pressed", String(t === tab)));
    apply();
  }));
  search.addEventListener("input", apply);
  category.addEventListener("change", apply);
  sort.addEventListener("change", () => {
    const order = sort.value === "votes" ? [...rows].sort((a, b) => b.dataset.votes - a.dataset.votes) : rows;      // the server sends the newest first
    order.forEach((row) => list.append(row.parentElement));
    list.scrollTop = 0;
  });

  // ---- phones: the map or the list ----
  new ResizeObserver(() => page.style.setProperty("--panel", `${panel.offsetHeight}px`)).observe(panel);      // the map's credit line stands under it
  const switches = [...document.querySelectorAll("[data-show]")];
  function view(name) {
    page.dataset.view = name;
    switches.forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.show === name)));
  }
  switches.forEach((b) => b.addEventListener("click", () => view(b.dataset.show)));

  // ---- start: ?report=12 picks that report, ?category=Roads starts with that kind ----
  const kind = new URLSearchParams(location.search).get("category");
  if (kind && [...category.options].some((o) => o.value === kind)) category.value = kind;
  apply();
  window.RoadNaMap?.zoom(map, $("map-zoom"), showAll);
  showAll();
  if (box.dataset.picked && byId.has(box.dataset.picked)) pick(box.dataset.picked);
})();
