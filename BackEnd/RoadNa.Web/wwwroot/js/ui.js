"use strict";

// Presentation-only behaviour shared by every screen: responsive menus, scroll shadow,
// and reveal-on-scroll. No data, storage, or network access lives here.
// Acting as another municipality (super admin): rewrite the parsed page before any page script reads it.
window.RoadNaTenants?.flush();

(() => {
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  // A common preview dialog gives backend-only controls useful, honest UI feedback.
  const preview = document.createElement("dialog");
  preview.className = "preview-dialog";
  preview.setAttribute("aria-labelledby", "preview-dialog-title");
  preview.setAttribute("aria-describedby", "preview-dialog-message");
  preview.innerHTML = '<h2 id="preview-dialog-title">Frontend preview</h2><p id="preview-dialog-message"></p><div class="preview-dialog__actions"><a class="btn btn--primary" data-preview-next hidden></a><form method="dialog"><button class="btn btn--outline" autofocus>Close</button></form></div>';
  document.body.append(preview);
  let trigger = null;
  window.RoadNaUI = {
    preview(message, next = null) {
      if (!preview.open) trigger = document.activeElement;
      preview.querySelector("p").textContent = message;
      const link = preview.querySelector("[data-preview-next]");
      link.hidden = !next;
      link.removeAttribute("href");
      if (next) {
        link.href = next.href;
        link.textContent = next.label || "Continue preview";
      }
      if (!preview.open) preview.showModal();
    },
  };
  preview.addEventListener("close", () => trigger?.focus({ preventScroll: true }));
  document.querySelectorAll("[data-preview-action]").forEach((button) => {
    button.addEventListener("click", () => window.RoadNaUI.preview(button.dataset.previewAction));
  });
  // Top-bar search opens the matching list with the query filled in:
  // staff search the incident queue, residents search their own reports.
  document.querySelectorAll(".topbar__search input, .menu-search input").forEach((input) => {
    input.addEventListener("keydown", (event) => {
      if (event.key !== "Enter") return;
      event.preventDefault();
      const staff = Boolean(input.closest(".menu-search"));
      const target = new URL(staff ? "/admin/review-assign" : "/resident/my-reports", window.location.href);
      if (input.value.trim()) target.searchParams.set("q", input.value.trim());
      window.location.assign(target);
    });
  });

  // Public header: collapsible menu on small screens + shadow once the page scrolls.
  document.querySelectorAll(".site-header").forEach((header) => {
    const toggle = header.querySelector(".nav-toggle");
    const mobileHeader = window.matchMedia("(max-width: 880px)");
    const setOpen = (open) => {
      header.classList.toggle("is-open", open);
      if (toggle) toggle.setAttribute("aria-expanded", String(open));
    };
    if (toggle) {
      toggle.addEventListener("click", () => setOpen(!header.classList.contains("is-open")));
      header.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && header.classList.contains("is-open")) {
          setOpen(false);
          toggle.focus();
        }
      });
    }
    header.querySelectorAll(".site-nav a, .site-actions a").forEach((link) => {
      link.addEventListener("click", () => {
        setOpen(false);
        const destination = new URL(link.href, window.location.href);
        if (mobileHeader.matches && destination.pathname === window.location.pathname && destination.hash) {
          const target = document.getElementById(destination.hash.slice(1));
          if (target) { target.tabIndex = -1; target.focus({ preventScroll: true }); }
        }
      });
    });
    mobileHeader.addEventListener("change", () => {
      const focusedMenu = header.querySelector(".site-nav")?.contains(document.activeElement) || header.querySelector(".site-actions")?.contains(document.activeElement);
      setOpen(false);
      if (mobileHeader.matches && focusedMenu) toggle?.focus();
    });
    const syncShadow = () => header.classList.toggle("is-scrolled", window.scrollY > 4);
    syncShadow();
    window.addEventListener("scroll", syncShadow, { passive: true });
  });

  // Arrow keys move between sample filters; one active filter is in the Tab order.
  document.querySelectorAll(".tabs").forEach((group) => {
    const filters = [...group.querySelectorAll("button[data-filter]")];
    const sync = () => filters.forEach((button) => { button.tabIndex = button.getAttribute("aria-pressed") === "true" ? 0 : -1; });
    sync();
    group.addEventListener("click", (event) => {
      const chosen = event.target.closest("button[data-filter]");
      if (chosen) filters.forEach((button) => { button.tabIndex = button === chosen ? 0 : -1; });
    });
    group.addEventListener("keydown", (event) => {
      const index = filters.indexOf(document.activeElement);
      if (index < 0 || !["ArrowLeft", "ArrowRight", "Home", "End"].includes(event.key)) return;
      event.preventDefault();
      const rtl = document.documentElement.dir === "rtl";
      const direction = (event.key === "ArrowRight" ? 1 : -1) * (rtl ? -1 : 1);
      const next = event.key === "Home" ? 0 : event.key === "End" ? filters.length - 1 : (index + direction + filters.length) % filters.length;
      filters[next].focus();
      filters[next].click();
    });
  });

  // Password visibility toggles: <button data-toggle-password="#input-id" aria-pressed="false">
  document.querySelectorAll("[data-toggle-password]").forEach((button) => {
    const input = document.querySelector(button.dataset.togglePassword);
    if (!input) return;
    button.addEventListener("click", () => {
      const show = input.type === "password";
      input.type = show ? "text" : "password";
      button.setAttribute("aria-pressed", String(show));
      button.setAttribute("aria-label", show ? "Hide password" : "Show password");
    });
  });

  // Confirm-password check (UI hint only): <input data-match="#password">
  document.querySelectorAll("[data-match]").forEach((input) => {
    const source = document.querySelector(input.dataset.match);
    if (!source) return;
    const check = () => input.setCustomValidity(input.value && input.value !== source.value ? "Passwords do not match." : "");
    input.addEventListener("input", check);
    source.addEventListener("input", check);
  });

  // Forms are previews: once the fields are valid, go straight to the next screen in the flow.
  // Nothing is submitted or saved.
  document.querySelectorAll("form[data-next]:not(.login-form):not([data-server])").forEach((form) => {
    form.addEventListener("submit", (event) => {
      event.preventDefault();
      if (typeof form.reportValidity === "function" && !form.reportValidity()) return;
      window.location.assign(form.dataset.next);
    });
  });

  // Block ordinary form navigation until ASP.NET owns submission.
  document.querySelectorAll('form:not([method="dialog"]):not([data-server])').forEach((form) => {
    form.addEventListener("submit", (event) => event.preventDefault());
  });

  // Staggered entrance: give each child of [data-stagger] an index for the cascade delay.
  document.querySelectorAll("[data-stagger]").forEach((group) => {
    [...group.children].forEach((child, index) => child.style.setProperty("--index", String(Math.min(index, 9))));
  });

  // Reveal-on-scroll. Only content that starts below the fold is hidden, so nothing flashes
  // and the page stays fully readable if this script never runs.
  const items = document.querySelectorAll("[data-reveal]");
  if (reduceMotion || !("IntersectionObserver" in window) || !items.length) return;

  const viewportBottom = window.innerHeight;
  const observer = new IntersectionObserver((entries) => {
    entries.forEach((entry) => {
      if (!entry.isIntersecting) return;
      entry.target.classList.add("is-visible");
      observer.unobserve(entry.target);
    });
  }, { rootMargin: "0px 0px -8% 0px", threshold: 0.08 });

  items.forEach((item) => {
    if (item.getBoundingClientRect().top < viewportBottom) return;
    const delay = item.getAttribute("data-reveal-delay");
    if (delay) item.style.transitionDelay = `${delay}ms`;
    item.classList.add("reveal-hide");
    observer.observe(item);
  });
})();

