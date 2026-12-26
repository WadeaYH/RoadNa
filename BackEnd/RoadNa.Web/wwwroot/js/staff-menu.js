"use strict";

// The menu of the staff screens, and of the crew's computer screens (Views/Shared/Sidebars/_AdminSidebar.cshtml).
// Loaded right after the menu, before the first paint.
// 1. Keeps only the pages of the signed-in role: the list is NAV in access.js, which must be loaded first.
// 2. One group is open at a time. The page you are on opens its own group; nothing is remembered.
//    A group left with one page is a plain link.
// 3. The strip of icons: on maps, or when the person makes the menu small. A group opens in a small box beside its icon.
// 4. The drawer: the whole menu over the page, below 1024 px and on maps.
// 5. Ctrl K or "/" goes to the search: in the top bar, or in the drawer where there is no top bar.
// 6. "Full map" on a map hides the top bar and this menu; the same button or Esc brings them back.
// 7. Says on <html> when the page is scrolled: the glass look then puts a card behind the top bar.
(() => {
  const menu = document.getElementById("app-sidebar");
  if (!menu) return;
  const root = document.documentElement, $ = (s) => menu.querySelector(s), $$ = (s) => [...menu.querySelectorAll(s)];
  const store = {
    get: (k) => { try { return localStorage.getItem(k); } catch { return null; } },
    set: (k, v) => { try { localStorage.setItem(k, v); } catch { /* private window: the choice lasts for this page */ } },
  };
  const isSingle = (group) => group.classList.contains("is-single");
  const headOf = (group) => group.querySelector(".menu-group__head");

  // ---------- 1 and 2: this role's pages ----------
  const access = window.RoadNaAccess, own = access?.NAV[access.role];
  const groups = $$(".menu-group").filter((group) => {
    if (own) for (const li of group.querySelectorAll(".menu-group__pages li")) if (!own.includes(access.folderOf(li.querySelector("a").href))) li.remove();
    const links = [...group.querySelectorAll(".menu-link")];
    if (!links.length) { group.remove(); return false; }
    // The strip draws only the icon, so the name and what waits there are also given as a label
    if (links.length === 1) {
      group.classList.add("is-single");
      const count = links[0].querySelector(".menu-link__count");
      links[0].setAttribute("aria-label", links[0].querySelector(".menu-link__text").textContent + (count ? `, ${count.textContent.trim()}` : ""));
      return true;
    }
    const waiting = links.reduce((n, a) => n + Number(a.querySelector(".menu-link__count bdi")?.textContent || 0), 0);
    headOf(group).setAttribute("aria-label", group.querySelector(".menu-group__name").textContent + (waiting ? `, ${waiting} waiting` : ""));
    if (waiting) {
      const count = group.querySelector(".menu-group__count");
      count.hidden = false;
      count.textContent = waiting;
    }
    return true;
  });
  function openOnly(group) {
    for (const g of groups) {
      g.classList.toggle("is-open", g === group);
      headOf(g).setAttribute("aria-expanded", String(g === group));
    }
  }

  // ---------- 3: the strip ----------
  const bar = matchMedia("(max-width: 1023.98px)"), phone = matchMedia("(max-width: 720px)");
  const sizeButton = $("[data-menu-size]"), onMap = menu.dataset.strip === "true", fullScreen = menu.dataset.full === "true";
  let small = store.get("roadna-menu-small") === "1", drawer = false;
  const isStrip = () => root.classList.contains("menu-strip");
  const boxOf = (group) => group.querySelector(isSingle(group) ? ".menu-link__text" : ".menu-group__pages");
  function draw() {
    closeFly();
    // Full-screen maps have no bar with a menu button, so they keep the strip down to phones
    const narrow = fullScreen ? !phone.matches : !bar.matches && (onMap || small), strip = narrow && !drawer;
    root.classList.toggle("menu-narrow", narrow);     // the page leaves only a narrow column
    root.classList.toggle("menu-strip", strip);       // the menu itself is drawn as icons
    root.classList.toggle("menu-drawer", drawer);
    const label = strip ? "Open the full menu" : drawer ? "Close the menu" : "Make the menu small";
    sizeButton.setAttribute("aria-label", label);
    sizeButton.title = label;
    showCurrent();
    for (const g of groups) {
      headOf(g).setAttribute("aria-expanded", String(!strip && g.classList.contains("is-open")));
      // As a popover the box stands above everything, so the scrolling strip never cuts it
      if (strip) boxOf(g).popover = "manual"; else boxOf(g).removeAttribute("popover");
    }
  }

  // In a short window the list scrolls: the page you are on stays clear of the faded end
  function showCurrent() {
    const scroller = $(".staff-menu__scroll"), here = $(".menu-group.is-here");
    if (!here) return;
    const row = isStrip() ? here : here.querySelector('[aria-current="page"]') ?? here;
    const below = row.getBoundingClientRect().bottom + 48 - scroller.getBoundingClientRect().bottom;
    if (below > 0) scroller.scrollTop += below;
  }

  // A group's pages open beside its icon: on hover, with Tab, or with a tap. Only one at a time.
  let fly = null;
  function closeFly() {
    if (!fly) return;
    const group = fly;
    fly = null;
    group.classList.remove("is-fly");
    boxOf(group).hidePopover();
    headOf(group).setAttribute("aria-expanded", "false");
  }
  function openFly(group) {
    if (!isStrip() || fly === group) return;
    closeFly();
    fly = group;
    group.classList.add("is-fly");
    boxOf(group).showPopover();
    headOf(group).setAttribute("aria-expanded", "true");
    placeFly();
  }
  function placeFly() {
    if (!fly) return;
    const box = boxOf(fly), icon = fly.getBoundingClientRect();
    const top = isSingle(fly) ? icon.top : icon.top - 20;
    box.style.setProperty("--fly-top", `${Math.max(8, Math.min(top, innerHeight - box.offsetHeight - 8))}px`);
    box.style.setProperty("--fly-left", `${menu.getBoundingClientRect().right + 12}px`);
  }
  for (const group of groups) {
    group.addEventListener("pointerenter", (e) => { if (e.pointerType === "mouse") openFly(group); });
    group.addEventListener("pointerleave", (e) => { if (e.pointerType === "mouse" && fly === group && !group.contains(document.activeElement)) closeFly(); });
    group.addEventListener("focusin", () => openFly(group));
    group.addEventListener("focusout", (e) => { if (fly === group && !group.contains(e.relatedTarget)) closeFly(); });
    headOf(group).addEventListener("click", () => {
      if (isStrip()) openFly(group);
      else openOnly(group.classList.contains("is-open") ? null : group);
    });
  }
  document.addEventListener("pointerdown", (e) => { if (fly && !fly.contains(e.target)) closeFly(); });

  // ---------- 4: the drawer ----------
  let before = null;
  let leaving = 0;
  function setDrawer(open) {
    if (open === drawer) return;
    if (open) before = document.activeElement;
    drawer = open;
    clearTimeout(leaving);
    root.classList.remove("menu-leaving");
    // Closing: it slides away first, then it is taken down
    if (open || matchMedia("(prefers-reduced-motion: reduce)").matches) draw();
    else { root.classList.add("menu-leaving"); leaving = setTimeout(() => { root.classList.remove("menu-leaving"); draw(); }, 200); }
    document.querySelectorAll("[data-menu-open]").forEach((b) => b.setAttribute("aria-expanded", String(open)));
    document.querySelectorAll(".app-main, .staff-bar, body > .staff-top, .city, .live").forEach((el) => { el.inert = open; });
    if (open) { menu.setAttribute("role", "dialog"); menu.setAttribute("aria-modal", "true"); sizeButton.focus(); }
    else { menu.removeAttribute("role"); menu.removeAttribute("aria-modal"); before?.focus(); }
  }
  sizeButton.addEventListener("click", () => {
    if (drawer) setDrawer(false);
    else if (onMap) setDrawer(true);   // beside a map the full menu opens over the page instead of pushing it
    else { small = !small; store.set("roadna-menu-small", small ? "1" : ""); move(); }
  });

  // Open and close in 0.28 s: the width moves, the words fade ("menu-tight" in css/staff.css), and each group glides to where
  // it will stand, so no icon jumps. The strip is drawn when it has arrived.
  const still = matchMedia("(prefers-reduced-motion: reduce)");
  let moving = 0, glides = [];
  const rows = () => groups.map((g) => (isSingle(g) ? g.querySelector(".menu-link") : headOf(g)));
  const spots = () => [...rows(), sizeButton].map((el) => el.getBoundingClientRect());
  const shift = (a, b) => `${a.left - b.left}px ${a.top - b.top}px`;
  function rest() {
    clearTimeout(moving);
    for (const glide of glides) glide.cancel();
    glides = [];
    root.classList.remove("menu-tight", "menu-still");
  }
  const glide = (frames) => { glides = [...groups, sizeButton].map((el, i) => el.animate(frames(i), { duration: 280, easing: "cubic-bezier(.2, .7, .2, 1)", fill: "forwards" })); };
  // The open menu in the strip's width, with every group folded: where the rows stand just before the strip
  function fold() {
    root.classList.remove("menu-strip");
    for (const g of groups) boxOf(g).removeAttribute("popover");
    root.classList.add("menu-narrow", "menu-tight");
  }
  function move() {
    rest();
    if (still.matches || bar.matches) { draw(); return; }
    closeFly();
    root.classList.add("menu-still");   // measure first, without moving
    if (small) {
      fold();
      const from = spots();
      root.classList.remove("menu-tight");
      draw();
      const to = spots();
      root.classList.remove("menu-strip", "menu-narrow");
      for (const g of groups) boxOf(g).removeAttribute("popover");
      void menu.offsetWidth;
      root.classList.remove("menu-still");
      root.classList.add("menu-narrow", "menu-tight");
      glide((i) => [{ translate: "0 0" }, { translate: shift(to[i], from[i]) }]);
      moving = setTimeout(() => { rest(); root.classList.add("menu-still"); draw(); void menu.offsetWidth; root.classList.remove("menu-still"); dispatchEvent(new Event("resize")); }, 280);
    } else {
      const from = spots();
      fold();
      const to = spots();
      glide((i) => [{ translate: shift(from[i], to[i]) }, { translate: "0 0" }]);
      void menu.offsetWidth;
      root.classList.remove("menu-still");
      draw();
      root.classList.remove("menu-tight");
      moving = setTimeout(() => { rest(); dispatchEvent(new Event("resize")); }, 280);
    }
  }

  document.addEventListener("click", (e) => {
    if (e.target.closest("[data-menu-open]")) setDrawer(true);
    else if (e.target.closest("[data-menu-close]")) setDrawer(false);
  });

  // ---------- 5: the keyboard ----------
  // The search in the top bar, or in the drawer where there is no top bar. The crew's phone and tablet screens have neither.
  function searchBox() {
    const inBar = document.querySelector(".staff-top .menu-search input");
    if (inBar?.checkVisibility()) return inBar;
    const inMenu = $(".menu-search input");
    return inMenu && !inMenu.closest(".crew") ? inMenu : null;
  }
  function goToSearch(box) {
    setFull(false);
    if (!box.closest(".staff-top")) setDrawer(true);
    box.focus();
    box.select();
  }
  document.addEventListener("keydown", (e) => {
    if (document.querySelector("dialog[open]")) return;
    const search = (e.ctrlKey || e.metaKey) && !e.altKey && !e.shiftKey && e.key.toLowerCase() === "k";
    const slash = e.key === "/" && !e.ctrlKey && !e.metaKey && !e.altKey && !e.target.closest("input, textarea, select, [contenteditable]");
    if ((search || slash) && !(fullScreen && phone.matches)) {   // City and Live map have no menu on phones
      const box = searchBox();
      if (box) { e.preventDefault(); goToSearch(box); }
    }
    if (e.key === "Escape" && !e.defaultPrevented) {
      if (fly) {
        const group = fly;
        if (boxOf(group).contains(document.activeElement)) headOf(group).focus();
        closeFly();
      } else if (drawer) setDrawer(false);
      // A map with something open over it closes that first
      else if (!document.querySelector(".has-drawer, .has-detail, .is-replay, .places[open], .heat-filters:popover-open, #new-menu:not([hidden]), .ai-chat.is-open")) setFull(false);
    }
    if (e.key === "Tab" && drawer) {
      const stops = [...menu.querySelectorAll("a[href], button, input")].filter((el) => el.checkVisibility() && !el.disabled);
      const [from, to] = e.shiftKey ? [stops[0], stops.at(-1)] : [stops.at(-1), stops[0]];
      if (document.activeElement === from) { e.preventDefault(); to.focus(); }
    }
  });
  // ---------- 6: full map ----------
  // The map changes size once: every map library here redraws itself on "resize"
  function setFull(on) {
    if (root.classList.contains("full-map") === on) return;
    root.classList.toggle("full-map", on);
    for (const b of document.querySelectorAll("[data-full-map]")) b.setAttribute("aria-pressed", String(on));
    dispatchEvent(new Event("resize"));
  }
  document.addEventListener("click", (e) => { if (e.target.closest("[data-full-map]")) setFull(!root.classList.contains("full-map")); });
  const wide = matchMedia("(min-width: 1024px)");
  wide.addEventListener("change", () => { if (!wide.matches) setFull(false); });

  for (const size of [bar, phone]) size.addEventListener("change", () => { setDrawer(false); clearTimeout(leaving); root.classList.remove("menu-leaving"); rest(); draw(); });
  draw();
  requestAnimationFrame(() => requestAnimationFrame(() => root.classList.add("menu-ready")));

  // ---------- 7: the page is scrolled ----------
  // A small mark at the very top of the page: when it is out of sight, the page is scrolled
  const mark = document.createElement("div");
  mark.className = "scroll-mark";
  document.body.append(mark);
  new IntersectionObserver(([entry]) => root.classList.toggle("page-scrolled", !entry.isIntersecting)).observe(mark);

  // A menu taller than its place scrolls, and fades out where there is more to see
  const scroller = $(".staff-menu__scroll");
  const fade = () => {
    const { scrollTop, scrollHeight, clientHeight } = scroller;
    scroller.classList.toggle("more-above", scrollTop > 2);
    scroller.classList.toggle("more-below", scrollTop + clientHeight < scrollHeight - 2);
  };
  scroller.addEventListener("scroll", () => { fade(); placeFly(); }, { passive: true });
  const sizes = new ResizeObserver(fade);
  for (const el of [scroller, ...scroller.children]) sizes.observe(el);
})();
