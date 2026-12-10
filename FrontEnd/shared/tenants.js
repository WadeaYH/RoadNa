"use strict";

// Municipalities on the RoadNa platform, and which one the super admin is acting as.
// Greater Irbid holds the full sample data. Acting as another municipality turns every staff screen
// into that city's own: its places and people replace Irbid's (text and rows drawn later too), its
// report numbers carry its code, map points move to its streets, and money and counts use its scale.
// The choice lives in this tab only (window.name, next to the preview role); nothing is stored or sent.
// ASP.NET will scope every query to the chosen municipality on the server.
(() => {
  const KEY = "roadna-muni:";
  // The Irbid places the sample data uses. Each municipality maps them, in this order, to its own: [name, lat, lng].
  const PLACES = ["Bayt Ras", "Downtown", "Al-Hashemi St", "Al-Nuzha", "Al-Andalus", "Al-Manara", "University St", "Irbid Camp", "Emaar Irbid Park", "King Abdullah II Park", "Yarmouk University"];
  const IRBID_AT = [[32.571, 35.843], [32.5565, 35.851], [32.557, 35.85], [32.54, 35.853], [32.549, 35.871], [32.552, 35.844], [32.5392, 35.852], [32.5585, 35.8478], [32.5511, 35.8604], [32.545, 35.856], [32.536, 35.855]];
  const LIST = [
    { id: "irbid", name: "Greater Irbid Municipality", short: "Irbid", ar: "بلدية إربد الكبرى", code: "IR", status: "live", joined: "Mar 2026",
      center: [32.5556, 35.85], staff: 41, crews: 12, reports: 412, sla: 91.4 },
    { id: "amman", name: "Greater Amman Municipality", short: "Amman", ar: "أمانة عمّان الكبرى", code: "AM", status: "live", joined: "Jun 2026",
      center: [31.9539, 35.9106], seed: 3, plate: "10", staff: 186, crews: 54, reports: 1870, sla: 87.2, scale: 4.6, tweak: [1.0, 1.08, 0.94, 1.12, 0.9],
      kpi: { open: "486", openDelta: "+31 since yesterday", response: "52.8 h", responseDelta: "3.1 h faster than last month", slaDelta: "-0.8 pts · target 90%", rating: "4.0 / 5", ratings: "5,912 ratings" },
      places: [["Tla' Al-Ali", 31.998, 35.871], ["Al-Balad", 31.9516, 35.9349], ["King Faisal St", 31.953, 35.933], ["Shmeisani", 31.9725, 35.901], ["Marka", 31.985, 35.988], ["Jabal Al-Hussein", 31.969, 35.92], ["Queen Rania St", 32.005, 35.879], ["Al-Wehdat", 31.934, 35.933], ["Al-Hussein Public Parks", 31.985, 35.837], ["Abdoun Park", 31.948, 35.881], ["University of Jordan", 32.013, 35.872]] },
    { id: "zarqa", name: "Greater Zarqa Municipality", short: "Zarqa", ar: "بلدية الزرقاء الكبرى", code: "ZA", status: "live", joined: "Jul 2026",
      center: [32.0728, 36.088], seed: 7, plate: "50", staff: 74, crews: 21, reports: 690, sla: 88.9, scale: 1.7, tweak: [1.06, 0.92, 1.02, 0.95, 1.1],
      kpi: { open: "203", openDelta: "+14 since yesterday", response: "47.5 h", responseDelta: "2.4 h faster than last month", slaDelta: "+0.6 pts · target 90%", rating: "4.1 / 5", ratings: "2,047 ratings" },
      places: [["Al-Zawahra", 32.072, 36.07], ["Downtown Zarqa", 32.0629, 36.0937], ["King Talal St", 32.066, 36.089], ["New Zarqa", 32.0841, 36.0974], ["Awajan", 32.05, 36.085], ["Al-Ghweiriyeh", 32.075, 36.105], ["King Abdullah II St", 32.08, 36.09], ["Zarqa Camp", 32.056, 36.096], ["Prince Hamzah Park", 32.087, 36.102], ["Al-Hashemiya Park", 32.07, 36.1], ["Hashemite University", 32.103, 36.181]] },
    { id: "aqaba", name: "Aqaba (ASEZA)", short: "Aqaba", ar: "سلطة منطقة العقبة الاقتصادية", code: "AQ", status: "live", joined: "Aug 2026",
      center: [29.532, 35.0063], seed: 11, plate: "70", staff: 38, crews: 9, reports: 214, sla: 94.6, scale: 0.62, tweak: [0.9, 1.0, 0.96, 0.88, 1.15],
      kpi: { open: "61", openDelta: "+3 since yesterday", response: "29.4 h", responseDelta: "4.0 h faster than last month", slaDelta: "+1.9 pts · target 90%", rating: "4.5 / 5", ratings: "836 ratings" },
      places: [["Al-Mahdood", 29.552, 35.016], ["Downtown Aqaba", 29.5267, 35.0016], ["King Hussein St", 29.53, 35.008], ["Al-Rimal", 29.538, 35.005], ["Al-Sha'bi", 29.545, 35.01], ["Al-Khazan", 29.541, 35.0], ["Al-Hammamat St", 29.535, 35.003], ["Third district", 29.549, 35.004], ["Flagpole Park", 29.5205, 35.0005], ["Corniche Park", 29.524, 34.999], ["Aqaba University of Technology", 29.56, 35.035]] },
    { id: "salt", name: "Greater Salt Municipality", short: "Salt", ar: "بلدية السلط الكبرى", code: "SA", status: "live", joined: "Sep 2026",
      center: [32.0392, 35.7272], seed: 13, plate: "30", staff: 29, crews: 8, reports: 168, sla: 90.3, scale: 0.41, tweak: [1.1, 0.95, 0.9, 1.05, 0.92],
      kpi: { open: "47", openDelta: "+2 since yesterday", response: "38.1 h", responseDelta: "1.2 h faster than last month", slaDelta: "+0.4 pts · target 90%", rating: "4.2 / 5", ratings: "512 ratings" },
      places: [["Al-Jad'a", 32.045, 35.735], ["Old Salt", 32.039, 35.7275], ["Hammam St", 32.0386, 35.728], ["Al-Salalem", 32.035, 35.72], ["Wadi Al-Akrad", 32.042, 35.718], ["Al-Maydan", 32.04, 35.73], ["Balqa University Rd", 32.03, 35.732], ["Al-Khader", 32.033, 35.724], ["Salt Heritage Garden", 32.0395, 35.7265], ["Al-Qala'a Park", 32.041, 35.7255], ["Al-Balqa Applied University", 32.0258, 35.7329]] },
    { id: "madaba", name: "Greater Madaba Municipality", short: "Madaba", ar: "بلدية مادبا الكبرى", code: "MA", status: "live", joined: "Oct 2026",
      center: [31.7167, 35.7939], seed: 17, plate: "40", staff: 26, crews: 7, reports: 151, sla: 92.1, scale: 0.38, tweak: [0.95, 1.12, 1.0, 0.9, 1.0],
      kpi: { open: "39", openDelta: "+1 since yesterday", response: "35.6 h", responseDelta: "2.0 h faster than last month", slaDelta: "+1.1 pts · target 90%", rating: "4.4 / 5", ratings: "468 ratings" },
      places: [["Al-Faisaliyah", 31.73, 35.8], ["Old Madaba", 31.718, 35.7942], ["King Talal St", 31.716, 35.796], ["Hanina", 31.705, 35.79], ["Jarina", 31.74, 35.78], ["Prince Hassan district", 31.714, 35.7915], ["Palestine St", 31.72, 35.79], ["Madaba Camp", 31.71, 35.802], ["Archaeological Park", 31.7175, 35.7935], ["Visitor Centre Garden", 31.717, 35.7925], ["American University of Madaba", 31.68, 35.77]] },
    { id: "jerash", name: "Greater Jerash Municipality", short: "Jerash", ar: "بلدية جرش الكبرى", code: "JE", status: "setup", joined: "Nov 2026",
      center: [32.2747, 35.8961], staff: 6, crews: 0, reports: 0, sla: null, setupNote: "Accounts and departments are being created. It goes live when its first crews are added." },
    { id: "ajloun", name: "Greater Ajloun Municipality", short: "Ajloun", ar: "بلدية عجلون الكبرى", code: "AJ", status: "setup", joined: "Nov 2026",
      center: [32.3326, 35.7517], staff: 0, crews: 0, reports: 0, sla: null, setupNote: "The city is signed up. Its accounts, departments and crews are not created yet." },
    { id: "mafraq", name: "Greater Mafraq Municipality", short: "Mafraq", ar: "بلدية المفرق الكبرى", code: "MF", status: "setup", joined: "Nov 2026",
      center: [32.3434, 36.208], staff: 0, crews: 0, reports: 0, sla: null, setupNote: "The city is signed up. Its accounts, departments and crews are not created yet." },
    { id: "karak", name: "Greater Karak Municipality", short: "Karak", ar: "بلدية الكرك الكبرى", code: "KA", status: "setup", joined: "Nov 2026",
      center: [31.1853, 35.7048], staff: 0, crews: 0, reports: 0, sla: null, setupNote: "The city is signed up. Its accounts, departments and crews are not created yet." },
    { id: "tafilah", name: "Greater Tafilah Municipality", short: "Tafilah", ar: "بلدية الطفيلة الكبرى", code: "TF", status: "setup", joined: "Nov 2026",
      center: [30.8375, 35.6044], staff: 0, crews: 0, reports: 0, sla: null, setupNote: "The city is signed up. Its accounts, departments and crews are not created yet." },
    { id: "maan", name: "Greater Ma’an Municipality", short: "Ma’an", ar: "بلدية معان الكبرى", code: "MN", status: "setup", joined: "Nov 2026",
      center: [30.1962, 35.736], staff: 0, crews: 0, reports: 0, sla: null, setupNote: "The city is signed up. Its accounts, departments and crews are not created yet." },
  ];
  const byId = new Map(LIST.map((m) => [m.id, m]));
  const DEFAULT = "irbid";

  // window.name holds "roadna-role:admin;roadna-muni:zarqa"; only the super admin acts as a municipality
  const role = () => { const m = (window.name || "").match(/(?:^|;)roadna-role:([a-z_]+)/); return m ? m[1] : null; };
  const stored = () => { const m = (window.name || "").match(/(?:^|;)roadna-muni:([a-z]+)/); return m && byId.get(m[1])?.status === "live" ? m[1] : DEFAULT; };
  const isAdmin = () => role() === "admin";
  const current = () => byId.get(isAdmin() ? stored() : DEFAULT);
  const set = (id) => {
    const parts = (window.name || "").split(";").filter((p) => p && !p.startsWith(KEY));
    if (id && id !== DEFAULT) parts.push(KEY + id);
    window.name = parts.join(";");
  };
  const acting = () => isAdmin() && current().id !== DEFAULT;
  const screen = () => { const href = location.href; const p = new URL(href, location.href).pathname.split("/").filter(Boolean); if (p.length && p[p.length - 1].endsWith(".html")) return p.length >= 3 ? p.slice(-3, -1).join("/") : ""; return p.length >= 2 ? p.slice(-2).join("/") : ""; };

  // ---- Each municipality's people: Irbid's sample staff and residents, mapped to names of its own ----
  // [Irbid name, f for a woman]. Short forms ("Lina A.") are residents shown by first name and initial.
  const PEOPLE = [["Sami Al-Zoubi"], ["Hala Bani Yaseen", "f"], ["Yazan Al-Rifai"], ["Rana Al-Khatib", "f"], ["Hiba Al-Masri", "f"], ["Sami Al-Omari"], ["Laila Haddad", "f"],
    ["Omar Haddad"], ["Khaled Al-Momani"], ["Yousef Bani Hani"], ["Ahmad Al-Zoubi"], ["Mahmoud Obeidat"], ["Bilal Shdeifat"], ["Fadi Al-Rousan"], ["Samer Tawalbeh"], ["Anas Gharaibeh"],
    ["Hasan Al-Momani"], ["Ziad Bataineh"], ["Tareq Al-Qudah"], ["Nour Al-Shboul", "f"], ["Ali Freihat"], ["Majed Al-Smadi"], ["Mohammad Al-Khasawneh"], ["Omar Jaradat"], ["Rami Al-Azzam"],
    ["Tareq Obeidat"], ["Lina Obeidat", "f"], ["Noor Haddad", "f"], ["Ibrahim Saleh"],
    ["Lina A.", "f"], ["Khaled O."], ["Karim S."], ["Huda K.", "f"], ["Hala B.", "f"], ["Fadi M."], ["Dana M.", "f"], ["Omar T."], ["Yousef R."], ["Noor A.", "f"]];
  const FIRST_M = ["Ahmad", "Mohammad", "Omar", "Khaled", "Yousef", "Ali", "Hasan", "Mahmoud", "Bilal", "Fadi", "Samer", "Anas", "Ziad", "Tareq", "Majed", "Rami", "Hamza", "Ibrahim", "Saleh", "Mazen", "Waleed", "Firas", "Laith", "Qais"];
  const FIRST_F = ["Rana", "Hiba", "Laila", "Hala", "Noor", "Rasha", "Maha", "Sawsan", "Lubna", "Ruba", "Aseel", "Dima"];
  const FAMILY = ["Al-Rawashdeh", "Al-Majali", "Al-Tarawneh", "Al-Kasasbeh", "Abu Hammour", "Al-Hiyari", "Al-Fayez", "Al-Adwan", "Al-Shawabkeh", "Al-Hmoud", "Al-Nsour", "Al-Qaisi", "Bani Ata", "Al-Dmour", "Al-Sarayreh", "Al-Halasa", "Al-Btoush", "Hijazi", "Nasser", "Al-Khalayleh", "Al-Zyoud", "Al-Hadid", "Al-Saket", "Al-Smairat"];
  const peopleOf = (t) => {
    const used = new Set(PEOPLE.map(([n]) => n));
    let n = t.seed * 5;
    return PEOPLE.map(([irbid, g]) => {
      const pool = g === "f" ? FIRST_F : FIRST_M;
      for (;;) {
        n += 1;
        const first = pool[(n * 7) % pool.length];
        const family = FAMILY[(n * 11 + t.seed) % FAMILY.length];
        const name = irbid.endsWith(".") ? `${first} ${family.replace(/^(Al-|Abu |Bani )/, "")[0]}.` : `${first} ${family}`;
        if (!used.has(name)) { used.add(name); return [irbid, name]; }
      }
    });
  };

  // ---- One dictionary per municipality: Irbid text in, the municipality's text out ----
  const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const reEsc = (s) => s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
  const cache = new Map();
  function dictionary(t) {
    if (cache.has(t.id)) return cache.get(t.id);
    const map = new Map();
    PLACES.forEach((key, i) => map.set(key, t.places[i][0]));
    map.set("Emaar Park", t.places[8][0]);
    map.set("Al-Hashemi", t.places[2][0].replace(/ St$/, ""));
    map.set("east Irbid", `east ${t.short}`);
    map.set("Greater Irbid Municipality", t.name);
    map.set("Greater Irbid", t.name.replace(/ Municipality$/, ""));
    map.set("Irbid", t.short);
    peopleOf(t).forEach(([irbid, name]) => map.set(irbid, name));
    // The municipality's own words map to themselves, so text that was already changed stays as it is
    [...map.values()].forEach((v) => { if (!map.has(v)) map.set(v, v); });
    const keys = [...map.keys()].sort((a, b) => b.length - a.length).map(reEsc);
    const re = new RegExp(`(?<![\\w-])(?:${keys.join("|")})(?![\\w])`, "g");
    const ids = /\b(RN|WO|CF|FR)-(?=\d)/g;
    const tr = (text) => text.replace(re, (m) => map.get(m)).replace(ids, (m, p) => (p === "RN" ? `${t.code}-` : `${p}-${t.code}-`));
    const out = { map, tr };
    cache.set(t.id, out);
    return out;
  }
  const translate = (text) => (acting() ? dictionary(current()).tr(text) : text);
  const managerOf = (t) => (t.id === DEFAULT ? "Eng. Sami Al-Zoubi" : t.seed ? `Eng. ${dictionary(t).map.get("Sami Al-Zoubi")}` : "Not assigned yet");

  // A point near Irbid moves to the same spot beside the matching place in the acting municipality
  function shift([lat, lng]) {
    const t = current();
    if (!acting() || Math.abs(lat - 32.5556) > 0.2 || Math.abs(lng - 35.85) > 0.2) return [lat, lng];
    let best = 0, gap = Infinity;
    IRBID_AT.forEach(([a, b], i) => { const d = (a - lat) ** 2 + (b - lng) ** 2; if (d < gap) { gap = d; best = i; } });
    return [t.places[best][1] + (lat - IRBID_AT[best][0]) * 0.6, t.places[best][2] + (lng - IRBID_AT[best][1]) * 0.6];
  }

  // ---- Data files hand in their Irbid arrays and get the acting municipality's back (null for Irbid) ----
  const ops = (base) => {
    if (!acting()) return null;
    const t = current();
    const move = (o) => { const [lat, lng] = shift([o.lat, o.lng]); return { ...o, lat, lng }; };
    return {
      DEPOT: shift(base.DEPOT),
      REPORTS: base.REPORTS.map(move),
      HOTSPOTS: base.HOTSPOTS.map(move),
      TEAMS: base.TEAMS.map((team, k) => ({ ...team, plate: `${t.plate}-${String(((t.seed * 7919 + k * 4091) % 90000) + 10000)}` })),
    };
  };
  const finance = (base) => {
    if (!acting()) return null;
    const t = current();
    const total0 = base.DEPARTMENTS.reduce((n, d) => n + d.spent, 0);
    const DEPARTMENTS = base.DEPARTMENTS.map((d, i) => ({ ...d, budget: Math.round((d.budget * t.scale) / 1000) * 1000, spent: Math.round((d.spent * t.scale * t.tweak[i]) / 10) * 10, fixed: Math.max(4, Math.round(d.fixed * t.scale)) }));
    const total = DEPARTMENTS.reduce((n, d) => n + d.spent, 0);
    const MONTHLY = base.MONTHLY.map((m) => Math.round((m * total) / total0 / 10) * 10);
    MONTHLY[MONTHLY.length - 1] += total - MONTHLY.reduce((n, m) => n + m, 0); // the months add up to the spending
    const k = Math.sqrt(t.scale);
    const REPAIRS = base.REPAIRS.map((r) => ({ ...r, cost: Math.round((r.cost * k) / 5) * 5 })).sort((a, b) => b.cost - a.cost);
    return { DEPARTMENTS, MONTHLY, REPAIRS };
  };

  // ---- The page itself: text and labels are rewritten as they appear, including rows drawn by scripts later ----
  const SKIP = ".muni, .muni-bar, .muni-veil, .role-pill, script, style, [data-no-localize]";
  const ATTRS = new Set(["aria-label", "title", "alt", "placeholder"]);
  const wants = (name, value) => ATTRS.has(name) || (name.startsWith("data-") && /\s/.test(value));
  function localizeNode(node) {
    if (node.nodeType === 3) {
      if (node.parentElement?.closest(SKIP)) return;
      const next = translate(node.data);
      if (next !== node.data) node.data = next;
      return;
    }
    if (node.nodeType !== 1 || node.closest(SKIP)) return;
    const walker = document.createTreeWalker(node, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT);
    for (let n = node; n; n = walker.nextNode()) {
      if (n.nodeType === 3) { if (!n.parentElement?.closest(SKIP)) { const next = translate(n.data); if (next !== n.data) n.data = next; } continue; }
      if (n.closest(SKIP)) continue;
      for (const a of [...n.attributes]) if (wants(a.name, a.value)) { const next = translate(a.value); if (next !== a.value) n.setAttribute(a.name, next); }
    }
  }
  let observer = null;
  if (acting() && screen() !== "admin/municipalities") {
    observer = new MutationObserver((records) => records.forEach((r) => {
      if (r.type === "childList") r.addedNodes.forEach(localizeNode);
      else if (r.type === "characterData") localizeNode(r.target);
      else if (r.type === "attributes" && wants(r.attributeName, r.target.getAttribute(r.attributeName) || "") && !r.target.closest(SKIP)) {
        const v = r.target.getAttribute(r.attributeName); const next = translate(v); if (next !== v) r.target.setAttribute(r.attributeName, next);
      }
    }));
    observer.observe(document.documentElement, { childList: true, subtree: true, characterData: true, attributes: true });
    document.title = translate(document.title);
  }
  // ui.js (the first deferred script) calls this, so page scripts read the municipality's text
  const flush = () => { if (!observer) return; observer.takeRecords(); if (document.body) localizeNode(document.body); };

  window.RoadNaTenants = { LIST, byId, DEFAULT, managerOf, current, set, isAdmin, acting, ops, finance, translate, shift, flush, screen };

  // ---- In the console: the switcher at the top of the sidebar and the "acting as" bar ----
  const CHEV = '<svg class="icon muni__chev" width="14" height="14" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M7.41 8.59 12 13.17l4.59-4.58L18 10l-6 6-6-6z"/></svg>';
  const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  // Switching reloads the page so every data file loads the new municipality; a short road sign covers the change
  function go(id, href) {
    set(id);
    const t = byId.get(id);
    const veil = document.createElement("div");
    veil.className = "muni-veil";
    veil.setAttribute("role", "status");
    veil.innerHTML = `<div class="muni-veil__sign"><span class="muni__code">${esc(t.code)}</span><span><small>Now acting as</small><strong>${esc(t.name)}</strong></span><span class="muni-veil__road" aria-hidden="true"><i></i></span></div>`;
    document.body.append(veil);
    window.setTimeout(() => { if (href) location.href = href; else location.reload(); }, reduce ? 0 : 650);
  }
  window.RoadNaTenants.go = go;

  document.addEventListener("DOMContentLoaded", () => {
    flush();
    if (!isAdmin()) return;
    const t = current();
    document.documentElement.dataset.muni = t.id;

    const top = document.querySelector(".sidebar--sign .sidebar__top");
    if (top) {
      const wrap = document.createElement("div");
      wrap.className = "muni";
      const live = LIST.filter((m) => m.status === "live");
      const row = (m) => `<li><button class="muni__opt" type="button" data-muni="${m.id}"${m.id === t.id ? ' aria-current="true"' : ""}><span class="muni__code">${esc(m.code)}</span><span class="muni__opt-text"><strong>${esc(m.name)}</strong><small>${m.reports.toLocaleString("en")} reports this month</small></span></button></li>`;
      const setup = LIST.filter((m) => m.status !== "live").map((m) => `<li><span class="muni__opt is-setup"><span class="muni__code">${esc(m.code)}</span><span class="muni__opt-text"><strong>${esc(m.name)}</strong><small>Setting up, not live yet</small></span></span></li>`).join("");
      wrap.innerHTML = `<button class="muni__btn" type="button" id="muni-btn" aria-expanded="false" aria-controls="muni-menu">`
        + `<span class="muni__code">${esc(t.code)}</span><span class="muni__text"><small>Acting as</small><strong>${esc(t.name.replace(/ Municipality$/, ""))}</strong></span>${CHEV}</button>`
        + `<div class="muni__menu" id="muni-menu" hidden><p class="muni__head">Municipalities on RoadNa</p><ul class="muni__list">${live.map(row).join("")}${setup}</ul>`
        + `<a class="muni__manage" href="../../admin/municipalities/municipalities.html">Manage municipalities</a></div>`;
      top.after(wrap);
      const btn = wrap.querySelector(".muni__btn"), menu = wrap.querySelector(".muni__menu");
      const toggle = (open) => { menu.hidden = !open; btn.setAttribute("aria-expanded", String(open)); if (open) menu.querySelector('[aria-current="true"], .muni__opt')?.focus({ preventScroll: true }); };
      btn.addEventListener("click", () => toggle(menu.hidden));
      wrap.addEventListener("keydown", (e) => {
        if (e.key === "Escape" && !menu.hidden) { e.preventDefault(); toggle(false); btn.focus(); }
        if ((e.key === "ArrowDown" || e.key === "ArrowUp") && !menu.hidden) {
          const opts = [...menu.querySelectorAll("button.muni__opt, .muni__manage")];
          const i = opts.indexOf(document.activeElement);
          e.preventDefault();
          opts[(i + (e.key === "ArrowDown" ? 1 : -1) + opts.length) % opts.length].focus();
        }
      });
      document.addEventListener("pointerdown", (e) => { if (!wrap.contains(e.target)) toggle(false); });
      menu.addEventListener("click", (e) => {
        const opt = e.target.closest("button[data-muni]");
        if (!opt) return;
        if (opt.dataset.muni === t.id) { toggle(false); return; }
        go(opt.dataset.muni);
      });
    }

    // The bar above the page: which municipality's data you are seeing and changing
    const main = document.querySelector("main");
    if (main && screen() !== "admin/municipalities") {
      const bar = document.createElement("div");
      bar.className = `muni-bar${t.id === DEFAULT ? "" : " is-away"}`;
      bar.setAttribute("role", "note");
      bar.innerHTML = `<span class="muni__code">${esc(t.code)}</span><p><strong>Acting as ${esc(t.name)}.</strong> You see its own data here and can change anything.</p><a class="muni-bar__link" href="../../admin/municipalities/municipalities.html">All municipalities</a>`;
      main.prepend(bar);
    }
  });
})();