// Account menu: the avatar in every console, resident and field-team header opens a small
// "direction sign" with the person's own links and Sign out. Without JavaScript the header
// links keep working (profile, or the log-out icon). Disclosure pattern, not an ARIA menu,
// so the links stay ordinary links in the tab order.
(() => {
  // Paths copied from the project's icon sprites, so every header shows the same glyphs
  const ICON = {
    profile: ["0 0 24 24", '<path d="M12 2C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm0 3c1.66 0 3 1.34 3 3s-1.34 3-3 3-3-1.34-3-3 1.34-3 3-3zm0 14.2c-2.5 0-4.71-1.28-6-3.22.03-1.99 4-3.08 6-3.08 1.99 0 5.97 1.09 6 3.08-1.29 1.94-3.5 3.22-6 3.22z"/>'],
    list: ["0 0 24 24", '<path d="M19 5v14H5V5h14m1.1-2H3.9c-.5 0-.9.4-.9.9v16.2c0 .4.4.9.9.9h16.2c.4 0 .9-.5.9-.9V3.9c0-.5-.5-.9-.9-.9zM11 7h6v2h-6V7zm0 4h6v2h-6v-2zm0 4h6v2h-6v-2zM7 7h2v2H7V7zm0 4h2v2H7v-2zm0 4h2v2H7v-2z"/>'],
    money: ["0 0 24 24", '<path d="M11.8 10.9c-2.27-.59-3-1.2-3-2.15 0-1.09 1.01-1.85 2.7-1.85 1.78 0 2.44.85 2.5 2.1h2.21c-.07-1.72-1.12-3.3-3.21-3.81V3h-3v2.16c-1.94.42-3.5 1.68-3.5 3.61 0 2.31 1.91 3.46 4.7 4.13 2.5.6 3 1.48 3 2.41 0 .69-.49 1.79-2.7 1.79-2.06 0-2.87-.92-2.98-2.1h-2.2c.12 2.19 1.76 3.42 3.68 3.83V21h3v-2.15c1.95-.37 3.5-1.5 3.5-3.55 0-2.84-2.43-3.81-4.7-4.4z"/>'],
    help: ["0 0 24 24", '<path d="M11 18h2v-2h-2v2zm1-16C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm0 18c-4.41 0-8-3.59-8-8s3.59-8 8-8 8 3.59 8 8-3.59 8-8 8zm0-14c-2.21 0-4 1.79-4 4h2c0-1.1.9-2 2-2s2 .9 2 2c0 2-3 1.75-3 5h2c0-2.25 3-2.5 3-5 0-2.21-1.79-4-4-4z"/>'],
    home: ["0 0 24 24", '<path d="M3 11 12 3.5 21 11V20.5H14.5V14.5H9.5V20.5H3Z"/>'],
    swap: ["0 0 11 14", '<path d="M2.66667 7.33333V2.55L0.95 4.26667L0 3.33333L3.33333 0L6.66667 3.33333L5.71667 4.26667L4 2.55V7.33333H2.66667ZM7.33333 13.3333L4 10L4.95 9.06667L6.66667 10.7833V6H8V10.7833L9.71667 9.06667L10.6667 10L7.33333 13.3333Z"/>'],
    logout: ["0 0 24 24", '<path d="M17 7l-1.41 1.41L18.17 11H8v2h10.17l-2.58 2.58L17 17l5-5zM4 5h8V3H4c-1.1 0-2 .9-2 2v14c0 1.1.9 2 2 2h8v-2H4V5z"/>'],
    arrow: ["0 0 14 14", '<path d="M10.1458 7.5H0V5.83333H10.1458L5.47917 1.16667L6.66667 0L13.3333 6.66667L6.66667 13.3333L5.47917 12.1667L10.1458 7.5Z"/>'],
  };
  const svg = (name, size = 20, cls = "icon") => `<svg class="${cls}" width="${size}" height="${size}" viewBox="${ICON[name][0]}" aria-hidden="true" focusable="false">${ICON[name][1]}</svg>`;
  const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const access = () => window.RoadNaAccess;
  const HELP = { label: "Help and policies", href: "/public/help", icon: "help" };
  const signedIn = Boolean(document.querySelector('meta[name="roadna-role"]'));
  // A signed-in person has one real role, so the preview "Switch role" link is left out.
  const SWITCH = signedIn ? null : { label: "Switch role", href: "/account/login?switch=1", icon: "swap" };

  // Which header is on this page decides what the sign says
  let kind = null;
  const triggers = [];
  const resident = document.querySelector("header .user-chip");
  const consoleChips = document.querySelectorAll(".staff-person .role-chip");   // in the top bar and at the foot of the menu
  const teamOut = document.querySelector('.team-bar a.icon-btn[href*="login"]');
  if (resident) {
    kind = "resident";
    const trigger = document.createElement("button");
    trigger.className = resident.className;
    if (resident.getAttribute("aria-current")) trigger.classList.add("is-current");
    trigger.append(...resident.childNodes);
    resident.replaceWith(trigger);
    triggers.push(trigger);
  } else if (consoleChips.length) {
    kind = "console";
    for (const p of consoleChips) {
      // A button holds phrasing content only: the <p> becomes a <span> with the same class
      const chip = document.createElement("span"), avatar = p.nextElementSibling, trigger = document.createElement("button");
      chip.className = p.className;
      chip.append(...p.childNodes);
      trigger.className = "acct-btn--console";
      p.replaceWith(trigger);
      trigger.append(chip, avatar);
      trigger.insertAdjacentHTML("beforeend", '<svg class="menu-icon acct-btn__chev" aria-hidden="true"><use href="#m-right"/></svg>');
      triggers.push(trigger);
    }
  } else if (teamOut) {
    kind = "team";
    const trigger = document.createElement("button");
    trigger.className = "acct-btn--team";
    trigger.innerHTML = '<span class="avatar avatar--slate" data-team-initials></span>';
    teamOut.replaceWith(trigger);
    triggers.push(trigger);
  }

  const teamPerson = () => {
    const W = window.RoadNaWork;
    const member = /member/i.test(document.getElementById("role-name")?.textContent || "") || access()?.role === "team_member";
    const p = W?.team?.[member ? "member" : "leader"] || { name: member ? "Team member" : "Team leader", initials: "TM" };
    return { ...p, sub: `${member ? "Team member" : "Team leader"}${W?.team?.name ? `, ${W.team.name}` : ""}`, member };
  };

  triggers.forEach((trigger, n) => {
    trigger.type = "button";
    trigger.classList.add("acct-btn");
    trigger.id = `acct-btn${n || ""}`;
    trigger.setAttribute("aria-expanded", "false");
    trigger.setAttribute("aria-controls", `acct-menu${n || ""}`);
    // Keep the visible name as the button's name; screen readers also hear what it opens
    if (kind === "team") trigger.setAttribute("aria-label", "Your account");
    else if (kind === "console") {   // the narrow menu shows only the initials
      const [name, role] = [...trigger.querySelector(".role-chip").childNodes].map((x) => x.textContent.trim());
      trigger.setAttribute("aria-label", `${name}, ${role}, account menu`);
      trigger.title = name;
    }
    else trigger.insertAdjacentHTML("beforeend", '<span class="sr-only">, account menu</span>');
    const wrap = document.createElement("div");
    wrap.className = `acct acct--${kind}`;
    trigger.replaceWith(wrap);
    wrap.append(trigger);
    const menu = document.createElement("div");
    menu.className = "acct-menu";
    menu.id = `acct-menu${n || ""}`;
    menu.hidden = true;
    wrap.append(menu);
    // The team page knows its role only after its own script runs
    document.addEventListener("DOMContentLoaded", () => {
      const slot = trigger.querySelector("[data-team-initials]");
      if (slot) slot.textContent = teamPerson().initials;
    });

    // The person and links are read when the sign opens, so they always match the preview role
    function build() {
      let who, sub, initials, links;
      if (kind === "resident") {
        who = "Lina Obeidat"; sub = "Resident account"; initials = trigger.querySelector(".avatar")?.textContent.trim() || "LO";
        links = [
          { label: "Profile and settings", href: "/resident/profile", icon: "profile" },
          { label: "My reports", href: "/resident/my-reports", icon: "list" },
          { label: "My volunteering", href: "/resident/volunteer?tab=mine", icon: "list" },
          HELP,
        ];
      } else if (kind === "console") {
        const chip = trigger.querySelector(".role-chip");
        who = chip.querySelector("strong")?.textContent.trim() || "Municipal staff";
        sub = [...chip.childNodes].filter((n) => n.nodeType === 3).map((n) => n.textContent).join("").trim() || "Operations console";
        initials = trigger.querySelector(".avatar")?.textContent.trim() || "";
        // The sidebar already lists the work screens, so the sign keeps only the account lines
        links = [signedIn ? { label: "Your profile", href: "/admin/profile", icon: "profile" } : null, HELP, SWITCH].filter(Boolean);
      } else {
        const p = teamPerson();
        who = p.name; sub = p.sub; initials = p.initials;
        links = [{ label: "Today", href: "/team/today", icon: "list" }, HELP, SWITCH].filter(Boolean);
      }
      if (signedIn) links.push({ label: "Face ID and passkeys", href: "/account/security", icon: "profile" });
      const item = (l, extra = "") => {
        const url = new URL(l.href, window.location.href);
        const current = url.pathname === window.location.pathname && (!url.search || window.location.search === url.search);
        return `<a class="acct-menu__item${extra}" href="${esc(l.href)}"${current ? ' aria-current="page"' : ""}>${svg(l.icon)}<span>${esc(l.label)}</span>${svg("arrow", 14, "icon acct-menu__arrow")}</a>`;
      };
      menu.innerHTML = `<div class="acct-menu__plate"><div class="acct-menu__face">`
        + `<div class="acct-menu__head"><span class="acct-menu__avatar" aria-hidden="true">${esc(initials)}</span><span class="acct-menu__who"><strong>${esc(who)}</strong><small>${esc(sub)}</small></span></div>`
        + `<nav class="acct-menu__links" aria-label="Your account">${links.map((l) => item(l)).join("")}</nav>`
        + `<span class="acct-menu__lane" aria-hidden="true"></span>`
        + item({ label: "Sign out", href: "/account/logout", icon: "logout" }, " acct-menu__item--exit")
        + `</div></div>`;
      // Each line slides in a beat after the one above it
      menu.querySelectorAll(".acct-menu__item").forEach((a, i) => a.style.setProperty("--i", i));
    }

    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)");
    let closing = 0;
    function open() {
      window.clearTimeout(closing);
      build();
      menu.classList.remove("is-closing");
      menu.hidden = false;
      trigger.setAttribute("aria-expanded", "true");
      menu.querySelector("a")?.focus({ preventScroll: true });
    }
    function close(returnFocus = false) {
      if (menu.hidden || trigger.getAttribute("aria-expanded") === "false") return;
      trigger.setAttribute("aria-expanded", "false");
      if (returnFocus) trigger.focus({ preventScroll: true });
      if (reduce.matches) { menu.hidden = true; return; }
      menu.classList.add("is-closing");
      closing = window.setTimeout(() => { menu.hidden = true; menu.classList.remove("is-closing"); }, 160);
    }
    trigger.addEventListener("click", () => (trigger.getAttribute("aria-expanded") === "true" ? close() : open()));
    trigger.addEventListener("keydown", (e) => { if (e.key === "ArrowDown" && menu.hidden) { e.preventDefault(); open(); } });
    menu.addEventListener("keydown", (e) => {
      const items = [...menu.querySelectorAll("a")];
      const i = items.indexOf(document.activeElement);
      const go = (n) => { e.preventDefault(); items[(n + items.length) % items.length].focus(); };
      if (e.key === "Escape") { e.preventDefault(); close(true); }
      else if (e.key === "ArrowDown") go(i + 1);
      else if (e.key === "ArrowUp") go(i - 1);
      else if (e.key === "Home") go(0);
      else if (e.key === "End") go(items.length - 1);
    });
    // Signing out forgets the preview role for this tab
    menu.addEventListener("click", (e) => { if (e.target.closest(".acct-menu__item--exit")) access()?.clear(); });
    document.addEventListener("pointerdown", (e) => { if (!wrap.contains(e.target)) close(); });
    wrap.addEventListener("focusout", (e) => { if (e.relatedTarget && !wrap.contains(e.relatedTarget)) close(); });
  });
})();


