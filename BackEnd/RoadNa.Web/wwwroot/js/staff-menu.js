"use strict";

// The staff menu (Views/Shared/Sidebars/_AdminSidebar.cshtml). Loaded right after the menu, before the first paint.
// 1. Keeps only the pages of the signed-in role: the list is NAV in access.js, which must be loaded first.
// 2. Groups open and close; a group left with one page becomes a plain link.
// 3. The strip of icons: on maps, on tablets, or when the person makes the menu small. A group opens beside its icon.
// 4. The drawer: the whole menu over the page, on phones and wherever the strip is fixed.
(() => {
  const menu = document.getElementById("app-sidebar");
  if (!menu) return;
  const root = document.documentElement, $ = (s) => menu.querySelector(s), $$ = (s) => [...menu.querySelectorAll(s)];
  const store = {
    get: (k) => { try { return localStorage.getItem(k); } catch { return null; } },
    set: (k, v) => { try { localStorage.setItem(k, v); } catch { /* private window: the choice lasts for this page */ } },
  };

  // ---------- 1 and 2: this role's pages ----------
  const access = window.RoadNaAccess, own = access?.NAV[access.role];
  const opened = new Set((store.get("roadna-menu-open") || "").split(" "));
  const groups = $$(".menu-group");
  for (const group of groups) {
    const pages = [...group.querySelectorAll(".menu-group__pages li")];
    if (own) for (const li of pages) if (!own.includes(access.folderOf(li.querySelector("a").href))) li.remove();
    const left = group.querySelectorAll(".menu-link");
    if (!left.length) { group.remove(); continue; }
    if (left.length === 1) { group.classList.add("is-single"); continue; }
    if (opened.has(group.dataset.group)) setOpen(group, true);
    const waiting = [...group.querySelectorAll(".menu-link__count bdi")].reduce((n, b) => n + Number(b.textContent), 0);
    const count = group.querySelector(".menu-group__count");
    if (waiting) { count.hidden = false; count.innerHTML = `${waiting}<span class="sr-only"> waiting</span>`; }
  }
  function setOpen(group, open) {
    group.classList.toggle("is-open", open);
    group.querySelector(".menu-group__head").setAttribute("aria-expanded", String(open));
  }

  // ---------- 3: the strip ----------
  const phone = matchMedia("(max-width: 720px)"), tablet = matchMedia("(max-width: 1024px)");
  const sizeButton = $("[data-menu-size]"), onMap = menu.dataset.strip === "true";
  let small = store.get("roadna-menu-small") === "1", drawer = false;
  const isStrip = () => root.classList.contains("menu-strip");
  const fixedStrip = () => onMap || tablet.matches;   // here the full menu opens over the page instead of pushing it
  function draw() {
    const narrow = !phone.matches && (fixedStrip() || small), strip = narrow && !drawer;
    root.classList.toggle("menu-narrow", narrow);     // the page leaves only a narrow column
    root.classList.toggle("menu-strip", strip);       // the menu itself is drawn as icons
    root.classList.toggle("menu-drawer", drawer);
    const label = strip ? "Open the full menu" : drawer ? "Close the menu" : "Make the menu small";
    sizeButton.setAttribute("aria-label", label);
    sizeButton.title = label;
    closeFly();
  }

  // A group's pages open beside its icon: on hover, with Tab, or with a tap. Only one at a time.
  let fly = null;
  function closeFly() {
    if (!fly) return;
    fly.classList.remove("is-fly");
    if (!fly.classList.contains("is-single")) fly.querySelector(".menu-group__head").setAttribute("aria-expanded", String(!isStrip() && fly.classList.contains("is-open")));
    fly = null;
  }
  function openFly(group) {
    if (!isStrip() || fly === group) return;
    closeFly();
    fly = group;
    group.classList.add("is-fly");
    const single = group.classList.contains("is-single");
    const box = group.querySelector(single ? ".menu-link__text" : ".menu-group__pages");
    if (!single) group.querySelector(".menu-group__head").setAttribute("aria-expanded", "true");
    const top = Math.min(group.getBoundingClientRect().top, innerHeight - box.offsetHeight - 8);
    menu.style.setProperty("--fly-top", `${Math.max(8, top) - menu.getBoundingClientRect().top}px`);
  }
  for (const group of groups) {
    group.addEventListener("pointerenter", (e) => { if (e.pointerType === "mouse") openFly(group); });
    group.addEventListener("pointerleave", (e) => { if (e.pointerType === "mouse" && !group.contains(document.activeElement)) closeFly(); });
    group.addEventListener("focusin", () => openFly(group));
    group.addEventListener("focusout", (e) => { if (!group.contains(e.relatedTarget)) closeFly(); });
    group.querySelector(".menu-group__head").addEventListener("click", () => {
      if (isStrip()) { openFly(group); return; }
      const open = !group.classList.contains("is-open");
      setOpen(group, open);
      store.set("roadna-menu-open", $$(".menu-group.is-open").map((g) => g.dataset.group).join(" "));
    });
  }
  document.addEventListener("pointerdown", (e) => { if (fly && !fly.contains(e.target)) closeFly(); });

  // ---------- 4: the drawer ----------
  let before = null;
  function setDrawer(open) {
    if (open === drawer) return;
    drawer = open;
    if (open) before = document.activeElement;
    draw();
    document.querySelectorAll("[data-menu-open]").forEach((b) => b.setAttribute("aria-expanded", String(open)));
    document.querySelectorAll(".app-main, .staff-bar, .city, .live").forEach((el) => { el.inert = open; });
    if (open) { menu.setAttribute("role", "dialog"); menu.setAttribute("aria-modal", "true"); sizeButton.focus(); }
    else { menu.removeAttribute("role"); menu.removeAttribute("aria-modal"); before?.focus(); }
  }
  const changeSize = () => {
    if (drawer) setDrawer(false);
    else if (fixedStrip()) setDrawer(true);
    else { small = !small; store.set("roadna-menu-small", small ? "1" : ""); draw(); }
  };
  sizeButton.addEventListener("click", changeSize);
  // On the strip the search is only an icon: it opens the full menu with the cursor in the box
  $(".menu-search").addEventListener("click", (e) => { if (isStrip()) { e.preventDefault(); changeSize(); $(".menu-search input").focus(); } });
  document.addEventListener("click", (e) => {
    if (e.target.closest("[data-menu-open]")) setDrawer(true);
    else if (e.target.closest("[data-menu-close]")) setDrawer(false);
  });
  document.addEventListener("keydown", (e) => {
    if (document.querySelector("dialog[open]")) return;
    if (e.key === "Escape" && !e.defaultPrevented) { if (fly) closeFly(); else if (drawer) setDrawer(false); }
    if (e.key === "Tab" && drawer) {
      const stops = [...menu.querySelectorAll("a[href], button, input")].filter((el) => el.offsetParent && !el.disabled);
      const [from, to] = e.shiftKey ? [stops[0], stops.at(-1)] : [stops.at(-1), stops[0]];
      if (document.activeElement === from) { e.preventDefault(); to.focus(); }
    }
  });
  for (const size of [phone, tablet]) size.addEventListener("change", () => { setDrawer(false); draw(); });
  draw();
})();
