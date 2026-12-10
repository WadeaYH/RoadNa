# RoadNa JO: project handoff

**Last full scan:** 2026-11-23, by Claude (Opus 5.5 / Sonnet 5.5 sessions). Read this whole file before you do anything.

---

## 0. How to use this file (instructions for the next AI chat session)

You are picking up a project another AI session was working on. This file is the shared memory between sessions. Follow these rules.

1. **Read it all first**, then look at the real files before trusting a detail here. Anything that says "built" was checked on the date shown, but code moves on.
2. **Record everything you do in this same file.** Go to **section 16 (Session log)** and add a new section at the bottom for your session, using the template there. Do this as you work and at the end. Do not delete or rewrite earlier session entries; add to them only to correct a mistake, and say so. If you change a fact in sections 1–15 (a count, a path, a status), update it too.
3. If you finish something that is on the "remaining" list (section 13), tick it there and point to your log entry.
4. If you find this file is wrong, fix it and say what you fixed in your log entry.
5. Keep the file useful: short sentences, exact paths, exact commands.

### The owner's working rules (they apply to you)

- **Ask before you decide.** When a choice is the owner's (design direction, scope, a trade-off), ask through a popup question card (`AskUserQuestion` in Claude Code), mark your recommended option, and batch up to 4 questions. Never decide silently. The owner often answers with their own words that refine the options, so read answers closely.
- **Simple first.** The owner is one developer. Build the smallest working version of the basic flow. Offer extras as "later", never as requirements.
- **No git actions.** Do not commit, branch or push. The owner does git ("I don't want you to push it, you are a contributor"). If you ever prepare a commit message, it carries no Co-Authored-By line.
- **Never delete files.** Move them to an `archive/` folder instead (the project has `FrontEnd/archive/` and `DataBase/archive/`).
- **Use the design skills** on design work (`design-taste-frontend` first; `web-design-guidelines` and `redesign-existing-projects` also helped). Load the skill at the start of a design part, state its one-line read (RoadNa = trust-first public-sector design, restrained), and run its checks.
- **Keep turns fast.** Do the work, verify it, report briefly with exact file links. Explain in plain words; the owner reads English and Arabic. Arabic explanations are welcome when the owner asks.
- **Notes live here now.** An older memory rule said "no new .md files in the repo". The owner explicitly asked for this handoff file, so this one file is the exception. Do not create other planning `.md` files.
- **Verify in a browser** when a change shows on screen (see section 12 for how), and run `node tools/check.mjs` in `FrontEnd/` after frontend changes.

---

## 1. What RoadNa JO is

A municipal issue-reporting platform for Jordan, first for Greater Irbid Municipality and designed for all 12 cities. Residents report problems (potholes, lights, bins, drains), the municipality reviews them with AI help and assigns a field team, the team fixes them with before/after photos, a supervisor checks the work, and managers watch crews, deadlines, community votes, volunteer help and money.

**Where the project is today:** a complete, clickable **frontend preview** (34 screens, sample data, no backend) that now **lives in an ASP.NET Core MVC project** (.NET 10, Areas per role, shared layouts and partials; `FrontEnd/` stays as the design reference) which only serves those screens for now, plus the **whole database** (SQL Server, EF Core: 43 tables, 7 views, 9 migrations, third normal form, checked against the design). The **AI service** exists as a separate Python prototype that is not connected.

Product name: **RoadNa JO** (the Figma mockups say "CivicPulse"; ignore that name). Logo: the letter R drawn as a road (teal tile favicon; in the UI a wordmark `R` glyph + "oadNa" + a small raised "JO").

---

## 2. Repository map

Root: `C:\Users\user\Desktop\Master Piece\RoadNa` (git repo, branch `main`, remote `WadeaYH/RoadNa` on GitHub). The parent folder `Master Piece` holds only `RoadNa/`, `.claude/` (local tooling and skills) and `.agents/`.

| Path | What it is | State |
|---|---|---|
| `FrontEnd/` | The whole app as static HTML, CSS, JS. The design reference; **no longer copied into the .NET project** (the export script is archived) | Built |
| `BackEnd/RoadNa.Web/` | ASP.NET Core MVC, .NET 10. **Where screens are now edited.** Areas Admin/Resident/Team, layouts, 43 entities, 9 migrations | Structure done, data still sample |
| `DataBase/` | The database design site (ER diagram, schema diagram, tables, SQL script, rules), all drawn from `database-data.js`. The EF model is generated from it and matches it | Built |
| `AIService/` | **The Python AI service** (FastAPI, built in Session 9): `app/`, `data/<municipalityId>/` documents, `tests/`, `requirements.txt`, `README.md`. `AI-Models/smart-city-ai/` is the older prototype (not connected); `AI-Models/Neomotron/` is empty | Built and tested (83 tests); needs `ANTHROPIC_API_KEY` for real model answers |
| `RoadNa.slnx` | Solution file, references `BackEnd/RoadNa.Web` | |
| `design-references/`, `FrontEnd/design-references/` | Third-party clones (the root one has its own `.git`); git-ignored; ignore them | |
| `.verification/`, `.claude/` | Local screenshots and tooling; git-ignored | |
| `BackEnd/archive/` | Old generated views and controllers from before the Areas restructure (reference only) | Archive |
| `README.md` | Short root readme (partly out of date: says BackEnd is "to build") | Stale |
| `PROJECT-HANDOFF.md` | This file | |

**Git state on 2026-11-23:** the last commits are "Stop tracking local tooling folders" and "Split the project into FrontEnd, BackEnd, AIService and DataBase". About **114 paths changed since** (checked again in Session 1) are uncommitted (volunteer work, City mode, live map, Inter font, 12 cities, 3NF database, MVC project, backend structure). The owner commits and pushes.

---

## 3. Roles, the main flow and the rules the owner defined

### Roles (7)
`resident`, `reviewer`, `team_member`, `team_leader`, `supervisor`, `manager`, `admin` (super admin). In the preview the role is picked on the login page and kept in `window.name` (see section 5.4). Each role has its own sidebar of only its own screens.