// Resident road pill: three amber lane dashes sit under the current link and glide under the one
// you point at or tab to, then return. Transform only; still under reduced motion.
(() => {
  const nav = document.querySelector(".res-nav");
  if (!nav) return;
  const lane = document.createElement("span");
  lane.className = "res-lane";
  lane.setAttribute("aria-hidden", "true");
  nav.append(lane);
  const here = () => nav.querySelector('a[aria-current="page"]');
  const place = (link) => {
    if (!link || !link.offsetParent) { lane.classList.remove("is-on"); return; }
    const n = nav.getBoundingClientRect(), r = link.getBoundingClientRect();
    lane.style.transform = `translateX(${r.left - n.left + r.width / 2 - lane.offsetWidth / 2}px)`;
    lane.classList.add("is-on");
  };
  const settle = () => place(here());
  nav.addEventListener("pointerover", (e) => { const link = e.target.closest("a"); if (link) place(link); });
  nav.addEventListener("pointerleave", settle);
  nav.addEventListener("focusin", (e) => { const link = e.target.closest("a"); if (link) place(link); });
  nav.addEventListener("focusout", (e) => { if (!nav.contains(e.relatedTarget)) settle(); });
  document.addEventListener("DOMContentLoaded", () => { settle(); window.setTimeout(() => lane.classList.add("is-ready"), 80); });
  window.addEventListener("load", settle);
  window.addEventListener("resize", settle);
})();

