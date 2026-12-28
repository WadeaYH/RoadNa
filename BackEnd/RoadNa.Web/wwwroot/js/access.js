"use strict";

// Who can open which screen (the plan from the RoadNa workflow page). The preview has no real sign-in:
// logging in picks a role and remembers it in this tab only (window.name, no storage, nothing sent).
// With no role chosen every screen stays open, so the preview can still be explored freely.
// ASP.NET will replace this with real account permissions checked on the server.
(() => {
  const FULL = "full", VIEW = "view";
  const ROLES = {
    resident: { label: "Resident", home: "/resident/home" },
    reviewer: { label: "Reviewer", home: "/admin/review-assign", person: ["Hala Bani Yaseen", "Report reviewer", "HB"] },
    team_member: { label: "Team member", home: "/team/today" },
    team_leader: { label: "Team leader", home: "/team/today" },
    supervisor: { label: "Supervisor", home: "/admin/check-work", person: ["Eng. Rana Al-Khatib", "Roads supervisor", "RK"] },
    manager: { label: "Manager", home: "/admin/dashboard", person: ["Eng. Sami Al-Zoubi", "Operations manager", "SZ"] },
    admin: { label: "Super admin", home: "/admin/municipalities", person: ["Dana Qasem", "Super admin", "DQ"] },
  };
  // Screens not listed here (landing, public map, help, account steps) are open to everyone.
  // Each role does its own step of the flow; the others may look (VIEW) but not act.
  const ACCESS = {
    "resident/home": { resident: FULL },
    "resident/create-report": { resident: FULL },
    "resident/report-submitted": { resident: FULL },
    "resident/my-reports": { resident: FULL },
    "resident/report-details": { resident: FULL },
    "resident/notifications": { resident: FULL },
    "resident/profile": { resident: FULL },
    "resident/community": { resident: FULL, manager: VIEW, admin: VIEW },
    "team/tasks": { team_member: FULL, team_leader: FULL, supervisor: VIEW, manager: VIEW, admin: VIEW },
    "team/task": { team_member: FULL, team_leader: FULL, supervisor: VIEW, manager: VIEW, admin: VIEW },
    "team/today": { team_member: FULL, team_leader: FULL, supervisor: VIEW, manager: VIEW, admin: VIEW },
    "team/crew": { team_member: FULL, team_leader: FULL, supervisor: VIEW, manager: VIEW, admin: VIEW },
    "team/vehicle": { team_member: FULL, team_leader: FULL },
    "team/profile": { team_member: FULL, team_leader: FULL },
    "admin/work-board": { reviewer: FULL, supervisor: FULL, manager: FULL, admin: FULL }, // only reading here
    "admin/review-assign": { reviewer: FULL, supervisor: VIEW, manager: VIEW, admin: FULL },
    "admin/check-work": { supervisor: FULL, manager: VIEW, admin: FULL },
    "admin/ops-map": { reviewer: FULL, supervisor: FULL, manager: FULL, admin: FULL },
    "admin/dashboard": { supervisor: VIEW, manager: FULL, admin: FULL },
    "admin/sla-orders": { supervisor: FULL, manager: FULL, admin: FULL },
    "admin/heatmap": { manager: FULL, admin: FULL },
    "admin/community": { manager: FULL, admin: FULL },
    "admin/accounts": { admin: FULL },
    "admin/crews": { supervisor: FULL, manager: FULL, admin: FULL },
    "admin/people": { supervisor: FULL, manager: FULL, admin: FULL },
    "admin/vehicles": { supervisor: FULL, manager: FULL, admin: FULL }, // a supervisor's page has no forms
    "admin/shifts": { supervisor: FULL, manager: FULL, admin: FULL }, // a supervisor's page has nothing to press
    "admin/ai-documents": { admin: FULL },
    "resident/volunteer": { resident: FULL, manager: VIEW, admin: VIEW },
    "admin/volunteers": { manager: FULL, supervisor: VIEW, reviewer: VIEW, admin: FULL },
    "admin/finance": { manager: FULL, admin: FULL },
    "admin/archive": { supervisor: FULL, manager: FULL, reviewer: FULL, admin: FULL }, // only reading here
    "admin/municipalities": { admin: FULL },
    "admin/city": { manager: FULL, reviewer: FULL, admin: FULL },
    "admin/ai": { reviewer: FULL, supervisor: FULL, manager: FULL, admin: FULL }, // each person sees only their own chats
    "team/ai": { team_member: FULL, team_leader: FULL },
    "admin/live-map": { manager: FULL, reviewer: FULL, admin: FULL },
  };
  // The staff menu lists only each role's own screens (staff-menu.js hides the rest). View-only screens open from links
  // inside the work (a map card, a dashboard row) and show the View only bar.
  const NAV = {
    reviewer: ["admin/work-board", "admin/review-assign", "admin/ops-map", "admin/live-map", "admin/city", "admin/ai", "public/public-map"],
    supervisor: ["admin/work-board", "admin/check-work", "admin/ops-map", "admin/crews", "admin/people", "admin/vehicles", "admin/shifts", "team/tasks", "admin/sla-orders", "admin/archive", "admin/ai", "public/public-map"],
    manager: ["admin/dashboard", "admin/work-board", "admin/ops-map", "admin/live-map", "admin/city", "admin/sla-orders", "admin/heatmap", "admin/community", "admin/volunteers", "admin/finance", "admin/archive", "admin/crews", "admin/people", "admin/vehicles", "admin/shifts", "admin/ai", "public/public-map"],
    // The super admin runs the platform: every admin screen, acting as the municipality chosen in the sidebar ("Working in")
    admin: ["admin/dashboard", "admin/work-board", "admin/ops-map", "admin/live-map", "admin/city", "admin/review-assign", "admin/check-work", "admin/community", "admin/sla-orders", "admin/heatmap", "admin/volunteers", "admin/finance", "admin/archive", "admin/crews", "admin/people", "admin/vehicles", "admin/shifts", "team/tasks", "admin/municipalities", "admin/accounts", "admin/ai-documents", "admin/ai", "public/public-map"],
  };
  const PREFIX = "roadna-role:";
  const CITY_ROLES = ["manager", "reviewer", "admin"];
  // A page is named by its package and folder, e.g. "admin/community" (pages/admin/community/community.html).
  // Works for the static preview (pages/admin/community/community.html) and the MVC routes (/admin/community).
  const folderOf = (href) => { try { const p = new URL(href, location.href).pathname.split("/").filter(Boolean); if (p.length && p[p.length - 1].endsWith(".html")) return p.length >= 3 ? p.slice(-3, -1).join("/") : ""; return p.slice(0, 2).join("/"); /* /resident/report-details/12 is the same screen as /resident/report-details */ } catch { return ""; } };
  // Signed in: the server puts the person's role in <meta name="roadna-role"> and it wins over the preview role.
  const serverRole = document.querySelector('meta[name="roadna-role"]')?.content || null;
  const getRole = () => { if (serverRole && ROLES[serverRole]) return serverRole; const m = (window.name || "").match(/(?:^|;)roadna-role:([a-z_]+)/); return m && ROLES[m[1]] ? m[1] : null; };
  // Changing role also forgets the municipality the super admin was acting as
  const setRole = (role) => { window.name = role && ROLES[role] ? PREFIX + role : ""; };
  // The super admin works inside the city chosen in the sidebar: every admin screen is theirs to use; resident and crew screens are view only.
  // The other roles get what ACCESS gives them.
  const ADMIN_CAN_CHANGE = ["admin/accounts", "admin/municipalities", "admin/ai-documents"];
  const level = (screen, role) => (!role || !ACCESS[screen] ? FULL : role === "admin" ? (screen.startsWith("admin/") ? FULL : VIEW) : ACCESS[screen][role] || null);
  const rolesFor = (screen) => Object.keys(ACCESS[screen] || {}).map((r) => ROLES[r].label);

  window.RoadNaAccess = { ROLES, ACCESS, NAV, folderOf, get role() { return getRole(); }, set: setRole, clear: () => setRole(null), level, home: (role) => ROLES[role]?.home || "/public/landing" };

  // View-only: forms in the page and buttons marked data-action stay visible but cannot be used.
  // Filters, search, exports, maps and links elsewhere keep working: a list's own search form (data-list-form) only reads.
  // A capture-phase guard also covers buttons that screen scripts draw or re-enable later.
  const ACTIONS = "main form:not([data-list-form]) :is(button, input, select, textarea), [data-action]";
  // An action marked data-allow="supervisor" stays usable for that role (a supervisor may escalate from a screen they only view).
  const allowedFor = (el) => (el.closest("[data-allow]")?.dataset.allow || "").split(" ").includes(getRole());
  const lockActions = () => {
    document.documentElement.classList.add("is-view-only");
    const lock = (el) => {
      if (allowedFor(el)) return;
      if ("disabled" in el && el.tagName !== "LABEL" && el.tagName !== "A") el.disabled = true;
      el.setAttribute("aria-disabled", "true");
      el.title = "View only for your role";
    };
    document.querySelectorAll(ACTIONS).forEach(lock);
    const stop = (event) => {
      const target = event.target.closest?.(ACTIONS);
      if (target ? allowedFor(target) : event.target.closest?.("form[data-list-form]")) return;
      if (!target && !(event.type === "submit" && event.target.closest("main"))) return;
      event.preventDefault();
      event.stopImmediatePropagation();
      if (target) lock(target);
    };
    ["click", "submit", "change"].forEach((type) => document.addEventListener(type, stop, true));
  };

  const role = getRole();
  const screen = folderOf(location.href);
  if (screen === "account/login") return; // the login page clears the role and picks a new one
  document.addEventListener("DOMContentLoaded", () => {
    if (!role) return;
    const info = { ...ROLES[role] };
    const mine = level(screen, role);

    // Choosing City is remembered in this tab, so home leads back to the city.
    if (CITY_ROLES.includes(role) && /(?:^|;)roadna-view:city(?:;|$)/.test(window.name || "")) info.home = "/admin/city";

    // Navigation shows only what this role can open. The staff menu is filtered by staff-menu.js, before the first paint.
    document.querySelectorAll(".sidebar .nav-item[href], .res-nav a[href], .res-tabs a[href]").forEach((a) => {
      const target = folderOf(a.getAttribute("href"));
      if (ACCESS[target] && !level(target, role)) (a.closest("li") || a).hidden = true;
    });
    // Crew screens opened by staff: the server decided who may look, and drew the View only bar itself.
    if (document.querySelector(".crew-staff")) return;

    // The console header names the person signed in for this role.
    const chipEl = document.querySelector(".role-chip");
    if (chipEl && info.person && !serverRole) {
      const [who, title, initials] = info.person;
      const strong = document.createElement("strong");
      strong.textContent = who;
      chipEl.replaceChildren(strong, title);
      const avatar = chipEl.nextElementSibling;
      if (avatar?.classList.contains("avatar")) avatar.textContent = initials;
    }

    // A small reminder of the preview role, with a way to change it. Not shown to a signed-in person: their role is real.
    if (!serverRole) {
      const chip = document.createElement("a");
      chip.className = "role-pill";
      chip.href = "/account/login";
      chip.textContent = `Preview role: ${info.label} · change`;
      document.body.append(chip);
    }

    if (mine === VIEW && document.querySelector(".look-only, .team-jobs")) lockActions(); // the page says itself who can act
    else if (mine === VIEW) {
      const bar = document.createElement("p");
      bar.className = "view-only";
      bar.setAttribute("role", "status");
      bar.textContent = `View only for the ${info.label.toLowerCase()} role. Actions on this screen belong to other roles. `;
      const back = document.createElement("a");
      back.href = info.home;
      back.textContent = "Back to my work";
      bar.append(back);
      document.body.prepend(bar);
      lockActions();
    }
    if (!mine) {
      const gate = document.createElement("section");
      gate.className = "access-gate";
      gate.setAttribute("role", "alertdialog");
      gate.setAttribute("aria-modal", "true");
      gate.setAttribute("aria-labelledby", "gate-title");
      const h = document.createElement("h1");
      h.id = "gate-title";
      h.textContent = "This screen is not part of your role";
      const p = document.createElement("p");
      p.textContent = `You are ${serverRole ? "signed in" : "previewing"} as ${info.label.toLowerCase()}. This screen is for ${rolesFor(screen).join(", ").toLowerCase()}.`;
      const actions = document.createElement("div");
      actions.className = "access-gate__actions";
      const home = document.createElement("a");
      home.className = "btn btn--primary";
      home.href = info.home;
      home.textContent = "Go to my home screen";
      const change = document.createElement("a");
      change.className = "btn btn--outline";
      change.href = serverRole ? "/account/logout" : "/account/login";
      change.textContent = serverRole ? "Sign out" : "Change role";
      actions.append(home, change);
      gate.append(h, p, actions);
      document.body.append(gate);
      [...document.body.children].forEach((n) => { if (n !== gate && n.tagName !== "SCRIPT") n.inert = true; });
      home.focus();
    }
  });
})();