### The main flow (owner's own, 2026-10-14; build exactly this)
1. A citizen submits a report (4-step wizard: photo, place, details, send; **never anonymous**).
2. AI analyses, classifies and prioritises it (advice only; one-click AI acceptance was **not** accepted).
3. The municipality reviews it (reviewer): confirm type and priority, merge duplicates, reject with a reason.
4. A maintenance team is assigned. If no team is free, the report waits in the visible **Waiting for a team** list.
5. The team receives the task, 6. travels (**On my way**), 7. confirms arrival (**I've arrived**), 8. works (**Start work**; locked until there is a before photo).
9. The team uploads notes and before/after photos. 10. The **team leader** submits (members cannot).
11. The supervisor verifies (compares photos, short checklist). 12. Approved: the report closes and goes to the archive. 13. Rejected: AI reassessment, then rework, then verified again. A second send-back also escalates to the manager.
Residents see only **Received → In progress → Fixed**, or **Rejected** with a reason. Steps 5–10 are staff-only. No live GPS tracking was required for the team pages (the manager's live map is separate and simulated).

### Community flow
Municipality publishes a proposal with an end date → residents vote (one vote per account, changeable until it closes) → results show only after closing → the municipality reviews results and posts a decision (go ahead / not now / change plan). A "go ahead" can lead straight to creating a report or posting a volunteer ad.

### Volunteer work (replaced donations on 2026-11-06; nothing involves money)
A resident becomes available after reading the policy to the end, ticking agree, and signing with a pen on screen (or typing their name). A new policy version means everyone signs again. A city posts volunteer **ads** (work or resources) that residents of **every** city can see; a resident applies, the posting city accepts or declines. A resident can also **offer** free help (work or resources) to their **own** city, whose manager accepts it (linking it to an ad or a report) or declines it with a reason. Finance shows volunteer help valued at a crew rate (10 JOD/hour in the preview).

### Other decisions
- **Each city is one municipality** (12 cities, one per governorate). The boundary used on maps is the **governorate** outline from OpenStreetMap. OpenStreetMap has no real municipal boundaries for Jordan; the official ones belong to the Ministry of Local Administration. Smaller municipalities inside a city are ignored.
- A municipality sees only its own crews, reports and people (`municipality_id` foreign key). The super admin belongs to no city and can act as any.
- Working week is Sunday–Thursday (from the earlier Command City cycle notes; not enforced anywhere yet).
- Arabic: only layout direction is previewed; copy is English. A full Arabic content review is future work.
- Superseded and **not** to be built: the complex Flow 01 governance (access requests, four-eyes approval, on-call rotas, two SLA clocks, calendars, permission catalogue) and the old Command City 3D map. Their notes are in `FrontEnd/archive/notes/` for ideas only.

---

## 4. How to run, check and test

All commands from `C:\Users\user\Desktop\Master Piece\RoadNa` unless noted.

| Task | Command |
|---|---|
| Run the static frontend | `cd FrontEnd` then `node tools/serve.mjs` → http://127.0.0.1:4173 (screen directory at `/`, database site at `/database/`) |
| Share on the local network | `cd FrontEnd` then `npm run share` (prints addresses for phones) |
| Check the frontend | `cd FrontEnd` then `node tools/check.mjs` → must print `PASS: 34 pages …` |
| Run the AI service | `cd AIService` then `.\.venv\Scripts\python -m uvicorn app.main:app --port 8000` (first time: `py -3.12 -m venv .venv`, `.\.venv\Scripts\python -m pip install -r requirements.txt`, copy `.env.example` to `.env`). Test: `.\.venv\Scripts\python -m pytest -q` |
| Run the .NET app | `dotnet run --project BackEnd/RoadNa.Web --urls http://localhost:5180` |
| ~~Regenerate the MVC views from the frontend~~ | **Retired.** The script is in `FrontEnd/archive/tools/export-mvc.mjs`; running it would overwrite the hand-built views |
| Add a migration | `cd BackEnd/RoadNa.Web` then `dotnet ef migrations add <Name>` (apply with `dotnet ef database update` or just start the app in Development) |
| Database site (no server) | open `DataBase/database.html` |
| Health check | http://localhost:5180/health (JSON; 503 when the database is unreachable) |

Notes:
- Run `dotnet run` from the `RoadNa` folder or the paths are wrong ("provided file path does not exist"). From inside `BackEnd/RoadNa.Web` use `dotnet run --urls http://localhost:5180`.
- If the build says a file is locked by `RoadNa.Web`, a copy is still running: stop it (Ctrl+C) and run again.
- Visual Studio uses `launchSettings.json` (http://localhost:5197, https 7117); `dotnet run` with `--urls` uses 5180.
- Claude Code preview launch configs live in `.claude/launch.json` (git-ignored): `roadna-static` (port 4173) and `roadna-mvc` (port 5180).
- `.env` is required for the .NET app (section 8.2). The real connection string uses `Server=localhost` (a full SQL Server), **not** LocalDB; check the database with `sqlcmd -S localhost -d RoadNa -E`.

---

## 5. The frontend (FrontEnd/)

### 5.1 Hard rules (enforced by `tools/check.mjs`)
- Plain HTML, CSS and JS. No framework, no build step, no npm packages.
- Layout: `pages/<group>/<name>/<name>.html|.css|.js` plus an optional `assets/` folder. Groups: `public`, `account`, `resident`, `team`, `admin`. One of each file per page.
- **No inline CSS or JS**: no `<style>`, no `style=""`, no inline `<script>` code, no `on…=""` handlers.
- **No storage and no network calls** in page and shared code (no `localStorage`, `fetch`, `XMLHttpRequest`). Files in `shared/vendor/` are exempt (map libraries load their own tiles). The only network traffic is map tiles.
- Links, assets and anchors must resolve; page links written inside JS are checked too.
- The check is skipped for `shared/vendor/`.

### 5.2 Look and feel
- **Font:** Inter everywhere (one variable file `shared/fonts/inter-latin.woff2`). Headings and body both use it. Old Public Sans and Space Grotesk files are in `FrontEnd/archive/old-fonts/`.
- **Colours** (tokens in `shared/base.css`): `--teal #0e7c86`, `--teal-deep #00626a`, `--amber #d97706`, `--green #006445`, `--red #ba1a1a`, `--orange #ea580c`, `--blue #2878a8`, `--bg #f4f9f8`, `--text #181c20`, `--muted #4f605f`, `--ink-strong #12302f`. The dark map views use their own dark palette.
- Sentence case for all UI text. Teal-tinted shadows, `text-wrap: balance`, tabular numbers, visible focus rings, skip links, reduced-motion support everywhere. Street-style scrollbar (a car) on all pages. Landing page has a scroll-driven 3D city story (the CityWorld engine).
- Resident screens use a slim top bar and phone bottom tabs; staff screens use the "sign" sidebar; the account screens use a big street-scene login/register.

### 5.3 Pages (34). Who uses them and what they hold

| Route (MVC) | Page | Notes |
|---|---|---|
| `/` , `/public/landing` | Landing | Scroll story, nav (Why RoadNa, How it works, Community, Public reports), destination cards |
| `/public/public-map` | Public reports map | Leaflet map of Jordan, no names |
| `/public/help` | Help and policies | Target of footer/legal links |
| `/account/login` | Login | Resident / Municipal staff, demo roles; `?registered=1`, `?next=vote`, `?signed-out`, `?switch` |
| `/account/register` | Register | Two short steps |
| `/account/forgot-password`, `check-email`, `reset-password`, `password-updated` | Recovery flow | Shared `account.css`/`account.js` |
| `/resident/home` | Resident home | Cards, 3-step status, map |
| `/resident/create-report` | Report an issue | 4-step wizard, category auto-suggested |
| `/resident/report-submitted`, `my-reports`, `report-details` | Report pages | `report-details?id=RN-2025-0398` edit/withdraw; `?id=…0344` rate or reopen; `…0288` rejected |
| `/resident/notifications`, `profile`, `community`, `volunteer` | Resident extras | Volunteer has `?tab=mine`, signing dialog with canvas pen |
| `/team/tasks`, `/team/task` | Field team | `?as=leader|member`; one-tap steps, photos, notes, "Can't finish" |
| `/admin/dashboard` | Manager dashboard | KPIs, AI summary, **Escalated to you** |
| `/admin/review-assign` | Reviewer | Tabs To review / Waiting / Returned; merge; add report (`?add=`) |
| `/admin/check-work` | Supervisor | Compare photos, approve or send back |
| `/admin/sla-orders` | SLA and work orders | Escalate, Reassign |
| `/admin/ops-map` | Operations map | Leaflet 2D map, live simulation, replay from 06:00 |
| `/admin/heatmap` | Heatmap | Filters, forecast |
| `/admin/community` | Proposals (staff) | Publish, results, post decision |
| `/admin/volunteers` | Volunteer work (manager) | Tabs Ads, Offers, Volunteers, Policy; `?tab=`, `?title=` |
| `/admin/finance` | Finance (manager) | Spend vs plan, budget by department, forecast, volunteer value, AI summary |
| `/admin/archive` | Archive | Searchable closed reports |
| `/admin/accounts` | Accounts and teams (super admin) | Roles, teams, departments, handover when turning off a leader |
| `/admin/municipalities` | Municipalities (super admin) | 12 cities on a map, "Act as" |
| `/admin/city` | **City mode** (manager) | 3D model city as dashboard + navigation; see 5.6 |
| `/admin/live-map` | **Live map** (manager) | Dark 3D real map; see 5.7 |

Also: `/directory` (the screen index, `FrontEnd/index.html`) and `/not-found` (`404.html`).

### 5.4 Roles, access and preview state (`shared/access.js`)
- Role kept in `window.name` as `roadna-role:<role>`. Municipality (super admin acting as) as `roadna-muni:<key>`. City-mode choice as `roadna-view:city`. Separated by `;`. No storage.
- `ACCESS` maps a screen ("group/name") to FULL or VIEW per role; no role chosen = everything open. The super admin is FULL everywhere. View-only screens show a banner and lock actions (`data-action`, forms; `data-allow="supervisor"` lets a role through). A screen outside the role shows a gate with a link home.
- `NAV` per role orders and filters the sidebar. Brand and bell go to the role's home.
- Role homes: resident → `/resident/home`; reviewer → `/admin/review-assign`; team → `/team/tasks`; supervisor → `/admin/check-work`; manager → `/admin/dashboard`; admin → `/admin/municipalities`.
- A **Classic | City | Map** switch is injected at the top of the manager's sidebar (`CITY_ROLES = ["manager"]`).
- `folderOf()` (and similar code in `tenants.js`, `ai-chat.js`) reads the screen name from **both** URL styles: the static `pages/admin/community/community.html` and the MVC route `/admin/community`. Keep that working.

### 5.5 Shared files (`FrontEnd/shared/`)

| File | Global | Purpose |
|---|---|---|
| `base.css`, `app.css`, `auth.css`, `account.css`, `resident.css`, `team.css`, `community.css`, `ops.css`, `map.css`, `directory.css`, `not-found.css` | | Tokens, components and layouts |
| `ui.js` | `RoadNaUI` | Menus, account menu, scroll effects, preview feedback; calls `RoadNaTenants.flush()` first |
| `access.js` | `RoadNaAccess` | Roles and access (above) |
| `tenants.js` | `RoadNaTenants` | The 12-city registry, "act as", and text/coordinate/ID localisation so every staff screen shows the chosen city's own sample data |
| `account.js` | `RoadNaAccount` | Form validation and the login/register scene |
| `ai-chat.js` | `RoadNaAI` | Manager's floating chat, answers from the sample data (finance, volunteer) |
| `ops-data.js`, `ops-metrics.js` | `RoadNaOps` | Reports, teams, statuses, simulated clock for the 2D ops map |
| `sample-work.js` | `RoadNaWork` | Work orders for the team and supervisor pages |
| `finance-data.js` | `RoadNaFinance` | Money sample data (Jan–Oct 2026, 5 departments) |
| `volunteer-data.js` | `RoadNaVolunteer` | Policy v2, 11 ads in 6 cities, offers, applicants |
| `live-data.js` | `RoadNaLiveData` | 12 municipalities with governorate boundaries, 11 crews, 24 reports, each with `municipality_id` |
| `live-routes.js` | `RoadNaLiveRoutes` | Stored OSRM road routes between every pair of stops, per city |
| `map.js` | `RoadNaMap` | Leaflet helper for all 2D maps |
| `cityworld/` | | Three.js (r180) 3D city engine used by the landing story and City mode (`engine`, `sim`, `overlay`, `world`…) |
| `buildings/*.geojson` | | Building footprints for the live map (irbid 14 MB, amman 5 MB, zarqa 2.7 MB) |
| `vendor/` | | Leaflet 1.9.4, MapLibre GL 4.7.1 + RTL text plugin, Three.js (all vendored locally) |
| `samples/*.svg`, `logo.svg`, `fonts/` | | Sample photos, favicon, Inter |

### 5.6 City mode (manager, `pages/admin/city`)
The 3D model city is the dashboard and the navigation. KPI strip and AI briefing float over it; each municipal building opens a side drawer with a short version of a classic page: City Hall (overview, escalations), Dispatch (review & assign), Crew Depot, Clock Tower (SLA), Data Observatory (heat), Community Centre (votes), Volunteer Centre, Treasury (finance), Records Office (archive), Map Centre. Report pins and crew tags sit on the streets; layers and a next-report button in the dock. **Glass pop-up forms** let the manager act: decide an escalation, assign a crew, log a problem (click a street), add a crew, extend an SLA order, post a vote decision, publish a proposal, post a volunteer ad, move budget, reopen a fixed report. Data comes from the cityworld simulation and the shared sample files. On phones or reduced motion it becomes a flat top-down view. Test hook: `window.RoadNaCity`.

### 5.7 Live map (manager, `pages/admin/live-map`)
Dark MapLibre 3D map (OpenFreeMap vector tiles, no key) with **black 3D buildings**, 3D crew vehicles (a model per type: patch truck, bucket truck, compactor, jetter; cones and a worker on site) driving **real roads** to real report locations. Click a crew or report for details, route, team, ETA. Manager actions: **send a crew** (now or after its job), reorder/add/remove stops, "Now", decide escalations; Escalated and Late chips; **Heat / Replay / Coverage** switches (the morning from 06:30 is pre-run). Each city sees only its own crews and reports inside its governorate boundary (mask + `within` filters + `maxBounds`); the manager is Irbid (ID 1); the super admin gets a city picker or "All of Jordan". Arabic labels use the RTL text plugin. Test hook: `window.RoadNaLive`.
Data limits: crews and routes exist for Irbid (6), Amman (3), Zarqa (2). Buildings: Irbid is the whole city (Overture Maps 2026-10-21, 62,241 buildings, estimated heights; some blocks in east Irbid are missing in every open dataset); Amman and Zarqa only near the crews' streets (Microsoft footprints); other cities none. Building files are loaded only for the city being viewed. Weak devices and phones may lag with the 14 MB Irbid file (see remaining work).

### 5.8 Multi-city data (super admin "act as")
`tenants.js` rewrites text, aria labels, `data-*` attributes and rows drawn later (MutationObserver), maps 11 Irbid places and about 40 people to each city's own, adds the city code to report IDs (RN-2025-0431 → ZA-2025-0431), and moves coordinates with `shift()`. When you add Irbid sample text, use names already in its dictionary or add new ones to `PLACES`/`PEOPLE`. Cities: Irbid, Amman, Zarqa, Aqaba (ASEZA), Salt, Madaba are "live"; Jerash, Ajloun, Mafraq, Karak, Tafilah, Ma'an are "setup" (cannot be acted as).

### 5.9 Archive and old docs (`FrontEnd/archive/`)
`city-world/` (old explorer, still served by `serve.mjs`), `landing-original/`, `checkpoints/`, `live-map-v1/`, `old-fonts/`, `removed-donations/` (donation screens and data), `notes/` (AUDIT-2026-10-13, CITYWORLD-HANDOFF, COMMAND-CITY-CYCLE and PROMPT, FLOW-01, REVIEW-2026-10-15). **`FrontEnd/README.md` is partly out of date** (says 27 screens, mentions `pages/docs/database`, Jerash setting up). Trust this file and the code over it.

---

## 6. Map data and licences

- 2D maps: Leaflet + OpenStreetMap tiles, locked to Jordan, open on Irbid. The free OSM tile service is for the preview only; production needs its own or a paid provider.
- Live map: OpenFreeMap vector tiles (OSM data), fonts from `tiles.openfreemap.org`. Buildings: Overture Maps (OSM + Microsoft ML footprints, ODbL) for Irbid; Microsoft Global ML Building Footprints (ODbL) for Amman and Zarqa. Routes: OSRM demo server, fetched once and stored. Boundaries: OSM relations (admin_level 4) via Nominatim, simplified.
- Attribution strings are in the map's attribution control; keep them.
- The scripts that built the data files were in a temporary session folder and are gone. To rebuild: Overture via DuckDB (`read_parquet('s3://overturemaps-us-west-2/release/2026-10-21.0/theme=buildings/type=building/*')` with a bbox filter), routes via `router.project-osrm.org/route/v1/driving/{lng},{lat};{lng},{lat}?overview=full&geometries=geojson`, boundaries via `nominatim.openstreetmap.org/lookup?osm_ids=R…&polygon_geojson=1`.

---

## 7. Database design (`DataBase/`)

A small website, opened at `DataBase/database.html` (or `/database/` while the frontend server runs; copied to `wwwroot/database/` in the MVC project). Everything on it (ER diagram, schema diagram, table list, SQL script, rules) is drawn from **one file: `DataBase/database-data.js`**. To change the design, edit only that file (tables, columns with flags `pk fk uq null now def1 def0`, relationships, layout, extra SQL).

**Target:** SQL Server. **Normalised to strict third normal form** (rewritten 2026-11-09): nothing is stored twice and nothing that can be worked out is stored; the script ends with views that give those figures back.

**46 tables, 288 columns, 92 relationships, 7 groups** (43 until 2026-12-08; `user_setting` and `report_flag` came in Session 3, `user_passkey` and the Identity columns of `app_user` in Session 4):
- **Cities, people and teams (15):** (`user_passkey`: one row per registered passkey, the credential id is the key so a passkey belongs to one account only) (`user_setting`: profile privacy and notification choices, one row per account; `app_user.home_area_id` is the profile's Home area) `municipality` (code, name, name_ar, status setup|live, boundary GEOGRAPHY, volunteer_hour_value), `depot`, `department`, `category` (shared by all cities), `department_category` (city × category → department), `area`, `app_user` (role column; super admin has no city), `staff_member` (department), `vehicle`, `team` (city through its department; one leader, one supervisor, ≤1 vehicle), `team_member`, `team_shift`, `vehicle_position` (GPS).
- **Resident reports (9):** `report`, `report_photo`, `report_flag` (traffic, pedestrians, school, night), `report_event` (history incl. review, rejection reason, closing), `comment`, `report_vote`, `report_follow`, `rating` (key = report_id; rater is the reporter), `reopen_request`.
- **Field work (8):** `work_order` (one open per report), `work_order_event` (each step with actor and time), `work_photo`, `work_note`, `work_check`, `deadline_extension`, `escalation`, `escalation_decision`.
- **Money and service levels (4):** `sla_target` (city × priority), `budget` (department × year), `work_cost`, `budget_transfer`.
- **Community votes (4):** `proposal`, `proposal_option`, `proposal_vote`, `proposal_decision`.
- **Volunteer work (5):** `volunteer_policy`, `volunteer_signature`, `volunteer_ad`, `volunteer_application` (with hours_given), `volunteer_offer`.
- **Messages (1):** `notification`.
- **Views (derived, not stored):** `vw_team_status`, `vw_work_order_due`, `vw_escalation_open`, `vw_proposal_status`, `vw_department_money`, `vw_volunteer_ad_places`, `vw_report_closed`.
- **Rules the schema guarantees:** one vote per account, one rating per report, one team per person, one open work order per report, one decision per proposal/escalation, one application per person per ad, one department per category per city, signature needs a pen image or typed name, stars 1–5, budget transfers between two different departments, status/priority columns have CHECK lists. Cross-table rules (a report lies inside its city boundary; a staff member's department is in their city; transfers stay inside one city) are meant to be checked when a row is saved.
- Status words: report stage `review, waiting, assigned, in_progress, checking, closed, rejected, merged, withdrawn`; work order `assigned, on_way, arrived, in_progress, checking, sent_back, returned, approved`; priority `low, medium, high, critical`.
- Resident-visible status is derived from `report.stage` (Received / In progress / Fixed / Rejected / Withdrawn); a merged duplicate shows the first report's status.
- **Session 3 (2026-12-08) added** `user_setting`, `report_flag` and `app_user.home_area_id` (migration `ProfileSettingsAndReportFlags`), because the profile, notifications and new-report screens needed them. SQL Server now has 45 tables and 7 views. Session 4 then added the Identity columns and `user_passkey` (migration `IdentityAndPasskeys`): SQL Server now has 46 tables and 7 views.
- **All 43 tables and the 7 views exist in SQL Server (before Session 3)** (EF Core migrations, 2026-11-23). The EF model is generated from `database-data.js`; names are `FK_<table>_<col>`, `UQ_<table>_<col>`, `CK_<table>_<col>`, plus the named indexes and CHECKs from `EXTRA_SQL`. All foreign keys are `ON DELETE NO ACTION` (Restrict). `reopen_request` is in the *reports* group in the design but points at `work_order`, so its migration is `FieldWorkTables`.
- **Design bug fixed 2026-11-23:** `UX_work_order_one_open` used `WHERE [status] NOT IN (...)`, which SQL Server rejects in a filtered index. It now says `WHERE [status] IN ('assigned','on_way','arrived','in_progress','checking','sent_back')` (same meaning). Fixed in `DataBase/database-data.js`, its copy in `wwwroot/database/`, the entity configuration and the migrations.
- Views are created by the `SqlViews` migration but are **not mapped as EF entities yet** (read them with raw SQL or add keyless entities later).
- The deck's database slide still says 30 tables / 69 relationships (see remaining work).

---

## 8. The ASP.NET Core MVC project (`BackEnd/RoadNa.Web`)

**Target framework:** .NET 10 (`net10.0`), SDK 10.0.403, Visual Studio 2026. **Packages:** DotNetEnv 3.2.0; EF Core SqlServer, Design, Tools 10.0.14; **EF Core SqlServer.NetTopologySuite 10.0.14** (for `municipality.boundary`, SQL GEOGRAPHY); Diagnostics.EntityFrameworkCore; System.Security.Cryptography.Pkcs 10.0.14 (pinned for a NuGet vulnerability warning).

### 8.1 Structure (the TenderSystem pattern; the owner asked for it on 2026-11-23)
```
BackEnd/RoadNa.Web/
  Program.cs                         .env, DbContext (+NetTopologySuite), options, slugify route constraint, MVC, area routes, Development: MigrateAsync + seed 12 cities
  Areas/
    _ViewImports.cshtml              imports for all area views (tag helpers are OFF on purpose, see below)
    Admin/{Controllers,Models,Views}      14 pages: Accounts, Archive, CheckWork, City, Community, Dashboard, Finance, Heatmap, LiveMap, Municipalities, OpsMap, ReviewAssign, SlaOrders, Volunteers
    Resident/{Controllers,Models,Views}   9 pages: Community, CreateReport, Home, MyReports, Notifications, Profile, ReportDetails, ReportSubmitted, Volunteer
    Team/{Controllers,Models,Views}       2 pages: Task, Tasks
      (each area: Views/_ViewStart.cshtml picks its layout; Views/<Page>/Index.cshtml; Controllers/<Page>Controller.cs with [Area] and Index())
  Controllers/  AccountController (6 screens), PublicController (Landing, PublicMap, Help), HomeController ("/", /directory, /not-found, /error), HealthController (/health)
  Views/        Account/, Public/, Home/, _ViewStart, _ViewImports, Shared/
  Views/Shared/ _Layout (base: head, skip link, icon sprite, body), _AdminLayout (sidebar shell), _ResidentLayout (top bar + bottom tabs; ViewData["Shell"]=false for the full-page "report submitted"), _TeamLayout, _AccountLayout, _PublicLayout, _MapLayout (full screen: City mode, Live map), _Icons (one SVG sprite, 107 symbols)
  Views/Shared/Sidebars/  _AdminSidebar, _ResidentTopBar, _ResidentTabs
  Models/, ViewModels/               empty (.gitkeep); a ViewModel per page comes with real data
  Data/  ApplicationDbContext.cs; Entities/ (43 classes); Configurations/ (43); DbSets/ (one partial file per group: Organisation, Reports, FieldWork, Money, Community, Volunteer, Messages); Seed/MunicipalitySeeder.cs
  Infrastructure/  IFeatureModule, Statuses.cs + Statuses.Values.cs (every CHECK word as a constant, e.g. Statuses.ReportStage.InProgress), SlugifyParameterTransformer, Options/
  Services/Health/DatabaseHealthService.cs
  Migrations/   InitialMunicipality, OrganisationTables, ReportTables, FieldWorkTables, MoneyTables, CommunityTables, VolunteerTables, MessageTables, SqlViews
  wwwroot/  css/ js/ lib/ images/ fonts/ data/ database/   (see 8.3)
```
- **Routes:** a page is `/<area>/<controller-in-dashes>`: `Areas/Admin/Controllers/CheckWorkController` answers `/admin/check-work`. `/admin`, `/resident`, `/team` open dashboard / home / tasks. `/` is the landing page, `/directory` the screen index, `/health` the database check. The same addresses as the old frontend, so every link inside the pages still works. Routes are in `Program.cs` (three `MapAreaControllerRoute` + one default); names are turned into dashes by `slugify`.
- **How a view works:** it sets `ViewData` (`Title`, `Description`, `ThemeColor`, `BodyClass`, `Active` = the highlighted sidebar link, optional `SkipTo`, `SkipText`, `SkipLink=false`, `Icons=false`, `Tenants=false`) and fills `@section Styles` (page CSS, map CSS), `@section Scripts` (page JS in the same order as before) and `@section AfterShell` (toasts, dialogs). The layouts add base/app CSS, `ui.js`, `access.js`, `tenants.js` in the original order. Two icons exist in two drawings (`i-add-circle`, `i-map`); the second drawing is `…--alt` and the resident/landing views use it.
- **Tag helpers are off** (`Views/_ViewImports.cshtml`, `Areas/_ViewImports.cshtml` have no `@addTagHelper`) because the form and select helpers add anti-forgery tokens to the preview's `<form method="dialog">` and double-encode `&amp;`. Layouts use `Html.PartialAsync`. Turn them on per view when a page becomes a real form.
- Views are full HTML (still `@@` for a literal `@`). Preview behaviour (`window.name` roles, `access.js`, `tenants.js`) is unchanged.

### 8.2 Settings (`.env`, copy from `.env.example`)
`DB_CONNECTION` (the current `.env` uses `Server=localhost;Database=RoadNa;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true`; `.env.example` still shows LocalDB), `PUBLIC_URL` (default `http://localhost:5180`), `UPLOAD_ROOT_PATH` (`App_Data/uploads`), `UPLOAD_MAX_MB` (10), `UPLOAD_ALLOWED_EXTENSIONS` (`.jpg,.jpeg,.png`), `AI_SERVICE_BASE_URL` (`http://localhost:8000`), `AI_SERVICE_MODEL`, `AI_SERVICE_API_KEY`, `AI_SERVICE_TIMEOUT_SECONDS` (60), `SMTP_ENABLED` (false), `SMTP_HOST/PORT/USER/PASSWORD/FROM/FROM_NAME`, `SEED_TEST_USERS` (true) and `SEED_TEST_PASSWORD` (not used until Identity exists). A real environment variable overrides the file. `.env` is never committed.

### 8.3 wwwroot (moved from `shared/` and `pages/` on 2026-11-23)
| Old (FrontEnd) | New (wwwroot) |
|---|---|
| `shared/*.css` | `css/*.css` (`base`, `app`, `auth`, `account`, `resident`, `team`, `community`, `ops`, `map`, `directory`, `not-found`) |
| `pages/<g>/<n>/<n>.css` | `css/<g>/<n>.css` |
| `shared/*.js` | `js/*.js` (`ui`, `access`, `tenants`, `account`, `ai-chat`, `map`) |
| `shared/{ops-data,ops-metrics,sample-work,finance-data,volunteer-data,live-data,live-routes}.js` | `js/data/*.js` (the sample data, replaced by services later) |
| `pages/<g>/<n>/<n>.js` | `js/<g>/<n>.js` |
| `shared/cityworld/` | `js/cityworld/` (its Three.js import became `../../lib/three/…`) |
| `pages/public/landing/city/story.js` | `js/public/landing/city/story.js` (landing.js imports `./landing/city/story.js`) |
| `shared/vendor/` | `lib/` (leaflet, maplibre, three) |
| `shared/buildings/*.geojson` | `data/buildings/` |
| `shared/fonts/`, `shared/samples/`, `shared/logo.svg`, `pages/<g>/<n>/assets/` | `fonts/`, `images/samples/`, `images/logo.svg`, `images/<g>/<n>/` |
| `DataBase/` site | `database/` (a plain copy; **no longer synced** — if you edit `DataBase/database-data.js`, copy the four files to `wwwroot/database/` by hand) |
Everything is addressed from the site root (`/css/…`, `/js/…`). `FrontEnd/` keeps its own `shared/` and `pages/` layout untouched and still runs standalone.

### 8.4 Verified on 2026-11-23 (Session 2, see log)
Build 0 warnings/0 errors; all 37 addresses answer (34 pages + `/`, `/directory`, `/not-found`=404); every CSS/JS/image/module reference in the views and files resolves; the rendered body of all 34 pages is identical to the old views (whitespace aside) and the head lists the same CSS and JS in the same order; the browser showed no console errors on dashboard, City mode, Live map, resident home, landing, login and team tasks; `/health` reports 12 cities, 6 live. The database matches `database-data.js`: 43 tables, 266 columns (types, sizes, nullability), 88 foreign keys, 26 CHECK constraints, the 12 named indexes and 7 views.

## 9. AIService (`AIService/`)

`AI-Models/smart-city-ai/main.py` (about 980 lines) is a **FastAPI prototype**: `POST /detect` (a vision model reads the photo and returns structured evidence), `POST /analyze` (report validation: LLM signals + a deterministic calibrator that computes the final 0–1 confidence from image evidence, community votes and category floors; the LLM never sets confidence directly), `GET /health`. It calls NVIDIA's OpenAI-compatible API (`NVIDIA_API_KEY`, `NVIDIA_BASE_URL`, `NVIDIA_TEXT_MODEL`, `NVIDIA_IMAGE_MODEL`; default text model `meta/llama-3.1-8b-instruct`, image model a Nemotron). Dependencies: fastapi, uvicorn, httpx, python-dotenv, pydantic, openai. It has its own `.env` (git-ignored). It is **not connected** to the .NET app. `AI-Models/Neomotron/` is empty.
Where the frontend simulates AI today: review-assign (suggested type, priority, duplicates), check-work (reassessment note when sending back), dashboard summary, finance summary and the floating RoadNa AI chat (`ai-chat.js`, answers from `finance-data.js` and `volunteer-data.js`). The .NET side expects it at `AI_SERVICE_BASE_URL`.

**Python AI service, built in Session 9 (`AIService/app`, FastAPI):** answers the three calls above plus `GET /health`. Header `X-Api-Key` is checked against `AI_SERVICE_API_KEY` (empty = no check, warned). Layout: `llm/` (`LlmProvider` interface, `AnthropicProvider`, `FakeLlmProvider`), `rag/` (`HashingEmbedder`, in-memory `VectorIndex`, `DocumentStore`), `services/` (`ReportAnalyzer`, `Summarizer`, `ChatService`), `schemas.py`, `security.py`, `config.py`. Every answer has a plain rule-based plan B (keyword rules for reports, text from the figures for summaries, quoted passage for chat); the model's answer is used only when valid, and `/analyze-report` gives up on the model after 4 s. `/chat` refuses non-staff roles (403), filters passages by city (`data/<municipalityId>/` plus `data/shared/`; city 0 = shared only) and by role (file header `roles:`) **before** scoring, and does not call the model when nothing readable matches. Default model `claude-haiku-5-5` (small and fast; override with `AI_SERVICE_MODEL`), effort `low`. The files under `data/` are **sample policies**, to be replaced by each city's real ones. Embeddings are word-hashing (matches words, not meanings); swap in a neural embedder later through the `Embedder` interface. Run and settings: `AIService/README.md`.

---

## 10. Presentation deck and other artifacts

- **Deck** (private Slides artifact, 28 slides, Inter font): https://claude.ai/artifact/8jkjDUjdnevPcbUHmKDLru. Edited through the Artifact tool with local files `project/deck.json` + `project/slides/*.html` and images as uploaded assets (`/_blob/<id>`). It has the volunteer slides and screenshots retaken in Inter, but still **no City mode or Live map slide** and the database slide says 30/69 (now 43/88). `donate.html` and `funding.html` are orphan slide files not in the order. Keep it private.
- Workflow artifact (roles/access matrix source): https://claude.ai/artifact/GQ9UxcqYKSsp4c8jUfHe6h . Design-system audit artifact: https://claude.ai/artifact/5HnTrZt7yGbe1skpeybASi .
- **Figma** file `3zWfidyuAT7SUeZR03IaJ2` ("Orange_Design_Task", page `64:36`), 20 mockups and 20 wireframes (node IDs are in the Claude memory file `figma-roadna-node-map`). The Figma MCP monthly read quota was exhausted on 2026-10-06.
- Claude's per-user memory for this project lives in `C:\Users\user\.claude\projects\C--Users-user-Desktop-Master-Piece\memory\` (index `MEMORY.md`). It overlaps this file; this file is meant to be enough on its own.

---

## 11. Decisions already taken (do not re-ask)

- Basic flow only (section 3); keep it simple; defer richer options to "later".
- Strict 3NF, 43 tables (2026-11-09). No backend logic at first: pages and navigation (2026-11-09).
- 12 cities = 12 municipalities; governorate outline as boundary (2026-11-07).
- Volunteer work instead of donations; files archived, not deleted (2026-11-06).
- Reports can never be anonymous (2026-11-05).
- Inter as the single font (2026-11-06). Sentence case.
- Live map vehicles drawn larger than life; buildings black; Irbid buildings from Overture; other cities later.
- Manager-only City mode and Live map for now; ask before widening to other roles.
- The 3D CityWorld explorer was parked on 2026-11-02 (still used by the landing story and City mode).
- **MVC structure (2026-11-23):** like TenderSystem: Areas per role (Admin, Resident, Team), layouts and partials, `wwwroot` split into css/js/lib/images/data/fonts. Account, Public and Home stay as normal controllers. One controller per page, same addresses as before. `FrontEnd/` is the archived design reference; the export script is archived. Done in Session 2.
- **All 43 tables as EF entities** with one migration per group plus `SqlViews` (2026-11-23). Adding the NetTopologySuite package for the GEOGRAPHY column was my choice (the design file requires GEOGRAPHY); say so if the owner wants it handled differently.

---

## 12. Gotchas and how to verify

- **Browser verification (Claude Code desktop):** use the built-in browser pane tools (`preview_start` with a launch config, then `navigate`, `read_page`, `javascript_tool`). When the pane is hidden, `requestAnimationFrame` pauses and screenshots time out; drive the 3D engines with `engine.advance(seconds)` (cityworld) or measure instead of looking. The pane may block outside sites (map tiles) on new origins; a separate headless Edge over the DevTools protocol worked for screenshots (the helper script lived in a temp folder and is gone).
- Set the preview role for a test by setting `window.name = 'roadna-role:manager'` before navigating.
- SVG elements have no `.hidden`; use `toggleAttribute("hidden")` (database site).
- Leaflet heat gradients must live inside the map's own SVG.
- `html` + `grid` pitfalls: grid children with long text need `min-width: 0`; `.hidden` attribute needs `[hidden]{display:none}` to win over `display:grid`.
- A CSS rule `position: relative` on a MapLibre marker element breaks its placement (MapLibre positions markers with `position: absolute`); never set `position` on marker classes.
- Windows: Git Bash and PowerShell both available; use forward slashes in Bash. Python scripts that print Arabic need `PYTHONIOENCODING=utf8`.
- The old `screens/` folder layout is gone; older notes that cite `screens/...` are stale.
- `FrontEnd/shared/buildings/*.geojson` total about 22 MB; fine for the repo (each under 100 MB) but large for phones.
- Static preview only: `tools/serve.mjs` serves only `index.html`, `404.html`, `pages/`, `shared/`, `archive/city-world/` and `/database/`. After changing it, restart the server.
- The `.claude/` folders and `design-references/` are git-ignored on purpose.

---

## 13. What remains (prioritised)

### Next phase (parked by the owner on 2026-11-23, come back to it): Phase 3, Identity and roles
Goal: real sign-in replaces the preview role picker. Details are item A3 below; the steps in order:
1. Decide how Identity relates to the `app_user` table (extend it, or a separate Identity table linked by id). Ask the owner first.
2. Add ASP.NET Core Identity, the 7 roles (`resident`, `reviewer`, `team_member`, `team_leader`, `supervisor`, `manager`, `admin`); the super admin has no city.
3. Real login, register and password recovery behind the existing Account screens; seed one account per role in Development (`SEED_TEST_USERS`).
4. `[Authorize(Roles=…)]` on the three areas; role-aware layouts; retire `wwwroot/js/access.js` role switching.
5. Then A4 (city scoping from a claim, global query filters, server-side "act as").
Phases done so far: 1 = frontend preview, 2 = Areas structure and all 43 tables (Session 2).

**Backend phases agreed with the owner on 2026-12-08** (build in this order; one project, `RoadNa.Web`, feature folders; simple SOLID code and simple design patterns; at each phase tell the owner which tools were used and when Docker, RabbitMQ, Nginx or CI/CD could be applied, but do NOT add those tools until the owner says so):
- **Phase 1, recheck the database: DONE** (Session 3).
- **Phase 2, auth: DONE** (Session 4; passkey ceremony still to be tried on a real device). ASP.NET Core Identity mapped onto `app_user` (the single `role` column stays the source of the role; no AspNetRoles tables), password sign-in, lockout, reset, plus **passkeys / Face ID** (WebAuthn; one credential belongs to exactly one account; the owner wants this; real server-side face matching was not chosen), city scoping from the signed-in user, `[Authorize]` per area, test users seeded from `.env`.
- **Phase 3, repositories: DONE** (Session 5). Generic `IRepository<T>`, specific repositories for report, work order, team, notification, department, area, municipality, a unit of work, and 21 integration tests in `BackEnd/RoadNa.Tests`. The repositories for the Phase 5 areas (votes, volunteers, finance, SLA, vehicles) are added with their services.
- **Phase 4, services, report flow: DONE** (Session 6). Services only, not yet connected to controllers (Phase 6 does that, screen by screen). Keyless entities for the SQL views `vw_work_order_due` and `vw_team_status` are not done yet; they come with the dashboard and SLA figures in Phase 5.
- **Phase 5, the other services: DONE** (Session 7): community votes and decisions, report upvotes/comments/follows, volunteer policy/ads/offers, finance, SLA targets, dashboard figures and heatmap, vehicles and live positions. Services only; controllers are connected in Phase 6.
- **Phase 6, connect and finish:** part 1 DONE (Session 8): rules, AI client with fallback, uploads, resident core screens. Python AI service: **DONE** (Session 9, `AIService/`, RAG chat included). Part 2 next: staff and crew screens (review-assign, check-work, tasks, task), a chat box and summary cards on the staff screens that call `IAiAssistantService`, then the other screens.
- Code layout: `Data/Entities`, `Repositories/` (interface + EF class), `Services/` (business rules), `ViewModels/`; controllers thin (input, call a service, return a view); only repositories touch `DbContext`.

**A. Backend (the main work now)**
1. ~~Decide the MVC structure~~ **Done 2026-11-23** (Session 2): Areas, layouts, partials, new wwwroot, Models/ViewModels folders. Still to do inside it: a `Models`/`ViewModels` class per page as data arrives; consider `Areas/Shared` for pages two roles share.
2. ~~Add the other 42 tables~~ **Done 2026-11-23** (Session 2): entities, configurations, DbSets, 9 migrations, 7 views, status constants. Still to do: map the 7 views as keyless entities if needed; the cross-table rules the schema leaves to "when a row is saved" (a report lies inside its city boundary, a staff member's department is in their city, transfers stay in one city, a team's leader and members work in its department) belong in services.
3. **ASP.NET Core Identity + roles** (the 7 roles; the super admin has no city). Replace `wwwroot/js/access.js` with `[Authorize(Roles=…)]`, role layouts and real sign-in/register/recovery. `app_user` is a plain table from the design today (role column, no password hash); decide whether Identity extends it or sits beside it. Use `SEED_TEST_USERS` to create one account per role in Development.
4. **City scoping:** the user's municipality as a claim and EF Core global query filters, replacing `wwwroot/js/tenants.js`. The super admin's "act as" becomes a server-side switch.
5. **Replace sample data with the database** screen by screen (`wwwroot/js/data/*.js` goes away): reports, work orders, photos (uploads to `UPLOAD_ROOT_PATH`), notifications (+ SMTP when enabled), community votes, volunteer work, finance/SLA, ops map, accounts and teams. Controllers return ViewModels; JS pages that need live data get JSON endpoints. Seed the lookup data the screens need (categories, departments, depots, SLA targets).
6. **Connect the AIService** (classify and prioritise reports, rework reassessment, summaries, the RoadNa AI chat) through `AiServiceOptions`; add the missing pieces to the FastAPI prototype as needed.
7. **Live GPS:** `vehicle_position` feed replacing the simulation in `js/admin/live-map.js` (smooth movement, SignalR or polling).
8. Tests, validation on the server (HTML validation in the preview is only a presentation aid), logging, deployment, a paid or own map tile provider. Turn tag helpers on per view as pages become real forms.

**B. Map and data**
9. **Weak-device mode for the live map** (offered, not built): detect low memory/CPU/phone and load only the buildings near the crews (about 2 MB) or switch to 2D, with a "Full city" button. Longer term: vector map tiles (PMTiles) so all 12 cities can have full buildings.
10. Official **municipal boundaries** from the Ministry of Local Administration (or the Department of Lands and Survey) instead of governorate outlines; official building data to fill the missing blocks in east Irbid.
11. Crews, routes and buildings for Aqaba, Salt, Madaba and the other cities.
12. Not built from the ideas list: late-crew alerts (amber/red tags), live weather, day/night lights on the buildings, resident-facing "your crew is 4 min away" view.

**C. Frontend and content**
13. Arabic: full Arabic copy and RTL review (only direction is previewed today).
14. Real destinations for legal/help links; real-device checks of the 3D scenes.
15. Pages share no state in the static preview (a backend limit, solved by item 5).
16. Update `FrontEnd/README.md` and the root `README.md` (stale; `BackEnd/README.md` was rewritten in Session 2), and the deck (add City mode and Live map slides; update the database slide to 43/88; remove orphan donate/funding slide files if the owner agrees).

**D. Housekeeping**
17. The owner commits and pushes the uncommitted changes (the AI must not). The tree now also has the Areas restructure, 43 entities and 9 migrations on top of the ~114 paths noted earlier.

---

## 14. Key facts to keep in mind (quick reference)

- Report IDs look like `RN-2025-0431`; work orders `WO-2026-0118`; city code replaces `RN` per city (IR, AM, ZA, AQ, SA, MA, JE, AJ, MF, KA, TF, MN).
- 12 city codes and IDs in the live data: 1 Irbid, 2 Amman, 3 Zarqa, 4 Aqaba, 5 Salt, 6 Madaba, 7 Jerash, 8 Ajloun, 9 Mafraq, 10 Karak, 11 Tafilah, 12 Ma'an.
- Sample people: Eng. Sami Al-Zoubi (manager), Eng. Rana Al-Khatib (supervisor, Roads), Hala Bani Yaseen (reviewer), Dana Qasem (super admin), Omar Haddad (team leader), Lina (resident). Irbid places: Bayt Ras, Downtown, Al-Hashemi St, Al-Nuzha, Al-Andalus, Al-Manara, University St, Irbid Camp, Emaar Irbid Park, King Abdullah II Park, Yarmouk University.
- Targets: SLA examples used in screens: Critical 1 h respond / 4 h fix, High 4 h / 72 h, Medium 1 day / 7 days, Low 1 day / 14 days.
- Window globals for tests: `RoadNaCity`, `RoadNaLive`, `RoadNaAccess`, `RoadNaTenants`, `RoadNaOps`, `RoadNaFinance`, `RoadNaVolunteer`, `RoadNaLiveData`, `RoadNaLiveRoutes`, `RoadNaDB` (database site).

---

## 15. Glossary

- **Municipality:** a city on the platform (one per governorate). **Tenant:** the same thing in the frontend code (`tenants.js`).
- **Preview role:** the role picked on the login page in the static preview; real roles come from Identity later.
- **Escalation:** a supervisor sends a late or stuck work order to the manager. **Reopen:** a resident says a fix did not hold.
- **SLA:** the time a city promises to respond and to fix, per priority.
- **3NF:** third normal form; see section 7.
- **Overture / Microsoft footprints:** open building outline datasets used for the black 3D buildings.

---

## 16. Session log (append-only; add your own section at the bottom)

How to add an entry: copy the template, fill it in, and put it **after the last entry**. Write what you did in plain words with exact file paths, what you verified (and how), what you did not finish, and what the next session should do. Update the "remaining" list in section 13 if you completed or added items.

```
### Session N: <date>, <model>, <one-line title>
- Asked for: <the owner's request in a sentence>
- Did: <bullets with file paths>
- Verified: <how, and the result>
- Decisions made by the owner this session: <list, with the exact choice>
- Changed in sections 1–15 of this file: <what, or "nothing">
- Not finished / next: <list>
```

### Session 0: 2026-11-23, Claude, full project scan and this handoff file
- Asked for: a rescan of the whole project and a detailed summary file that another AI chat session can use, with instructions to log its own work here.
- Did: read the repo tree, git state, all backend files (Program.cs, Data, Infrastructure, Options, migrations, health), `.env.example`, the database design file, the frontend README and tools, `shared/*.js`, the 34 pages, the AIService prototype, and all 19 Claude memory files; wrote this file at `PROJECT-HANDOFF.md`.
- Verified: `node tools/check.mjs` in `FrontEnd/` printed `PASS: 34 pages …`; `dotnet build` of `BackEnd/RoadNa.Web` succeeded with 0 errors; page and table counts in this file come from the files themselves (43 tables in `database-data.js`, 34 page folders).
- Decisions made by the owner this session: none (all decisions in section 11 come from earlier sessions).
- Changed in sections 1–15: created them.
- Not finished / next: section 13, starting with the MVC structure decision (13.1) and the 42 remaining tables (13.2).

### Session 1: 2026-11-23, Claude (Sonnet 5.5), re-scan and check of this handoff
- Asked for: scan the project and the handoff file.
- Did: compared the handoff with the real files (folder layout, 34 page folders, controllers/views, backend files, `Program.cs`, csproj packages, `.env.example` keys, `database-data.js`, AIService endpoints, `.gitignore`, git state). No code was changed; only this file.
- Verified: `node tools/check.mjs` (in `FrontEnd/`) printed `PASS: 34 pages …`; `dotnet build BackEnd/RoadNa.Web` gave 0 warnings, 0 errors; `database-data.js` holds 43 tables, 266 columns, 88 relationships, 7 groups (matches section 7); pages by group are account 6, admin 14, public 3, resident 9, team 2 = 34; the backend has exactly the files listed in 8.1 (one entity, one migration `InitialMunicipality`); `main.py` has `POST /analyze`, `POST /detect`, `GET /health`; `Neomotron/` is empty. Not run this session: the .NET app and `/health` (needs LocalDB), browser checks.
- Decisions made by the owner this session: none.
- Changed in sections 1–15: the handoff was accurate. Small corrections: git now shows 114 changed paths (was about 113); `FrontEnd/design-references/` also exists next to the root one (both git-ignored); `DataBase/archive/` (holds `database-site-old.zip`) is git-ignored too, so it is not in the repo; the memory folder is now `C:\Users\user\.claude\projects\C--Users-user-Desktop-Master-Piece-RoadNa\memory\`.
- Not finished / next: nothing new. Stale docs confirmed: `FrontEnd/README.md` still says 27 screens, lists `pages/docs/` and "Jerash is still setting up", and links `REVIEW-2026-10-15.md`, which now lives in `FrontEnd/archive/notes/`; root `README.md` also stale (13.16). Next work is still 13.1 (ask the owner about the MVC structure) and 13.2 (the other 42 tables).

### Session 2: 2026-11-23, Claude (Sonnet 5.5), Areas structure and all 43 tables
- Asked for: "Areas, and do 1 and 2" (13.1 MVC structure, 13.2 the other 42 tables). Then the owner pointed at the TenderSystem project (`C:\Users\user\Desktop\C# Projects\SupplierAndTenderSystem`) and screenshots: "i want something like this structure". That answered the open questions about wwwroot (split css/js/lib/images), controllers (one per page) and the shape (Areas with Controllers/Models/Views). I did not get answers to the other two questions I put in a card (FrontEnd/export script, migration style), so I used my recommended options: archive the export script and keep `FrontEnd/`; one migration per group.
- Did, part 1 (structure): moved `wwwroot` to `css/js/lib/images/data/fonts` and rewrote every path (section 8.3); archived the old generated copy to `BackEnd/archive/`. Split the 34 generated views into `Views/Shared` layouts (`_Layout`, `_AdminLayout`, `_ResidentLayout`, `_TeamLayout`, `_AccountLayout`, `_PublicLayout`, `_MapLayout`, `_Icons`), partials in `Views/Shared/Sidebars`, and Areas Admin/Resident/Team with one controller per page. Added `Areas/_ViewImports`, per-area `_ViewStart`, `SlugifyParameterTransformer`, area routes in `Program.cs`. Moved the old generated controllers and views to `BackEnd/archive/Controllers-generated` and `Views-generated`. Archived `FrontEnd/tools/export-mvc.mjs` to `FrontEnd/archive/tools/`. Rewrote `BackEnd/README.md`.
- Did, part 2 (database): generated 43 entities, 43 configurations, 7 DbSet files and `Statuses.Values.cs` from `DataBase/database-data.js` (the generator script was in a temp folder and is gone; the output is plain code, edit it by hand now). Added the `Microsoft.EntityFrameworkCore.SqlServer.NetTopologySuite` package and `UseNetTopologySuite()` for `municipality.boundary`. Created 8 migrations (one per group, `SqlViews`) and applied them to the `localhost` SQL Server database `RoadNa`. Fixed an invalid filtered index in the design (section 7).
- Verified: see 8.4. Checked with throwaway scripts: all routes fetched; every referenced file fetched; rendered page bodies compared with the archived views (34/34 identical); head resources compared in order (34/34); browser console clean on 7 key screens; City mode and Live map reach `ready`; a script compared the live database with `database-data.js` (tables, columns, types, nullability, FKs, CHECK count, indexes, views: all match). `node tools/check.mjs` still applies to `FrontEnd/` only.
- Decisions made by the owner this session: Areas per role; "something like" the TenderSystem structure (so wwwroot split, controllers per page).
- Changed in sections 1–15 of this file: 1, 2, 4, 7, 8 (rewritten), 11, 13 (items 1 and 2 done, others renumbered text only), 14 unchanged, 16.
- Not finished / next: (1) Identity and roles (13.3). (2) The three pieces I decided without asking: NetTopologySuite package, status constants as nested classes, `SqlViews` as its own migration. (3) `.env.example` still shows the LocalDB connection while the real `.env` uses `Server=localhost`. (4) The owner should read the diff and commit; nothing was committed. (5) `FrontEnd/README.md` and root `README.md` are still stale. (6) `wwwroot/database/` is a manual copy of `DataBase/`.

### Session 3: 2026-12-08, Claude (Sonnet 5.5), backend Phase 1: recheck the database
- Asked for: recheck the database and build the backend in phases (DB, then Auth, then Services) with services, repositories and entities, SOLID and simple design patterns, easy code, and tell the owner which tools each phase used. Decisions by the owner: Identity on `app_user`; passkeys / Face ID (one account per credential); one project with feature folders (not separate projects).
- Did: (1) a script compared `database-data.js` with the EF configurations: 43 = 43 tables, no missing or extra column; `dotnet ef migrations has-pending-model-changes` said none; the 9 migrations were applied in SQL Server. (2) Read the screens (profile, notifications, new report, accounts, SLA) against the design and found three gaps: the profile's Home area, the profile privacy and notification switches, and the new-report flags. Added `app_user.home_area_id`, table `user_setting`, table `report_flag`, with entities, configurations, DbSets, status constants and migration `ProfileSettingsAndReportFlags`, applied to SQL Server. Updated `DataBase/database-data.js` (45 tables, 276 columns, 91 relationships) and its copy in `wwwroot/database/`. (3) Seeders: new `Data/Seed/ISeeder` + `DatabaseSeeder` + `SeedModule` (register order matters); `MunicipalitySeeder` became an instance class; new `CategorySeeder` (6 categories from the new-report screen), `CityDefaultsSeeder` (per live city: 5 departments, category routing, SLA targets Critical 1/4 h, High 4/72 h, Medium 24/168 h, Low 48/336 h; the numbers are my reading of the SLA screen, ask the owner), `IrbidPlacesSeeder` (6 areas + 1 depot). `Program.cs` now runs `DatabaseSeeder` in Development.
- Verified: `dotnet build` 0 warnings/0 errors; `dotnet ef database update` applied; the app started and `/health` answered 12 cities / 6 live; SQL Server holds 45 tables, 7 views, 6 categories, 30 departments, 36 category routes, 24 SLA targets, 6 areas, 1 depot; starting the app a second time left every count unchanged (seeders are safe to repeat); the compare script says 45 = 45, 0 problems. Not run: the frontend check (no frontend file changed).
- Patterns and tools used (told to the owner): SOLID (one seeder per job, seeders are added by registering a new one), Strategy-like `ISeeder` list, dependency injection, EF Core Fluent API + migrations, the existing `IFeatureModule` plug-in pattern, SQL Server + `sqlcmd` for checks. Where a learning tool could apply later: Docker (run SQL Server and the app in containers), CI/CD (build + the compare script + `has-pending-model-changes` on every push). Not added.
- Changed in sections 1-15: 7 (counts, new tables), 13 (phase list), 16.
- Not finished / next: Phase 2 (Identity + passkeys): needs Identity columns on `app_user` (normalised email, security stamp, lockout, confirmations) and a passkey table (a 46th table), as a new migration; the SLA hours above need the owner's OK; the deck still shows 43 tables (and 30 in its database slide).
- Open question for Phase 2: the frontend calls the manager role `head` while the database says `manager` (map them when `access.js` is retired).

### Session 4: 2026-12-08, Claude (Sonnet 5.5), backend Phase 2: auth (Identity, passkeys, roles, city filter)
- Asked for: start Phase 2 using SOLID and simple patterns, simple readable code, and tell the owner which tools each phase used.
- Did, data: `AppUser` is now `IdentityUser<int>` mapped to `app_user` (Identity columns added; `password_hash` is optional; `TwoFactorEnabled` and `PhoneNumberConfirmed` are not columns). `ApplicationDbContext` derives from `IdentityUserContext<AppUser,int>`; the claims, logins and tokens entities are ignored on purpose (no extra tables). New table `user_passkey` (the Identity passkey class mapped to it; credential id is the key). Migration `IdentityAndPasskeys`, applied. Design file and its copy in `wwwroot/database/` updated (46 tables).
- Did, code (all in `BackEnd/RoadNa.Web`): `Services/Auth` = `ICurrentUser`/`CurrentUser`, `AppUserClaimsPrincipalFactory` (role, name, city go in the cookie), `IAuthService`/`AuthService` (register resident, sign in, sign out, reset password), `IPasskeyService`/`PasskeyService`, `RoleHome`, `AuthModule` (Identity setup: password rules = the four rules on the new-password screen, lockout 5 tries / 15 min, reset link 30 min, cookie). `Services/Email` = `IEmailService` + `LogEmailService` (writes the link to the log; SMTP later). `Repositories/` = `IRepository<T>`/`Repository<T>` plus `IMunicipalityRepository`, `IAreaRepository` (only what auth needs; Phase 3 adds the rest). `ViewModels/Account`. `Controllers/AccountController` (login, logout, register, forgot, check-email, reset, password-updated, security, continue, access-denied) and `PasskeyController` (JSON: registration-options, register, login-options, login, remove). `Infrastructure/AllowRolesAttribute` on all 25 area controllers, from the old ACCESS table in `access.js` (admin may open everything). Anti-forgery is checked on every POST. City filter: `ApplicationDbContext.AddCityFilters` (AppUser, Report, Department, Area, Depot, SlaTarget, Proposal, VolunteerPolicy, VolunteerOffer) uses `ICurrentUser.MunicipalityId`; no city (super admin, seeders) = everything. Seeder `TestUserSeeder` (only when `SEED_TEST_USERS=true`): `resident|reviewer|member|leader|supervisor|manager|admin@roadna.test`, password from `SEED_TEST_PASSWORD` (must follow the rules), plus the crew "Roads Crew 4".
- Did, screens: the five account views are real forms (`data-server`, which `ui.js` no longer blocks); the preview role picker was removed from Log in; Log in has a passkey button; new page `/account/security` (add/remove passkeys, linked from the account menu as "Face ID and passkeys"); `access.js` and `ui.js` use the role from `<meta name="roadna-role">` (put in `_Layout` for signed-in people) and hide the preview pill and "Switch role"; sign-out links go to `/account/logout`; new `wwwroot/js/account/passkey.js`, `security.js`, rewritten `login.js`.
- Verified (throwaway curl scripts against a running app): not signed in = 302 to Log in; each of the 7 test accounts lands on its home screen; a resident gets bounced from `/admin/*`; manager opens dashboard, city, live-map, finance but not accounts; admin opens everything; logout really ends the session; wrong password message; 5 wrong passwords lock the account; register (weak password, mismatch, duplicate email, success) and the new account signs in; forgot and reset password end to end (old password stops working, bad token rejected); passkey options JSON returned for login and for registration; POST without the anti-forgery token = 400; the city filter appears in the generated SQL; the login page renders with no console errors; `dotnet build` 0 warnings; `has-pending-model-changes` none. NOT tried: the real passkey ceremony (needs Face ID, a fingerprint reader or Windows Hello in a browser), the `/account/security` page in a browser, the profile-page visuals after the logout link change.
- Decisions I made without asking: `GET /account/logout` (a link, not a POST form); sign-up is for Greater Irbid only (`DefaultCityCode = "IR"`) and the area list comes from the database; a passkey-only account is possible (no password); `AllowRoles` also lets the super admin in everywhere; deactivating a user does not end their session yet (add `UpdateSecurityStampAsync` when the accounts screen is real).
- Learning tools (told to the owner): code: SOLID (interfaces + DI, one job per class), Repository, Factory (claims factory), Strategy (`IEmailService`), Plug-in registration (`IFeatureModule`, `ISeeder`); tools: ASP.NET Core Identity, EF Core migrations, WebAuthn passkeys, `curl` for testing. Where a tool fits later: Docker (SQL Server + app, `.env` as container variables), Nginx (HTTPS in front: passkeys need HTTPS on a real domain; `IdentityPasskeyOptions.ServerDomain`), RabbitMQ (queue the password-reset and notification emails so a slow mail server never blocks a request), CI/CD (build, `has-pending-model-changes`, the design-versus-code compare script and a sign-in test on every push). Not added.
- Changed in sections 1-15: 7 (counts), 13 (phase list), 16.
- Not finished / next: Phase 3 (repositories: the rest, plus a unit-of-work if needed). The frontend still shows sample data. `.env.example` still says the test password is `CHANGE_ME`; it must contain upper and lower case, a digit and a symbol. `PUBLIC_URL` (port 5180) is used in reset links, so test servers on another port must read the link from the log. A manager of a city other than Irbid would still see Irbid sample data in the preview JS (`tenants.js`).

### Session 5: 2026-12-08, Claude (Sonnet 5.5), backend Phase 3: repositories and tests
- Asked for: start Phase 3 (same rules: SOLID, simple patterns, simple code, tell the owner the tools used and where Docker/RabbitMQ/Nginx/CI-CD could fit).
- Did, code (`BackEnd/RoadNa.Web/Repositories`): `IRepository<T>`/`Repository<T>` (Find, List, List(predicate), FirstOrDefault, Any, Count, Add, AddRange, Remove; no save). `IUnitOfWork`/`UnitOfWork` (`SaveChangesAsync`, `InTransactionAsync`). Specific repositories: `ReportRepository` (details, by reporter, by stage, count by stage, next reference `RN-yyyy-0000`, nearby open reports of the same category), `WorkOrderRepository` (open order for a report, open orders of a team in route order, by status, next code `WO-yyyy-0000`), `TeamRepository` (team of a member, by department, free teams), `NotificationRepository` (list, unread count, mark all read), `DepartmentRepository` (department that handles a category). `RepositoryModule` registers them. `Infrastructure/Statuses.Groups.cs` holds the open/busy groups. City filters added for Team, Vehicle (through department) and WorkOrder (through report). `AuthService` now saves through the unit of work.
- Did, tests: new project `BackEnd/RoadNa.Tests` (xUnit, added to `RoadNa.slnx`). Database `RoadNa_Tests` on `Server=localhost` (override with env var `TEST_DB_CONNECTION`), migrated once; every test runs in a transaction that is rolled back (checked: the test DB holds no rows after a run). 21 tests, all passing: reference and code numbering (also across cities), reporter list order, review queue, stage counts, nearby duplicates, city filter for reports/teams/work orders, super admin sees all, one open work order per report (database rule), free vs busy teams, notifications, unit of work commit and rollback. `dotnet ef migrations has-pending-model-changes` = none.
- Rules for later phases: only repositories touch `DbContext`; services call repositories and save once through `IUnitOfWork`. Child tables (photos, events) are not city-filtered by themselves: a service must load the parent report first (that load is filtered). A deactivated user keeps their session until the cookie expires (add `UpdateSecurityStampAsync` in a service).
- Learning tools (told to the owner): code: Repository, Unit of Work, SOLID and DI, xUnit integration tests against real SQL Server with rollback per test. Where tools fit: CI/CD (GitHub Actions) can run `dotnet test` on every push; Docker can give the tests a throwaway SQL Server (`TEST_DB_CONNECTION` is already the switch). RabbitMQ and Nginx do not fit yet.
- Changed in sections 1-15: 13 (phase list), 16.
- Not finished / next: Phase 4 (report-flow services: create, review/assign, work orders, check/close/reopen/escalate, notifications; keyless entities for the views `vw_work_order_due` and `vw_team_status`). Still open: passkey ceremony on a real device, the seeded SLA hours (my guess), the deck still says 43 tables.

### Session 6: 2026-12-08, Claude (Sonnet 5.5), backend Phase 4: report-flow services
- Asked for: start Phase 4; also "save your memory for this chat in a .md file and read from it and update it" (done in Claude's memory folder: `memory/roadna-session-notes.md`, not in the repo).
- Did, code (`BackEnd/RoadNa.Web/Services`): `Common/Result` (a business refusal is a `Result`, not an exception), `Common/History` (writes report_event and work_order_event), `Common/ServiceModule` (registers everything; `TimeProvider.System` for the clock). `Notifications/NotificationService` (+ `NotificationKinds`; texts are cut to the 300-character column). `Reports/IReportAnalyzer` + `KeywordReportAnalyzer` (step 2: category from keywords, priority from the ticked warnings; Phase 6 swaps in the AI service), `Reports/ReportService` (create, edit, withdraw, rate, reopen, nearby, list), `Reports/ReviewService` (queue, waiting list, assign, reject, merge). `Work/SlaService` (due date from sla_target; 72 h fix / 24 h respond if the city has none), `Work/WorkOrderService` (my tasks, on my way, arrived, start, note, photo, submit, can't finish), `Work/WorkCheckService` (to check, approve, send back), `Work/EscalationService` (raise, decide, extend deadline, open list). New `Repositories/EscalationRepository`; `WorkOrderRepository.ListByStatusForSupervisorAsync`; `TeamRepository.FindForMemberAsync` now also finds a team's leader.
- Rules I chose (the owner has not been asked): a sent-back job stays the SAME work order (status `sent_back`, the crew presses Start work again and must add a NEW after photo); a second send-back raises an escalation to the city manager by itself; a job the leader returns sends the report back to Waiting and the next assignment sets `ReworkOfId`; a resident reopen makes a NEW order already in `checking` for the same crew; a crew can have one busy job (on the way, on site, working) at a time; submit needs a before and an after photo and only the leader may submit; an assignment without a chosen team picks the free team with the fewest open jobs, and with none free the report goes to Waiting; the deadline is the newest extension or the order's due date; only the crew's supervisor or a manager/admin may move a deadline.
- Tests: `BackEnd/RoadNa.Tests/Services` (56 tests in total now, all passing; `ServiceTest` builds the real services from `RepositoryModule` + `ServiceModule` on the rolled-back transaction with a `FixedClock`). Covers create/edit/withdraw/rate/reopen, assign/waiting/reject/merge, the whole happy path with history and messages, ordering and permission rules, photos, send-back and automatic escalation, returned job and rework, reopen, followers, escalation decisions, deadlines, notifications. The app starts and `/health` answers 200 with the services registered; `dotnet ef migrations has-pending-model-changes` = none.
- Known limits: two reports saved at the very same moment can pick the same reference and the unique index refuses the second (no retry yet); no staff message when a new report arrives (open question for the owner); no "emergency pull" of a busy crew by a critical report; a returned/reopened report is not limited in time; services take the actor id as a parameter, so controllers must pass the signed-in user's id and role-check with `[AllowRoles]`; the analyzer is keyword-based until Phase 6.
- Learning tools (told to the owner): code: Strategy (`IReportAnalyzer`), Result pattern, Facade-style services over repositories, Unit of Work, SOLID, constructor DI, `TimeProvider` for testable time. Where tools fit: RabbitMQ now has a real job (send notifications and the AI analysis in the background instead of inside the request; `INotificationService` is the seam), Docker/CI-CD as in Session 5, Nginx still not yet.
- Changed in sections 1-15: 13 (phase list), 16.
- Not finished / next: Phase 5 (votes, volunteers, finance, SLA figures, vehicles/live positions, dashboard figures) with the two keyless view entities. Still open: passkey ceremony on a real device, the seeded SLA hours, the deck's table count.

### Session 7: 2026-12-08, Claude (Sonnet 5.5), backend Phase 5: votes, volunteers, finance, figures, fleet
- Asked for: start Phase 5 (same rules as before; notes kept in Claude memory `roadna-session-notes.md`).
- Did, data: keyless entities for five SQL views in `Data/Views/ViewRows.cs` (`vw_department_money`, `vw_work_order_due`, `vw_team_status`, `vw_volunteer_ad_places`, `vw_report_closed`), mapped with `ToView` in `Data/Configurations/ViewRowConfigurations.cs`, sets in `Data/DbSets/ApplicationDbContext.Views.cs`; migration `ViewEntities` is empty on purpose (only the model snapshot changes, the views already exist from `SqlViews`). Still 46 tables; design and EF match.
- Did, code: `Repositories/FigureRepository` (all view queries; always joined to a city-filtered table so the filter still applies), `ProposalRepository`, `VolunteerRepository`, `VehicleRepository`. `Services/Community/ProposalService` (publish 2-4 options, one changeable vote per resident, results only after closing, one decision by the manager that tells the voters; state open/closed/decided like `vw_proposal_status`). `Services/Reports/ReportActivityService` (upvote once, not your own report, open reports only; comments tell the reporter; follow/unfollow). `Services/Volunteers/` `VolunteerPolicyService` (publish a version, which resets `volunteer_available` for the city and tells people; sign with pen drawing or typed name), `VolunteerAdService` (post, list open ads of every city, apply only when signed, accept while places remain, decline, withdraw, record hours after the start), `VolunteerOfferService` (offer to own city, manager accepts with an ad or report link or declines with a reason, withdraw). `Services/Finance/FinanceService` (record cost by crew supervisor or city manager, set budget, transfer only if the source has enough left and the target has a budget, money per department, volunteer help value = hours x city hourly value). `Services/Figures/SlaTargetService` (set targets; respond <= fix) and `DashboardService` (stage counts, overdue jobs, on-time percent, average fix hours, teams free/busy, heatmap by area, category mix). `Services/Fleet/FleetService` (add vehicle with unique country-wide plate, assign to a crew of the same department, position only from the crew that owns the vehicle, live = latest point per vehicle, trail per UTC day).
- Tests: 91 in total now, all passing (35 new in this phase: proposals, activity, volunteers, finance, figures, fleet). The first run found two real bugs, both EF queries that could not be translated (a filter on a record built in the same query, and a grouped left join); both fixed (filter before projection; two simple queries for the heatmap). Design compare script: 46 = 46, 0 problems. App starts, `/health` 200.
- Rules I chose (the owner has not been asked): managers act only in their own city (checked against the row's city); the super admin has no city so cannot publish, post or move money (can be changed); a volunteer ad can be applied to by residents of any city but only the posting city's manager answers; a new policy version makes every volunteer of that city sign again; budgets may be set for this year or next; a transfer needs a budget on both sides; cost amounts up to 100,000,000; the SLA fallback stays 72 h / 24 h; position points have no clean-up yet (they grow every few seconds).
- Known limits: `VehiclePosition` rows are never deleted (add a retention job later: a good place for a background worker); proposal results counted with one query per call (fine now, cache later); volunteer hours per year use the ad's start year; the dashboard does not yet split by department; no admin "act as city" in services (Phase 6 decides how the super admin acts for a city).
- Learning tools (told to the owner): code: Repository, Unit of Work, Result, read-model queries over SQL views (CQRS-lite), SOLID. Where tools fit: RabbitMQ or a background worker for vehicle GPS points, notifications and the nightly clean-up; Docker/CI-CD as before; Nginx still not yet; a cache (Redis or in-memory) later for the dashboard figures.
- Changed in sections 1-15: 13 (phase list), 16.
- Not finished / next: Phase 6 (connect AI service behind `IReportAnalyzer`, controllers call the services screen by screen, replace sample data, close the open questions). Still open: passkey ceremony on a real device, SLA hours, deck table count.

### Session 8: 2026-12-08, Claude (Sonnet 5.5), backend Phase 6 (part 1): rules, AI client, uploads, resident screens
- Asked for: start Phase 6. Owner's answers: core flow first; **the resident does not choose the place** (live GPS of the phone, fresh and accurate, plus a photo taken with the camera: "must be at the problem", no map pin, no reporting from home); AI wanted for review cards, dashboard summary cards, finance analysis and a RAG chat for staff roles (not residents); super admin = view only plus accounts; rules to add: message reviewers on a new report, reopen only within 30 days, a critical report may pull a crew.
- Did, rules (`Services`): `ReportService` now needs a photo, a GPS fix not older than 3 minutes and accurate to 100 m (`NewReport.LocationAccuracyMeters`, `LocationTakenAt`), picks the nearest area of the city itself, tells every active reviewer of the city (`NotificationKinds.NewReport`), and refuses a reopen after 30 days. `ReviewService.AssignAsync`: a critical report with no free crew pauses the crew that is only on the way or arrived (never one already working): the paused order goes back to `assigned` (queue position 1), the new order gets position 0, the leader gets `TaskPaused`; `AssignResult.PausedOrder` tells the screen. `WorkOrderRepository.ListPullableAsync`.
- Did, AI (`Services/Ai`): `IAiClient`/`HttpAiClient` (HTTP, `X-Api-Key`, 5 s limit for report analysis, null on any failure), `AiReportAnalyzer` (asks AI first, keeps only a real category and a real priority, otherwise the keyword analyzer decides), `AiAssistantService` (dashboard summary, finance analysis for managers/admin, staff chat; residents refused; role and city are read from the account, never from the browser; plain built-in text when the AI is off). Contract the Python service must offer: `POST /analyze-report`, `/summarize`, `/chat` (records in `AiContracts.cs`, camelCase JSON). Settings: `AI_SERVICE_BASE_URL`, `AI_SERVICE_API_KEY`, `AI_SERVICE_TIMEOUT_SECONDS`.
- Did, uploads: `Services/Uploads/PhotoStorage` (JPG/PNG only, size limit, real image bytes checked, random file names under `UPLOAD_ROOT_PATH`), `UploadsController` serves `/uploads/{name}` to signed-in people only.
- Did, screens (resident, now server-rendered): create-report (camera input, live location card, categories from the database, one multipart post to `/resident/create-report/submit`, the age of the fix is measured on the phone), report-submitted (`?ref=`), my-reports, report-details (`/resident/report-details/{id}`; vote, follow, comment, rate, reopen, edit, withdraw as small JSON actions), notifications (+ mark all read). The resident top bar shows the real name and unread count. New `ReportDetailsService`, `ReportTitle`.
- Tests: 113 in total, all passing (22 new: live location, photo, nearest area, 30-day reopen, emergency pull, AI client and assistant, photo storage). `ServiceTest.Ai` is a fake AI client so tests never call a real service.
- **Not done in this session (next):** the staff and crew screens still show sample data: admin review-assign, admin check-work, team tasks and team task. The resident screens compile and the protected routes redirect to the login, but they were **not clicked through in a browser** (the sign-in could not be done from the tool; check them by signing in as `resident@roadna.test`). The Python AI service itself is not built (`AIService/` has the old FastAPI prototype in `AI-Models/`). The super-admin "view only" rule is not enforced in the screens yet. Home, community, volunteer and the other admin screens are not connected.
- Known limits: a phone clock cannot hurt the location check (age is measured on the phone) but a faked GPS can still lie (a device-level check is not possible in a browser); the camera input uses the phone camera on mobile but a desktop browser opens a file picker; `/uploads/{name}` is open to any signed-in person who knows the random name (add a per-report check later); report-details has no "same problem nearby" box any more.
- Learning tools (told to the owner): code: Strategy (analyzer with fallback), Adapter (the AI client hides HTTP), graceful degradation (null = plan B), Result, repository + unit of work. Where tools fit: RabbitMQ or a background worker for AI calls on new reports (so saving a report never waits), notifications and GPS clean-up; Docker for the Python AI service and a test SQL Server; Nginx in front for HTTPS and the `/uploads` size limit; CI/CD to run the 113 tests on every push.
- Changed in sections 1-15: 9 (AI contract), 13 (phase list), 16.

### Session 9: 2026-12-08, Claude (Sonnet 5.5), the Python AI service (FastAPI, RAG chat)
- Asked for: build the AI service the .NET side already calls (`/analyze-report`, `/summarize`, `/chat`), with a small RAG chatbot for staff roles, a model provider behind an interface, a fake provider for tests, pytest tests and a README.
- Did, service (`AIService/app`, all new; `AI-Models/` untouched): `main.py` (`create_app()` wires everything; `uvicorn app.main:app`), `config.py` (env settings), `security.py` (`X-Api-Key`), `roles.py`, `schemas.py` (pydantic, camelCase, validation), `llm/` (`LlmProvider` interface, `AnthropicProvider` on the official SDK, `FakeLlmProvider`, factory: no key = fake), `rag/` (`HashingEmbedder`, brute-force `VectorIndex`, `DocumentStore` that loads `data/<municipalityId>/` and `data/shared/`, chunks, and filters by city and role before scoring), `services/` (`ReportAnalyzer`, `Summarizer`, `ChatService`, `ask_model`). Also `requirements.txt`, `.env.example`, `.gitignore`, `pytest.ini`, a new `README.md` (the old two-line README was replaced; its "where the AI appears" list is kept inside), sample documents under `data/` (shared: main flow, roles, priority guide, volunteer policy; city 1 and 2: response times and budget rules that differ on purpose), and a local virtual environment `AIService/.venv` (Python 3.12, git-ignored).
- Did, .NET: one new test file `BackEnd/RoadNa.Tests/Services/AiServiceLiveTests.cs` (4 tests that call a running AIService with the real `HttpAiClient`; skipped unless `AI_SERVICE_LIVE_URL` is set). No other .NET change.
- Rules I chose (the owner has not been asked): the plain rule-based answer is always computed first and the model only replaces it when valid; `/analyze-report` waits at most 4 s for the model (the .NET limit is 5 s); a request with city 0 (the super admin) sees `shared` documents only; `/chat` gives 403 for `resident` and for unknown roles; if nothing readable matches the question the service answers "I could not find this..." without calling the model; the chat reply ends with a `Sources:` line inside `text` (the JSON shape stays exactly `{text}`); the default model is `claude-haiku-5-5` at effort `low` (latency and cost; `AI_SERVICE_MODEL` overrides); empty `AI_SERVICE_API_KEY` = no key check (warned at start-up).
- Verified: `pytest` 83 passed (contract shapes, role refusal incl. odd spellings, city and role filtering incl. "other city's text never reaches the model", bad input 422, key check on every endpoint, bad or slow or failing model falls back, Anthropic provider against a mocked network). Started `uvicorn` on port 8000 with the fake provider and called all endpoints with curl. Ran `dotnet test` with `AI_SERVICE_LIVE_URL` set: all 117 pass (the 4 live tests use the real `HttpAiClient`, `CityFigures` JSON and the key header); without it 113 pass and 4 are skipped.
- **Not verified:** a real model answer. No `ANTHROPIC_API_KEY` was available in this session, so `AnthropicProvider` was tested only against a mocked HTTP layer (request shape, text extraction, error handling). The first run with a real key should check: that `effort: low` is accepted for the chosen model, that `/analyze-report` finishes inside 4 s, and the quality of the summaries and chat answers. The web app was not clicked through either: the staff screens do not call the AI yet (see below).
- Known limits: the embedder matches words, not meanings (Arabic works but has no stop-word list or stemming); documents load once at start-up (restart to reload); sample documents are placeholders; the model never sees live database data in the chat (only documents); no rate limit or request log beyond uvicorn's.
- Learning tools (told to the owner): code: Strategy/Adapter (`LlmProvider`, `Embedder` behind interfaces), dependency injection through a factory (`create_app`), graceful degradation (plan A model / plan B rules), validation at the edge (pydantic), RAG (chunk, embed, index, retrieve, answer from passages), filter-before-score for access control. Where tools fit: Docker for this service and a test stack; RabbitMQ or a worker so a new report is analysed after saving; Nginx for HTTPS and rate limits in front of both apps; a real vector database when documents come from uploads.
- Changed in sections 1-15: 2 (AIService row), 4 (run table), 9 (new paragraph), 13 (phase list), 16.
- Not finished / next: put a real key in `AIService/.env` and try it; call `IAiAssistantService` from the staff screens (dashboard card, finance card, chat box); replace the sample documents with each city's real policies; ask the owner which documents each role should read; decide whether the chat should also answer from live figures.

### Session 11: 2026-12-09, Claude (Sonnet 5.5), Phase 6 part 3: remaining screens, super admin view only
- **Wired to real data:** admin Dashboard, Heatmap, Finance, SLA orders, Archive, Volunteers, Community, Accounts, Municipalities, Ops map; resident Home, Profile, Volunteer, Community. New services: `OverviewService`, `PlatformService`, `VolunteerBoardService`, `ProposalBoardService`, `StaffAccountService`, `ProfileService` (+ `SetAvailableAsync`). Staff chat: `POST /ai/ask` + `ai-chat.js`, staff roles only.
- **Super admin view only:** global `SuperAdminViewOnlyFilter` refuses any non-GET inside Admin/Resident/Team areas (403 JSON) unless the action has `[AllowSuperAdminAction]` (accounts only); action buttons are hidden for that role.
- **Patterns:** server-rendered Razor or JSON in `<script type="application/json">`, small POSTs through `RoadNa.post` in `ui.js`. Action URLs are dashed (`/admin/volunteers/accept-offer`). Old sample scripts are copied to `BackEnd/archive/js-sample-data/`.
- **Tests:** 154 pass (41 new). `dotnet build` of the web project was only checked with `-o` because another session's server locked the exe.
- **Not wired:** admin City (3D) and Live map (sample routes/drawers); SLA "Reassign"; offers can only be linked to an ad (not a report number); teams and departments are read-only on Accounts; Resident Home "Near you" map and Profile photo/export/delete removed.
- **Not verified:** pages and actions were checked with curl for every seeded role; no visual browser check (could not sign in in the pane). Demo rows were removed except one test vehicle `24-DEMO1` in table `vehicle` (delete failed with SQL error 8624; remove it by hand).

<!-- Add the next session's entry below this line -->

### Session 10: 2026-12-09, Claude (Sonnet 5.5), Phase 6 part 2: review, check-work and crew screens wired to the services
- Asked for: replace the sample data of `admin/review-assign`, `admin/check-work`, `team/tasks`, `team/task` with the real services (this session was asked to log itself as "Session 9", but Session 9 already existed: the Python AI service).
- Did, services (read side, `Services/`): `Reports/ReviewBoardService` (queue, waiting, returned-by-crew tab with reason, teams board busy/free/pullable, emergency, earlier duplicate within 100 m, flags, photo), `Work/CheckBoardService` (to check / sent back / recent approved with photos, notes, send-back reason, reopened note; one supervisor's crews, or every crew for people who only look), `Work/TaskBoardService` (crew list and one task with history; a new "after" photo counts only after the last send-back), `Work/ReassessmentAdvisor` (plain rules, Strategy: an AI version can replace the one line in `ServiceModule`). `ReviewService.AssignAsync` got an optional `categoryId` (reviewer corrects the category; the department follows).
- Did, screens: view models in `Areas/{Admin,Team}/ViewModels`; controllers call services with `ICurrentUser`, small JSON actions with the anti-forgery token (`JsonReplyController`): review `assign/reject/merge`, check `approve/reassess/send-back`, task `on-my-way/arrived/start/note/photo/submit/cant-finish` (photos through `IPhotoStorage`). Task page route is `/team/task/{id}`. Page JS only posts and reloads. Review shows the AI card (category, `AiPriority`, `AiSummary`), emergency banner, free-team banner and teams board. Who acts: reviewer (review), supervisor (check), team member/leader (tasks; leader submits and returns); everyone else, incl. super admin, is view only (server refuses with 403, buttons disabled).
- Removed from the screens because no service exists: "Add a report" (staff), "Report a problem you found", "Mark free", note to the team on assign, spam score and AI confidence (not stored), remove-own-photo, preview role switch. `wwwroot/js/team/tasks.js` archived to `FrontEnd/archive/sample-data-screens-2026-12/`.
- New dev data: `Data/Seed/TestReportSeeder` (only with SEED_TEST_USERS=true and an empty report table) adds Irbid reports in every stage for the crew.
- Verified: `dotnet test` 125 pass (12 new in `BoardServiceTests`), 4 live-AI tests skipped; browser: signed in as reviewer, `/admin/review-assign` renders real data, no console errors, assigning a report created WO-2026-0009 and the counts updated.
- NOT verified in the browser: check-work (supervisor), team tasks/task (member, leader), reject/merge/emergency pull, view-only roles. Next session: click these through with the test accounts; the sidebar badge counts and the sidebar name are still hard-coded.
- Tools: repository + unit of work, Strategy (advisor), read-model services, Result. Fit: RabbitMQ/worker for AI analysis and notifications, Docker for the AI service and test SQL Server, Nginx for HTTPS and the upload limit, CI/CD to run the tests on every push (none added).