// The street scrollbar's car faces the way the page is scrolling (styles in base.css).
(() => {
  let last = window.scrollY;
  let frame = 0;
  window.addEventListener("scroll", () => {
    if (frame) return;
    frame = requestAnimationFrame(() => {
      frame = 0;
      const y = window.scrollY;
      if (Math.abs(y - last) < 3) return;
      document.documentElement.classList.toggle("is-scroll-up", y < last);
      last = y;
    });
  }, { passive: true });
})();

// Bars drawn by the server: <span data-w="62"> inside .progress gets its length here (no inline styles in the page).
document.querySelectorAll(".progress > span[data-w], .result__bar > i[data-w]").forEach((bar) => { bar.style.width = `${bar.dataset.w}%`; });

// Other server-drawn sizes: <span data-sx=".4"> scales a bar, <span data-flex="74"> sets a flex share (no inline styles in the page).
document.querySelectorAll("[data-sx]").forEach((el) => { el.style.transform = `scaleX(${el.dataset.sx})`; });
document.querySelectorAll("[data-flex]").forEach((el) => { el.style.flex = el.dataset.flex; });
// <span data-h="62"> is 62% high, data-left and data-top put a mark at a place (in %) of its chart.
document.querySelectorAll("[data-h]").forEach((el) => { el.style.height = `${el.dataset.h}%`; });
document.querySelectorAll("[data-left]").forEach((el) => { el.style.left = `${el.dataset.left}%`; });
document.querySelectorAll("[data-top]").forEach((el) => { el.style.top = `${el.dataset.top}%`; });

// Each chart draws itself once, when its card first comes into view: [data-draws] gets .is-seen (staff.css and the page's own CSS have the movement).
if ("IntersectionObserver" in window) {
  const charts = new IntersectionObserver((entries) => entries.filter((e) => e.isIntersecting).forEach((e) => { e.target.classList.add("is-seen"); charts.unobserve(e.target); }), { threshold: .15 });
  document.querySelectorAll("[data-draws]").forEach((card) => charts.observe(card));
}

// Shared by the pages that talk to the server: RoadNa.post(url, data) sends a small form POST (or a FormData with files) with the anti-forgery
// token and answers { ok, error, ...extra }. RoadNa.toast(text) shows a short message at the bottom.
// RoadNa.sending(work) shows a promise inside the button that was pressed: a road while it runs, a tick when it worked.
// It answers what the promise answers; false, null or { ok: false } means it did not work. A second press does nothing meanwhile.
window.RoadNa = (() => {
  const ROAD = "M15 55V18Q15 9 24 9H36A13.5 13.5 0 0 1 36 36H27Q23 36 25.5 39L40 55";
  const state = new WeakMap();      // button -> { running, timer }
  let pressed = null;

  // Before every other listener: remember the pressed button (Enter in a form also "clicks" its button) and stop a second press.
  document.addEventListener("click", (event) => {
    const button = event.target.closest?.("button") ?? null;
    if (button?.getAttribute("aria-busy") === "true") { event.preventDefault(); event.stopImmediatePropagation(); return; }
    pressed = button;
  }, true);
  document.addEventListener("change", () => { pressed = null; }, true);

  const rest = (button) => {
    clearTimeout(state.get(button)?.timer);
    state.delete(button);
    button.removeAttribute("aria-busy");
    button.classList.remove("is-sending", "is-sent");
    button.querySelector(".btn__road")?.remove();
  };
  const start = (button) => {
    const now = state.get(button) ?? { running: 0 };
    clearTimeout(now.timer);
    now.running += 1;
    state.set(button, now);
    button.setAttribute("aria-busy", "true");
    button.classList.remove("is-sent");
    if (!button.matches(".btn, .acct-submit") || button.querySelector(".btn__road")) return;
    button.style.setProperty("--btn-ink", getComputedStyle(button).color);
    button.insertAdjacentHTML("beforeend", `<span class="btn__road" aria-hidden="true"><svg viewBox="3 0 53 64"><path d="${ROAD}"/><path d="${ROAD}" pathLength="100"/></svg><svg viewBox="0 0 24 24"><path d="m5 12.5 4.5 4.5L19 7.5" pathLength="100"/></svg></span>`);
    button.classList.add("is-sending");
  };
  const end = (button, worked) => {
    const now = state.get(button);
    if (!now || --now.running > 0) return;
    if (!worked || !button.matches(".is-sending")) { rest(button); return; }
    button.classList.add("is-sent");
    now.timer = setTimeout(() => rest(button), 900);
  };
  const sending = async (work, button = pressed) => {
    if (!button) return work;
    start(button);
    let worked = false;
    try {
      const result = await work;
      worked = result !== false && result !== null && result?.ok !== false;
      return result;
    } finally { end(button, worked); }
  };
  // A plain form (log in, create account) leaves the page: its button stays busy until the next page is there.
  document.addEventListener("submit", (event) => {
    if (!event.defaultPrevented && event.target.method === "post" && event.submitter) start(event.submitter);
  });
  window.addEventListener("pageshow", (event) => { if (event.persisted) document.querySelectorAll("button[aria-busy]").forEach(rest); });

  const csrf = () => document.querySelector('meta[name="roadna-csrf"]')?.content || "";
  let toastEl, timer;
  const toast = (text) => {
    if (!toastEl) { toastEl = Object.assign(document.createElement("p"), { className: "toast", hidden: true }); toastEl.setAttribute("role", "status"); document.body.append(toastEl); }
    toastEl.textContent = text; toastEl.hidden = false;
    clearTimeout(timer); timer = setTimeout(() => { toastEl.hidden = true; }, 4000);
  };
  const post = (url, data = {}) => sending(request(url, data));
  const request = async (url, data) => {
    try {
      // A FormData (a page that uploads a file) is sent as it is; a plain object becomes a small form.
      let body;
      if (data instanceof FormData) { body = data; body.set("__RequestVerificationToken", csrf()); }
      else {
        body = new URLSearchParams({ __RequestVerificationToken: csrf() });
        for (const [key, value] of Object.entries(data)) for (const one of [].concat(value)) if (one !== undefined && one !== null) body.append(key, one);
      }
      const response = await fetch(url, { method: "POST", credentials: "same-origin", body });
      const result = await response.json();
      if (!result.ok) toast(result.error || "That did not work. Please try again.");
      return result;
    } catch {
      toast("We could not reach the server. Please try again.");
      return { ok: false };
    }
  };
  const esc = (s) => String(s ?? "").replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));

  // Asks before something that cannot simply be undone. The dialog says what will happen, stays open while it is sent, and shows what went wrong.
  // RoadNa.ask({ title, text, points: [...], yes, danger, work: () => RoadNa.post(...) }) answers the result, or null when the person goes back.
  let asking = null;
  const ask = ({ title, text = "", points = [], yes, danger = false, work }) => new Promise((resolve) => {
    asking?.remove();
    const box = asking = document.createElement("dialog");
    box.className = "preview-dialog ask";
    box.setAttribute("aria-labelledby", "ask-title");
    box.innerHTML = `<form data-server><h2 id="ask-title">${esc(title)}</h2>${text ? `<p>${esc(text)}</p>` : ""}${points.length ? `<ul>${points.map((p) => `<li><svg class="icon" width="18" height="18" aria-hidden="true" focusable="false"><use href="#i-info"/></svg><span>${esc(p)}</span></li>`).join("")}</ul>` : ""}
      <p class="form-error" role="alert" hidden></p>
      <div class="preview-dialog__actions"><button class="btn btn--ghost" type="button" autofocus>Go back</button><button class="btn ${danger ? "btn--danger" : "btn--primary"}" type="submit">${esc(yes)}</button></div></form>`;
    let answer = null;
    box.querySelector("[type=button]").addEventListener("click", () => box.close());
    box.addEventListener("cancel", (event) => { if (box.querySelector("[aria-busy]")) event.preventDefault(); });
    box.querySelector("form").addEventListener("submit", async (event) => {
      event.preventDefault();
      const error = box.querySelector(".form-error");
      error.hidden = true;
      const result = await work();
      if (result?.ok) { answer = result; box.close(); return; }
      error.textContent = result?.error || "That did not work. Please try again.";
      error.hidden = false;
    });
    box.addEventListener("close", () => resolve(answer));
    document.body.append(box);
    box.showModal();
  });

  // The page draws itself again with the new state, then says what was done.
  const NEWS = "roadna:done";
  const reload = (text = "") => { try { sessionStorage.setItem(NEWS, text); } catch { /* the page still reloads */ } location.reload(); };
  try { const text = sessionStorage.getItem(NEWS); sessionStorage.removeItem(NEWS); if (text) setTimeout(() => toast(text)); } catch { /* no storage, no message */ }

  return { post, sending, toast, esc, ask, reload };
})();

// A report or job number (RN-2026-0001, WO-2026-0007) never breaks over two lines, wherever it stands in a text. It is wrapped
// for the eye only: values, links, copied text and searches keep the plain number. Text a script writes later is covered too.
(() => {
  const NUMBER = /\b(?:RN|WO|VW)-\d{4}-\d+/, SKIP = "script, style, textarea, option, title, svg, rn-number";
  const wrap = (text) => {
    const box = text.parentElement;
    if (!box || !NUMBER.test(text.data) || box.closest(SKIP)) return;
    const parts = text.data.split(/(\b(?:RN|WO|VW)-\d{4}-\d+)/).filter(Boolean).map((part) => {
      if (!NUMBER.test(part)) return part;
      return Object.assign(document.createElement("rn-number"), { textContent: part });
    });
    // In a flex or grid box a text is one item, so it has to stay one.
    if (parts.length > 1 && /flex|grid/.test(getComputedStyle(box).display)) {
      const one = document.createElement("rn-text");
      one.append(...parts);
      text.replaceWith(one);
    } else text.replaceWith(...parts);
  };
  const look = (node) => {
    if (node.nodeType === Node.TEXT_NODE) { wrap(node); return; }
    if (node.nodeType !== Node.ELEMENT_NODE || !/(RN|WO|VW)-\d/.test(node.textContent)) return;   // no \b here: a title and a number in two tags touch each other
    const walker = document.createTreeWalker(node, NodeFilter.SHOW_TEXT), found = [];
    while (walker.nextNode()) found.push(walker.currentNode);
    found.forEach(wrap);
  };
  look(document.body);
  new MutationObserver((changes) => changes.forEach((c) => (c.type === "characterData" ? wrap(c.target) : c.addedNodes.forEach(look))))
    .observe(document.body, { childList: true, characterData: true, subtree: true });
})();
