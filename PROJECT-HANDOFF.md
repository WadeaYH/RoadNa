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
| `/` , `/public/landing` | Landing | Film story (`js/public/story.js`, `images/public/story`), real numbers, reports near you, the open vote, cities, questions |
| `/public/public-map` | Public reports map | Leaflet map of Jordan, no names |
| `/public/help` | Help | Questions with a search; the old #links still open the right answer |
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
| `cityworld/` | | Three.js (r180) 3D city engine used by City mode (the home page uses a film since phase 10) (`engine`, `sim`, `overlay`, `world`…) |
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

**48 tables, 303 columns, 96 relationships, 8 groups** (`ai_document` and `ai_document_role`, group "AI documents", came in Session 16; 46 before; 43 until 2026-12-08; `user_setting` and `report_flag` came in Session 3, `user_passkey` and the Identity columns of `app_user` in Session 4):
- **Cities, people and teams (15):** (`user_passkey`: one row per registered passkey, the credential id is the key so a passkey belongs to one account only) (`user_setting`: profile privacy and notification choices, one row per account; `app_user.home_area_id` is the profile's Home area) `municipality` (code, name, name_ar, status setup|live, boundary GEOGRAPHY, volunteer_hour_value), `depot`, `department`, `category` (shared by all cities), `department_category` (city × category → department), `area`, `app_user` (role column; super admin has no city), `staff_member` (department), `vehicle`, `team` (city through its department; one leader, one supervisor, ≤1 vehicle), `team_member`, `team_shift`, `vehicle_position` (GPS).
- **Resident reports (9):** `report`, `report_photo`, `report_flag` (traffic, pedestrians, school, night), `report_event` (history incl. review, rejection reason, closing), `comment`, `report_vote`, `report_follow`, `rating` (key = report_id; rater is the reporter), `reopen_request`.
- **Field work (8):** `work_order` (one open per report), `work_order_event` (each step with actor and time), `work_photo`, `work_note`, `work_check`, `deadline_extension`, `escalation`, `escalation_decision`.
- **Money and service levels (4):** `sla_target` (city × priority), `budget` (department × year), `work_cost`, `budget_transfer`.
- **Community votes (4):** `proposal`, `proposal_option`, `proposal_vote`, `proposal_decision`.
- **Volunteer work (5):** `volunteer_policy`, `volunteer_signature`, `volunteer_ad`, `volunteer_application` (with hours_given), `volunteer_offer`.
- **Messages (1):** `notification`.
- **AI documents (2, Session 16):** `ai_document` (title, original file name, stored file name = random name of the original on disk, extracted text, `municipality_id` null = all cities, status active|blocked, created/updated by and when) and `ai_document_role` (one row per staff role that may read it; composite key, so the role list is not a comma string).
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
`DB_CONNECTION` (the current `.env` uses `Server=localhost;Database=RoadNa;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true`; `.env.example` still shows LocalDB), `PUBLIC_URL` (default `http://localhost:5180`), `UPLOAD_ROOT_PATH` (`App_Data/uploads`), `UPLOAD_MAX_MB` (10), `AI_DOCUMENT_ROOT_PATH` (`App_Data/ai-documents`, originals of uploaded AI documents, outside wwwroot), `AI_DOCUMENT_MAX_MB` (20), `UPLOAD_ALLOWED_EXTENSIONS` (`.jpg,.jpeg,.png`), `AI_SERVICE_BASE_URL` (`http://localhost:8000`), `AI_SERVICE_MODEL`, `AI_SERVICE_API_KEY`, `AI_SERVICE_TIMEOUT_SECONDS` (60), `SMTP_ENABLED` (false), `SMTP_HOST/PORT/USER/PASSWORD/FROM/FROM_NAME`, `SEED_TEST_USERS` (true) and `SEED_TEST_PASSWORD` (not used until Identity exists). A real environment variable overrides the file. `.env` is never committed.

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

## 13. What remains

Tidied 2026-12-28 and checked against the code. How each part was built stands in section 16; the old long lists are in `.claude/archive/PROJECT-HANDOFF-section-13-2026-12-28.md` (only on the owner's computer).

### Next, in this order (his, 2026-12-28; stop after each letter)
- a. "How the day ended" (03-06) and the numbers on the crew page (02-01): done and approved 2026-12-28.
- b. Two charts: on time by priority (Deadlines), what happened to reports (Archive): done and approved 2026-12-28.
- c. Crew answers by kind of work, open jobs by department, the teal card on the Volunteer page: done and approved 2026-12-28.
- d. Shifts, only the week plan (09-03): done and approved 2026-12-28.
- e. The numbers in the documentation and the slides.
- f. The video, 30 to 40 seconds, last.
- When his photos are in `../RoadNa-photo-test`: the photo test. Check work by the AI only if it passes (it needs a migration), and plate reading stays off until he has seen it.
- Later, if there is time: People with photos (02-03), hours from report to fix (chart), the crew leader's vehicle photos.

### Really left, later
- **Live GPS:** no vehicle sends its position. The table and `FleetService.RecordPositionAsync` exist, no address calls them. The moving vans on the Live map are a model on real roads.
- **City buildings:** a model. Only Irbid has them, with gaps in the east; the other cities have none.
- **Borders:** Irbid uses the OpenStreetMap governorate outline, not the official municipal border.
- **Weak computers and phones:** the Live map has no lighter mode.
- **Weather:** no data, so nothing about rain is shown.
- **Arabic:** no Arabic screens. The language switch in the profile is hidden.
- **Public hosting:** the site runs on one computer, or through a tunnel. A public site also needs its own or a paid map tile provider.
- **A true check of who a person is:** needs an official identity service.
- **Crew leaders take the vehicle photos,** and the check before driving (drawing 04-04).
- **Old positions** in `vehicle_position` are never deleted. It matters only once vehicles send them.
- **Old preview files:** `finance-data.js`, `ops-data.js`, `ops-metrics.js`, `sample-work.js` and `volunteer-data.js` were used by no page. Since 2026-12-30 they are in `BackEnd/archive/js-old-data-2026-12`.
- **Not checked yet:** a passkey, the camera and the live messages on a real phone; real email; Firefox, Safari and a screen reader.

### Done
- [x] Sign in with ASP.NET Core Identity: 7 roles, email code, password reset, passkeys, lockout. The server decides who opens a page (`js/access.js` is only left for the menus).
- [x] Each city apart: global query filters, and the super admin's city choice on the server.
- [x] Real data on every page. What is still a model is in the list above.
- [x] All tables, the SQL views the pages need, repositories, services and the rules on the server.
- [x] AI service: report check, summaries, chat with documents, daily analyses, saved chats, "For you".
- [x] Photos, notifications, staff emails, live messages (SignalR).
- [x] Crews, people, vehicles, opening a new city, votes, volunteers, finance, deadlines, late jobs.
- [x] Day and night on the maps, help and legal texts, the presentation and the documentation (their numbers are updated in step 5 above).
- [x] Tests: see section 16 for the newest count.
- [x] The old "order now" of 2026-12-24, steps 1 to 9, and his test notes, parts 1 to 4, the vehicle photos of part 5, and the movement and compare table of part 6.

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

### Session 15: 2026-12-20, Claude (Sonnet 5.5), AI service on NVIDIA's hosted models
- Asked for: use the owner's NVIDIA test key for the AI. The key lives only in the git-ignored `AIService/.env` (never in a doc).
- Did: `AIService/app/llm/nvidia_provider.py` (OpenAI-style chat completions over `httpx`, same `LlmProvider` interface), `NVIDIA_API_KEY`/`NVIDIA_BASE_URL` settings, factory option `AI_SERVICE_PROVIDER=nvidia` (no key = fake provider), 10 new pytest tests (93 pass). Model `qwen/qwen4-35b-a3b` chosen after trying three; set in both `.env` files. A shared secret `AI_SERVICE_API_KEY` was generated and written to both `.env` files so the key check is on.
- Verified live: `/health` shows provider `nvidia`; `/chat` answers from the documents with sources (about 2 s); `/analyze-report` gets model answers in 2 to 2.5 s; resident chat refused with 403. The first analyze call after a start took 4.2 s and used the plain answer (the 4 s limit).
- Not verified: the .NET app talking to it (start the service on port 8000, then the web app); quality of answers over time; the key may be rotated or limited by NVIDIA.
- Changed in sections 1-15: 9 (providers).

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

### Session 12: 2026-12-16, Claude (Opus 5.5), real data for City and Live map, owner's answers, audit Phase 0 fixes
- Asked for: items 2-5 of the remaining list (City 3D and Live map on real data, check the AI service, clean up the test vehicle and preview server, ask the open questions), then the design fixes from the owner's audit file "RoadNa JO · bug audit and redesign - 1" (Phase 0 shared bug fixes, then Phase 1 crew shell and crew screens from `RoadNa-redesign/`, stop after Phase 1 for review).
- **Owner's answers (popup cards, do not re-ask):** keep the SLA defaults (Critical 1 h respond / 4 h fix, High 4 h / 72 h, Medium 24 h / 168 h, Low 48 h / 336 h); keep GPS points forever; when two reports get the same number at once, retry automatically.
- **Did, backend:** `UnitOfWork` turns SQL errors 2601/2627 into `DuplicateKeyException`; `ReportService` retries the report number up to 3 times (`ReportNumberClashTests`). `LiveMapRepository/Service/Page/Controller` feed the Live map with the city's real crews, jobs, reports and escalations; `CityPage` + rewritten `CityController` feed City mode (real KPIs, briefing, escalations, late orders, targets, proposals, volunteers, departments). New `POST /admin/sla-orders/extend`. New `StaffBadgeService` (live sidebar counts and a bell per role). `TaskDetail.LeaderName`. AI policy text `AIService/data/1/response-times-irbid.md` now matches the SLA defaults.
- **Did, Live map / City JS:** start from real statuses (no fake morning run, no auto-fixing), real clock, heatmap from real report points; actions save to the server (assign, decide, extend, community decide/publish, volunteer post, budget transfer) and only for people who may act. Van positions are still drawn along model roads (no GPS feed yet); City buildings are a model city labelled as such.
- **Did, audit Phase 0 (all 22 items except 14, which is Phase 1):** Archive table cells (`data-label`, `<bdi>`, "Open for", phone cards, scroll shadows `.table-wrap--scroll`); SLA & orders (full-width table with fixed columns, targets and escalation path below in two columns, phone cards, equal tabs, "Showing N of M" footer, relative Jordan-time deadlines via `AmmanTime.Label`); preview role pill inside the sidebar above the account card; live badge counts (Dashboard escalations, Review, Check work, SLA late) and a role-specific bell label and link; AI button 48 px below 1025 px with room kept under the page (`.has-ai-dock`); old `RN-1043` example and the unused `finance-data.js` / `volunteer-data.js` includes removed from Check work and Review; member task card has no dead Submit button ("Tell <leader> it's ready" posts a team note), no Finish panel once submitted; 48 px controls and 56 px main action on crew screens; sidebar items 44 px; "Step 4 of 5 · Working" above the step bar with `aria-current="step"`; disabled buttons are dashed and readable with their reason in text (base.css, Check work "Approve and close", task Submit); `.brand__name` always left-to-right, `<bdi>` on codes and report numbers; logical properties in app.css (insets, paddings, select arrow in RTL); wide layouts from 1200 px for My tasks, Task (phones keep the job order with `display: contents` + `order`), Help (contents list beside the text) and Resident profile. Create report already had two columns.
- **Housekeeping:** test vehicle `24-DEMO1` deleted (the earlier SQL 8624 error is a SQL Server 2025 bug; worked around with NOCHECK + EXEC). Ports 5180/8000/4173 were free at the start.
- **Verified:** `dotnet build` OK (warnings: NU1902/NU1903 on the Identity 10.0.14 packages, CS8604 in `PhotoStorage.cs:55`); `dotnet test` 165 pass, 4 live-AI tests skipped (new: `LiveMapServiceTests`, `StaffBadgeServiceTests`, `ReportNumberClashTests`); `node --check` on every changed script; AI service pytest 83 pass, `/health` OK with the fake provider; browser: Help page at 1440 px shows the new side contents list.
- **Not verified:** staff and crew screens in the browser (need a signed-in person; the preview server `roadna-mvc` was left running on port 5180); a real AI model answer (no key); phone widths of the new table cards; RTL with real Arabic copy.
- **Not done / next:** Phase 1 of the audit (crew shell, Today, My tasks, Task, Crew, crew Profile, Staff profile) needs the owner's `RoadNa-redesign/` folder (HANDOFF.md, mockups, Components.html, screenshots); it was not in the repo or the user folders during this session. Live GPS feed for the vans.

### Session 13: 2026-12-16, Claude (Opus 5.5), audit Phase 1: crew shell and crew screens, staff profile, main job
- Asked for: Phase 1 of the audit from `RoadNa-redesign-crew/RoadNa-redesign/` (crew shell, Today, My tasks, Task, Crew, crew Profile, Staff profile), mockups as visual references only, rebuilt with classes on `base.css` tokens; stop after Phase 1 for the owner's review.
- **Owner's answer (popup, do not re-ask):** a person's main job (their trade, such as "Asphalt layer") is not their task. The Crew page shows each person's main job; tasks show on their dashboard (Today, My tasks). The column already existed (`staff_member.job_title`), so no migration.
- **Did, shell:** `Views/Shared/_TeamLayout.cshtml` rewritten as the crew shell (teal sidebar from 1024 px; top bar + four bottom tabs on phones; badge for sent-back jobs; server-drawn View only bar for supervisors/managers/admin). The layout now renders `<main id="main">`; crew views draw only its content and set `ViewData["CrewTab"]`. Crew pages load `base.css` + new `wwwroot/css/crew.css` (not `app.css`, not `access.js`/`tenants.js`). New tokens in `base.css`: `--lane`, `--on-teal-amber`, `--tap` 48, `--tap-main` 56, `--focus-ring`.
- **Did, screens:** `/team/today` (new default for crews; `RoleHome` and the team route default changed): sent-back alert first, stat tiles, next job with its one main action, today's route (first 6 open jobs), in progress, your crew. `/team/tasks` rewritten (To do with "Next up", Waiting for the supervisor, Approved recently) with the shared card `Areas/Team/Views/Shared/_TaskCard.cshtml`. `/team/task/{id}` rewritten on the mockup (5-step bar, `.task-layout` with `o-*` order classes, action card per status, photos, quick notes, finish checklist, place map + copy address, report, activity, native Can't finish dialog). `/team/crew` (leader and members with main job and Call, vehicle, supervisor Call/Email; supervisors see the crews they check, managers their city's). `/team/profile` and new `/admin/profile` share `Views/Shared/_StaffProfile.cshtml` + `wwwroot/css/profile.css` + `wwwroot/js/account/profile.js` (name, phone, readonly email, main job readonly, password, passkeys link, sign out). Staff account menu (ui.js) got "Your profile".
- **Did, backend:** `Services/Work/CrewService` (crews, crew shell counts), `Infrastructure/CrewText` (role/status/priority words, initials, directions URL, short place, hides role codes stored as job titles), `ProfileService.GetStaffAsync/UpdateStaffDetailsAsync`, `TodayPage/CrewPage/CrewProfilePage/TaskCardModel`. Accounts add form has "Main job (optional)"; `NewStaff.JobTitle`, `StaffRow.JobTitle`. `TestUserSeeder` seeds real trades and fixes old rows that held a role code. Shared crew JS `wwwroot/js/crew/crew.js` (one-tap actions, error card with Try again, message kept across the reload); `js/team/task.js` rewritten on it.
- **Archived:** `wwwroot/css/team.css`, `css/team/tasks.css`, `css/team/task.css` to `FrontEnd/archive/crew-v1/css/`.
- **Verified:** `dotnet build` OK (same NU1902/NU1903 and CS8604 warnings as Session 12); `dotnet test` 186 pass, 4 live-AI skipped (new: `CrewServiceTests`, `CrewTextTests`, 3 in `AccountServiceTests`); `node --check` on the changed scripts; preview server `roadna-mvc` on 5180 starts clean and serves the new files.
- **Not verified:** the crew and staff screens in the browser (need a signed-in member, leader and supervisor); phone widths; Arabic/RTL.
- **Owner's decision (same session, do not re-ask):** only the team leader moves a job to its next step (On my way, I've arrived, Start work, and as before Submit and Can't finish). Members add photos and notes and "Tell <leader> it's ready". Reason: one person owns the times the supervisor and the SLA read; matches ServiceTitan, ServiceMax and Oracle Field Service, where the lead moves the crew's status. `WorkOrderService` refuses members; Today and Task show a member "Omar taps On my way..." instead of the buttons (a member can still take the before photo). Tests now move jobs as the leader; new `WorkFlowTests.Only_the_leader_moves_the_job_and_a_member_still_adds_photos_and_notes`. `dotnet test` 187 pass.
- **Browser check (same session, signed in by the owner as the team member):** Today, My tasks, Task (on site, sent back), Crew and Profile at desktop and 375 px; no console errors on crew pages. Fixed from the check: member hint on Today names the leader; "Waiting for the supervisor" text now says the crew can take the next job meanwhile (a job in checking does not keep the crew busy); profile email field full width; profile line uses commas (one dot only). Also fixed `js/admin/dashboard.js` crashing when the AI card or escalation list is not on the page. Not yet checked: the leader's view and the supervisor's view-only view, `/admin/profile`.
- **Leader check (owner signed in as leader@roadna.test):** Today shows the leader's hint; on-site job shows Take the before photo, a disabled Start work whose click only shows its reason (no request sent), and Can't finish (dialog opens with the 4 reasons and closes on Cancel); sent-back job shows Start rework and Can't finish. No job was moved. Still not checked: supervisor view-only crew screens and `/admin/profile`.
- **Supervisor check (owner signed in as supervisor@roadna.test):** crew screens show the View only bar with "Back to your work" (Check work), locked buttons, and Crew lists the crews she checks; `/team/profile` sends staff to `/admin/profile`, which works inside the staff console. Fixed from the check: locked button names the real next step (Start work when on site); viewer wording on Today ("3 open jobs across the crews", "Sent back to the crew") and Crew ("Checks this crew's finished work", no "Your jobs are on..." line); staff sidebar initials now use `CrewText.Initials` (RK, not ER). `dotnet test` 187 pass. Phase 1 is fully browser-checked for member, leader and supervisor; waiting for the owner's review.
- **Placeholder sweep (2026-12-16, owner asked why some pages show only placeholders):** signed in as every test role and opened every page. Root cause of the blank page: a leftover preview script in `ui.js` rewrote any `[data-days]` element into "Closes <date> · N days left"; the dashboard's `<main data-days>` lost all its content, and the heatmap's 7/30/90 days buttons were renamed. Script removed. Also fixed: `resident/notifications.js` had a stray `});` so its tabs and "Mark all as read" never ran; the landing sample vote's stale "Closes Oct 31"; email and main job ran together in the Accounts table; plural grammar in the plain dashboard summary. Still sample content on purpose (not wired to the database yet): the public landing page (figures, activity, quotes, vote) and the public map ("4 sample incidents"). Test reports use drawings in `/images/samples` as their photos. `dotnet test` 187 pass.
- **Public pages connected (2026-12-16):** new `IPublicRepository` (Repositories/PublicRepository.cs) and `IPublicPageService` (Services/Reports/PublicPageService.cs), plus `Infrastructure/PublicText.cs`. Every query names the city itself because guests have no city: a signed-in person sees their own city, everyone else the first live city. **Public map:** the city's open reports plus fixes from the last 30 days (`FixedDaysOnMap`), never rejected, merged or withdrawn ones; no reporter names, no photos (category icons instead); pins built from the cards; `?report=12` picks one; guests' links go to log in then the report, residents' to report details, staff see the title only; signed-in visitors get "Back to my home" instead of the guest banner. **Landing page:** live figures for the year (fixes, average days to fix, % rated 4+, neighbours who voted; "-" with a plain label when there is nothing yet), a "recently fixed" strip, the 3 newest reports, resident quotes from 4-5 star rating comments (first name only, hidden when the resident turned off "Show my first name"), and the city's open question; a resident's vote is saved for real through `/resident/community/vote`. Empty states for each. `/` uses the same data. **Seeder:** test data closed a report without the "closed" history event, so nothing counted as fixed; `TestReportSeeder` now writes it and repairs old test databases on start. 6 new tests (`PublicPageServiceTests`); `dotnet test` 193 pass. Still preview copy on the landing page: the story intro ("Sample report"), the before/after illustration, and the footer line "A frontend preview...".
- **Landing page preview copy removed (2026-12-16):** header shows "Log in" to guests and "My home" (`RoleHome.For`) to signed-in people; staff get no "Report an issue" button, no bottom sign-up band, and the floating guide sends them home. Before/after slider uses the crew's real before and after photos of the city's newest fix (`IPublicRepository.GetLatestFixPhotosAsync`), captioned "{title}, {area}. Fixed {date}."; the drawing stays only until a fix has both photos. Story: invented street "Al-Zaytoun Avenue" removed, card caption now "How every report moves, from photo to fix". The "Example report" sign is now "Newest report" and opens it on the map. City-info dialog and footer lose the "frontend preview" lines; footer categories come from the database and open the map filtered (`/public/public-map?category=...`, handled in public-map.js); "All preview screens" link replaced by "Help and questions"; copyright year is live. 1 new test (194 pass). Note: in the test database the crew photos are the sample drawings in /images/samples, so the slider shows those until real photos are uploaded. The site-wide "Frontend preview" dialog in ui.js is unused by every screen (nothing has data-preview-action) and never shows.

### Session 14: 2026-12-17, Claude (Opus 5.5), audit Phase 2: what was left of the audit's screen list
- Asked for: "Start Phase 2". The audit file (`Downloads/RoadNa JO · bug audit and redesign - 1 · Audit.html`) has no phase labels; its 22 bugs and screens 1, 6 and 9 were done in Sessions 12-13. Phase 2 = the rest of its "Screens I change" list: 2 (short staff sidebars filled), 5 (Check work before/after slider) and 7 (reviewer sidebar: queue and shift). The audit had no mockups for these, so they follow the existing staff console style.
- **Did, sidebar work card:** reviewers and supervisors (the roles with a short menu) get a live card under the menu. Reviewer: "Your queue" (to review, critical or high, waiting for a free crew) and "Your shift today" (reports they reviewed since midnight Jordan time, how long the oldest report has waited). Supervisor: "Your checks" (waiting for your check, sent back for rework) and "You checked N jobs today". A link opens the queue / Check work unless you are on it. There is no shift table, so "shift" means today's work. New `Repositories/StaffWorkRepository.cs` (`IStaffWorkRepository`), `StaffBadges.Work` (`StaffWorkCard`, `StaffWorkLine`) and `StaffBadgeService.Waited`; markup in `_AdminSidebar.cshtml`, styles `.work-card*` in `app.css`.
- **Did, Check work slider:** the detail panel puts the newest before photo and the newest after photo on one frame with a drag line (range input, keyboard works, RTL mirrored with logical properties); shown only when both photos exist; every photo with who took it and when stays below. `Areas/Admin/Views/CheckWork/Index.cshtml`, `css/admin/check-work.css` (`.slide*`), `js/admin/check-work.js` (`showSlide`).
- **Verified:** `dotnet build` OK; `dotnet test` 197 pass, 4 live-AI skipped (new: 3 in `StaffBadgeServiceTests`). Browser at 1440 px as reviewer and supervisor (card counts match the pages), slider moves with arrow keys, Check work at 375 px has no sideways scroll.
- **Not done / next:** the audit's optional "Ideas" page was not in the exported file. Still open from earlier: real AI key, live GPS for vans, passkey on a real phone, stale README/deck numbers.
- **Sample "after" drawings fixed (same session, owner noticed the damage looked bigger after the repair):** `wwwroot/images/samples/road-sealed.svg` drew the crack sealant as a thicker dark line on the same path plus a black block at the edge, and `road-patched.svg` drew the patch as a near-black block; both read as more damage. Redrawn as one smooth, level patch with clean edges (and a straight rebuilt edge). Originals archived in `FrontEnd/archive/sample-photos-v1/`. Test data only; real crews upload real photos.
- **Security packages updated (2026-12-17):** `RoadNa.Web.csproj` Microsoft packages 10.0.14 -> 10.0.16 (Identity.EntityFrameworkCore, Diagnostics.EntityFrameworkCore, EF Core SqlServer, SqlServer.NetTopologySuite, Design, Tools, System.Security.Cryptography.Pkcs), all moved together so EF and Identity stay in step. Fixes GHSA-47j5-f64q-w7xc (moderate) and GHSA-fq9x-gv3c-8fxr (high), both ASP.NET Core denial of service, first patched in 10.0.16; `Microsoft.Extensions.Identity.Core` follows transitively. The 10.0.16 runtime is installed on this machine. Verified: build has no NU1902/NU1903 warnings, `dotnet list package --vulnerable --include-transitive` reports none, `dotnet test` 197 pass, no pending model changes, browser sign-in (wrong password refused, right one goes to /resident/home, resident sent away from /admin/dashboard). The global `dotnet-ef` tool was updated to 10.0.16 the same day. The server must run on runtime 10.0.16 or newer for the fix to apply there too.

### Session 16: 2026-12-21, Claude (Sonnet 5.5), side session: super admin page `/admin/ai-documents` (upload and manage the documents the staff AI chat reads)
- Asked for (by the parent session, owner's decisions): only the super admin uploads, edits, blocks, deletes and downloads documents; any file type may be offered, readable ones are turned into text, unreadable ones are refused with a clear message; per document a title, a city (or all cities), the staff roles that may read it and active or blocked; managers and others see nothing and the server answers 403.
- **Did, database:** `ai_document` and `ai_document_role` (migration `AiDocuments`, entity `Data/Entities/AiDocument.cs`, configuration `AiDocumentConfiguration.cs`, sets in `ApplicationDbContext.Ai.cs`); `DataBase/database-data.js` (+ the copy in `wwwroot/database/`) and `database.css` have the new group `ai`. 48 tables, 303 columns, 96 relationships, 8 groups. `dotnet ef migrations has-pending-model-changes` says no changes. Roles are a child table (not a comma list) to stay in third normal form.
- **Did, .NET (`Services/AiDocuments/`):** `AiDocumentService` (all rules), `AiDocumentRepository` (list without the big text column), `DocumentTextReader` + extractors (`PlainTextExtractor`: txt md csv tsv json xml yaml log ini; `HtmlTextExtractor`; `PdfTextExtractor` with PdfPig, the one new NuGet package; `OfficeTextExtractors` for docx, pptx, xlsx), `AiDocumentFileStore` (original saved under a random 32-hex name with no extension in `AI_DOCUMENT_ROOT_PATH`; delete and replace move the old file to `removed/`, nothing is ever deleted), `AiDocumentClient` (HTTP adapter to the AI service, `X-Api-Key`), `AiDocumentSync` + `AiDocumentSyncWorker` (every 30 s and 3 s after start; only works when a sync is due). Controller `Areas/Admin/Controllers/AiDocumentsController.cs`, view `Areas/Admin/Views/AiDocuments/Index.cshtml`, `css/admin/ai-documents.css`, `js/admin/ai-documents.js` (page JS only posts; `RoadNa.post` now also takes a `FormData`).
- **Why extraction is in .NET:** the web database is the source of truth and keeps the extracted text, so a document can be re-pushed at any time and the AI service needs no parsers, no uploads and no database access. Office files are read with System.IO.Compression + XmlReader (DTD prohibited, 100 MB cap per XML part against zip bombs) instead of adding the OpenXml package.
- **Refusals (always name the file and the reason):** images, scanned PDFs (no text layer), audio and video, executables, archives, old Word/Excel/PowerPoint/RTF/ODF (save as docx, xlsx, pptx or pdf), files whose name does not match their content (a .pdf that is not a PDF), binary content, files over `AI_DOCUMENT_MAX_MB`, text that stays empty. An unknown extension is accepted only when the content is plain text. Content is trusted by its bytes, never by its name or the browser's content type. Text is cut at 600,000 characters.
- **Security:** `[AllowRoles]` (admin only) on the controller, the six changing actions carry `[AllowSuperAdminAction]` (exceptions to `SuperAdminViewOnlyFilter`), the service checks again that the actor is an active admin with no city. Download is `application/octet-stream` + `Content-Disposition: attachment` + `X-Content-Type-Options: nosniff` + `no-store`, never served from wwwroot. **Behaviour change:** `AuthModule` `OnRedirectToAccessDenied` now answers plain 403 for non-GET requests and for `/admin/ai-documents/download`; GET pages still redirect as before. Menu item "AI documents" is only in the super admin sidebar (`_AdminSidebar.cshtml`, `access.js`).
- **Sync model (no `synced_at` column):** active documents are pushed with `PUT /documents/{id}` (version = `UpdatedAt.Ticks`), blocked and deleted ones with `DELETE`. The page asks `GET /documents` (3 s limit) and compares id + version: In sync, Waiting (AI service off or behind), Not in database (a ghost the AI service holds). If the AI service is off, saving still works and the page says it will sync when the service is back. "Sync now" and app start use `POST /documents/sync`, which replaces everything held there with what the database says.
- **AI service:** `app/rag/managed.py` (`ManagedDocuments`, one json file per document in `data/managed/`, atomic writes, loaded at start so a restart keeps them), `DocumentStore.add_managed/remove_managed`, `VectorIndex.remove_where`, endpoints `GET /documents`, `PUT/DELETE /documents/{id}`, `POST /documents/sync`, `POST /documents/reload` (all behind the key). Hand-made files in `data/<city>/` and `data/shared/` still work; same filter-before-score by city and role; `data/managed` is not read as a city. The answer's `Sources:` line shows the document title. Hot reload: a pushed or removed document changes the next answer, no restart.
- **Verified:** `dotnet build` OK; `dotnet test` 245 pass, 4 live-AI skipped (new: 23 `TextExtractionTests`, 17 `AiDocumentServiceTests`); `python -m pytest` 117 pass (17 new in `tests/test_managed_documents.py`: other city, wrong role, super admin with city 0, blocked and deleted never reach an answer, restart keeps documents). (An earlier run had 29 other tests failing for a missing `ICurrentUser` in their setup: another session was changing it at the time; they pass in the final run.)
- **Tools and patterns used:** repository + unit of work, `Result`/`Result<T>`, view models, `IFeatureModule` auto-registration, `IOptions` from `.env`, strategy pattern (`ITextExtractor`), adapter with graceful degradation (`IAiDocumentClient`), background worker (`BackgroundService`), magic-byte checks, filter-before-score RAG, atomic file writes, EF Core migration. Where later tools would fit (not added): Docker (AI service and SQL Server as containers), RabbitMQ (queue the pushes so a save never waits for the AI service; the worker then consumes), Nginx (HTTPS, upload size limit on `/admin/ai-documents`, keep the AI service port closed), CI/CD (run `dotnet build`, `dotnet test`, `pytest` and `has-pending-model-changes` on every push).
- **Live check (2026-12-21, my own copies on ports 5181 and 8001, test accounts, NVIDIA model from `AIService/.env`):** signed in as `admin@roadna.test` in the browser pane. Pasted a text document for Greater Irbid readable by managers only, and uploaded `night-rules.md` for all cities and roles: both showed "With the AI". `photo.png`, a fake `fake.pdf` and an `.exe` stub were refused with messages naming the file. Download came back `attachment`, `application/octet-stream`, `nosniff`. As `manager@roadna.test`: no menu item, the page redirects away, all six POST actions and the download answer 403, and the chat answered from the pasted document ("Sources: Irbid bluefalcon approval rule, ...") and from `night-rules`. After the admin blocked the pasted document the manager's next answer no longer used it; then both documents were deleted from the page (original moved to `App_Data/ai-documents/removed/`, `AIService/data/managed` empty). **Two bugs found by this check and fixed:** (1) another session's "working city" filter on `app_user` hid the super admin's own account from the service, so every change was refused: the controller now carries `[AllCities]` (test added); (2) the app's "not found" status page replaced the 403 with a 404, so `OnRedirectToAccessDenied` now switches the status page off for those answers.
- **Not done / next:** the "Edit" and "Replace file" dialogs and an upload of a real pdf, docx, xlsx or pptx were not clicked through in the browser (covered by unit tests only); see the live check line above. Old `.doc/.xls/.ppt` are refused, not read (would need a binary parser). Images are refused (no OCR).

### Session 17: 2026-12-21, Claude (Sonnet 5.5), owner's bug list: super admin works inside any city, one sidebar, city maps, bell, AI chat
- **Why:** the owner sent screenshots: the super admin could only look, the crew screens opened a second sidebar, the dashboard merged every city's departments, maps centred on Irbid, the bell did nothing, and the AI chat said "Write your question first." to "hi".
- **Super admin acts as a manager of a "working city".** The city comes from the cookie `roadna_city`, checked on every admin request by `WorkingCityMiddleware` (must be a live city, else the first one). `CurrentUser.MunicipalityId` returns the person's own city, or for the super admin the working city; endpoints marked `[AllCities]` (Accounts, Municipalities, AI documents, the switcher) get null = every city. `ICurrentUser.WorkingCityId` is the working city even on those screens (the sidebar switcher uses it). `CityManagers.Manages/CityOf` lets the services treat the super admin as the manager of that city. `SuperAdminViewOnlyFilter` now only blocks the super admin's writes in the Resident and Team areas (they stay crew and resident actions). `access.js` gives the admin full rights on `admin/*`; `tenants.js` is gone from `_AdminLayout`. A person can always read their own `app_user` row through the city filter.
- **One sidebar:** `Areas/Team/Views/_ViewStart.cshtml` picks `_TeamLayout` (crew shell) for team members and leaders and `_TeamStaffLayout` (staff sidebar + crew page) for everyone else.
- **Maps:** `map.js` reads `<meta name="roadna-city-center">` (from `CityCenters`, partial `_CityCenterMeta`) instead of a fixed Irbid; checked in the browser for Amman (ops map). The live map has its own city picker; its "Back to all of Irbid" label is now "whole city". Heat map, City 3D and public map were not re-checked for a non-Irbid city.
- **Bell:** opens `/admin/notifications` (real notifications, "mark all read"), dot from `StaffBadges.UnreadNotes`.
- **AI chat:** greetings and thanks answered without the model; questions of 1+ characters are accepted (.NET and Python); `chat_top_k=5`, `chat_min_score=0.10`; plural stem "ies"; when the model is slow the plan-B answer is the closest text cut at a sentence end with its title. **Finding:** the NVIDIA model `qwen/qwen4-35b-a3b` now often times out (20+ s), and other free models returned 400/404/timeouts, so most chat answers on this key are plan-B text. Retrieval is still word matching; real embeddings (e.g. NVIDIA `nvidia/llama-3.2-nv-embedqa-1b-v1`) are the next step.
- **Checked:** `dotnet test -c Release`: 245 passed, 4 skipped. `pytest`: 117 passed. Browser as the super admin: dashboard for Irbid and Amman (own department list per city, AI summary shows), switcher, bell and notifications page, team tasks inside the staff sidebar, ops map centred on Amman, Accounts (36 rows) and Municipalities load for every city, the staff chat greets and answers through the web app.
- **Not checked:** other roles' pages after these changes, the resident wizard in a browser, the City 3D and heat map for non-Irbid cities, the Team pages' CSS at phone width. The web app's `.env` points at the AI service on port 8000, which another session started with older code: restart it (`AIService`, `uvicorn app.main:app --port 8000`) to get these chat fixes.
- **Tools/patterns:** Strategy and fallback (AI), Adapter, Result, Repository and Unit of Work, global query filter, middleware, filter attribute. Docker, RabbitMQ, Nginx and CI/CD were not added; they would fit as before (Docker for the AI service, a worker for AI calls, Nginx in front, CI to run both test suites).

- **Session 17 addendum (chat widget):** the staff AI chat (`wwwroot/js/ai-chat.js`, styles in `wwwroot/css/app.css`) keeps the RoadNa roundabout look (roundabout button with the car, dark teal header with the road strip, roundabout avatar whose car circles while it thinks, the road "looking it up" sign, the burst opening) and gains what chat assistants have: a first screen with three starter questions, user bubbles on the right, source chips and Copy under each answer, follow-up chips in one scrolling row, Try again on errors, a jump-to-latest button after scrolling up, an auto-growing message box (Enter sends, Shift+Enter new line, counter near the limit), a new-chat button, a mistakes note and a full-screen sheet on phones. New class names start with `rai-` because `ai-box`, `ai-note` and `ai-text` are used by other pages. Checked in the browser at desktop and phone size. Scripts and styles are now sent with `Cache-Control: no-cache`.
- **Session 17 addendum (AI documents for several cities):** the AI documents page now picks cities with checkboxes like the roles: "All cities" (no city rows, so it also covers cities registered later) or any set of cities. New table `ai_document_municipality` (document_id, municipality_id) replaces `ai_document.municipality_id`; migration `20261221124641_AiDocumentCities` copies each document's old city first. The web app pushes `municipalityIds` (empty = every city) and the AI service filters on it; older saved copies with one `municipalityId` still load. Database design file updated (49 tables). Tests: .NET 247 passed (4 skipped), AI service 120 passed. Checked in the browser: add for Irbid + Amman, edit dialog ticks, back to All cities, delete; the AI service answered Irbid and Amman staff and not Zarqa. Restart both the web app and the AI service on port 8000 to use it.
- **Session 17 addendum (full RAG pipeline in the AI service):** the staff chat's search was rebuilt end to end (details and measurements in `AIService/README.md`). Chunking by heading trail with sentence overlap (900 characters, Arabic and English sentence ends). Real embeddings: `Qwen/Qwen3-Embedding-0.6B-Q`, run locally with fastembed on the CPU (NVIDIA's embedding and rerank models were all degraded, gone or not on the account). Passage vectors cached in `AIService/.index/` (SQLite). Hybrid search: cosine plus BM25 with Arabic normalisation, merged with Reciprocal Rank Fusion, then reranked by `BAAI/bge-reranker-v2-m3-int8` with a -6.8 cut-off and at most 2 passages per document. The city and role filter still runs before any scoring. Answers cite `[1]`, `[2]` and the `Sources:` line lists only cited titles, separated by `;` (`ai-chat.js` now keeps titles with commas whole). When the model fails, the reranker picks the best sentences to quote. If a model cannot load, the service falls back to word matching and `/health` says so. Evaluation set `AIService/eval/retrieval.jsonl` (34 questions, 11 Arabic): hit@1 went from 0.63 (word matching) to 1.00 and off-topic or not-allowed questions from 1/4 to 4/4 correctly found nothing; about 1.8 s per question on this CPU. The chat model in `AIService/.env` was changed to `nvidia/nemotron-3-nano-omni-30b-a3b-reasoning` because `qwen/qwen4-35b-a3b` no longer answered. Document indexing in the web app now waits up to 10 minutes (about 0.4 s a passage). Models (about 1.7 GB) are in `AIService/.models/`, git-ignored with `.index/`; `fastembed` and `numpy` added to `requirements.txt`. Tests: AI service 146 passed plus 1 real-model test (run with `RUN_MODEL_TESTS=1`), .NET 247 passed (4 skipped). Live check in the browser: an Arabic question answered in Arabic with its source, a two-part English question cited two documents. Restart the AI service on port 8000 (and the web app for the longer indexing limit).
- **2026-12-22 (README):** the root `README.md` now has the run steps for the AI service and the website, the health checks, the test accounts table (no password), and the test commands; the folder table was updated (BackEnd and AIService are built).
- **2026-12-22 (City view hover):** building labels in `/admin/city` jumped back and forth on hover because `scale` in `.city-label:hover` also scaled the position that `overlay.js` sets with `transform`. The scale was removed (`css/admin/city.css`); the teal ring stays. Never use `scale`/`rotate` on a `.cw-pin` element.

### Session 2026-12-22 - dark theme, City view on real data, sidebar logo

- **Dark theme:** every stylesheet uses `light-dark()`; `js/theme.js` switches `<html data-theme>` with a bubble animation (View Transitions, ported from the owner's NopCommerce NeonDark theme; it replaced the first "streets" one); the button is the `_ThemeButton` partial. In the City view the dark theme is night.
- **City view (`/admin/city`) has no simulation any more.** `js/cityworld/live.js` draws the city's real open reports and crews; `/admin/city/live` is polled every 10 s; a job changes only when the team leader changes it (On my way, Arrived, In progress, sent for check). Van places are illustrative (no GPS). `cityworld/sim.js` is no longer imported by the City page.
- **3D Map:** no invented arrival or arrival times; a van "on the way" stops short until "Arrived"; same 10 s refresh.
- **Roles:** manager watches the crews and keeps the manager's own decisions (escalations, votes, ads, budget); the reviewer now has City and Map and can only assign from them. Super admin acts as the manager.
- **Sidebar logo** (admin and team) opens the site's home page `/`.
- **Also:** crew tag text in the City drawers is readable again.
- **Checked:** 247 .NET tests pass (4 skipped); live-city logic driven in the browser with made-up data; public pages in dark. Later the same day: City and 3D Map opened as reviewer and as manager (reviewer can assign, manager cannot); fixed the side panel redrawing under the pointer and aligned "free crew" with the server's rule. No assignment was actually submitted. Other signed-in pages in dark are still unchecked.
- **New:** `README-QUICK-START.md` (test accounts with password, how to run everything).

### Session 2026-12-22 - real email (SMTP)
- `SmtpEmailService` (MailKit 4.18.0) is used when `SMTP_ENABLED=true`, else `LogEmailService`. `.test` addresses are only logged; send failures are logged, not thrown.
- **Turned off again the same day (owner's decision):** `SMTP_ENABLED=false` and the account lines are blank, as before. Gmail had refused the sign-in (`534 WebLoginRequired`), and no email was ever sent. The sender code stays ready.

### Session 2026-12-22 - daily AI analysis cards (local model)
- **What:** one card design on Dashboard, SLA & orders, Finance, Heatmap, Community and Volunteer work: status, headline, short analysis, key figures, bars, "Do today", "Suggested this week", when it was written and when the next one comes. States: ready, first one being written, no data yet, model not available.
- **Why the cards cannot disagree:** one analysis per city per day, written in one call and saved in one row of `ai_briefing` (new table, 50 tables; migration `AiBriefing`). Each page shows its own part of that row. The dashboard also collects the steps of the other subjects, in the same words.
- **Who decides what:** numbers, levels and next steps come from C# rules (`Services/Briefings/Sections/*Source.cs`). The model only writes the headline, the analysis and the reason for each step. Role rules are those of the page (`BriefingSections`), so money never reaches a supervisor.
- **When:** `BriefingWorker` looks every 5 minutes and writes a city's analysis when it is 24 hours old. If the model was off, plain figures are shown and it tries again after 10 minutes. Old rows are kept as history. `ActingCity` gives the worker's scope a city, so the city filters work without a signed-in person.
- **Model:** `qwen3.5:9B` through Ollama on this computer (`AIService/app/llm/ollama_provider.py`); nothing leaves the machine. gemma4:12b wrote slightly better but took about three times as long; qwen3.5:4b was weaker.
- **Removed:** the old AI summary on the dashboard with its Regenerate button, the finance "AI analysis" and the browser-made "Suggestions" panel (they could contradict each other). Dashboard: categories now sit beside the chart. Finance: volunteer help sits beside the month chart, and a script error that stopped the repair list when there was no volunteer help is fixed.
- **Checked:** 252 .NET tests and 164 Python tests pass. Live run with the real model for Irbid; all six cards seen in light at desktop width, the dashboard card also in dark and at phone width. Finance, Community and Volunteers were seen with temporary rows, removed afterwards.
- **Open:** after somebody finishes a step, the card still shows it until the next analysis.
- **Tools/patterns:** Strategy (`IBriefingSource`, `LlmProvider`), Repository, Unit of Work, hosted background worker, View Component, fallback, layered checks on the model's answer. Not added: Docker (would package the AI service and Ollama), RabbitMQ (one message per city instead of the 5 minute check, once there are many cities), Nginx, CI/CD (run both test suites on every push).

### Session 2026-12-22 - chat and report check on the local model
- **What:** `AI_SERVICE_PROVIDER=ollama` is now the default and is set in `AIService/.env`. The cards, the staff chat and the report check share one local model (`qwen3.5:9B`); no report, question or budget goes to an online API. The NVIDIA and Anthropic providers stay in the code as options.
- **Cold start:** the service loads the model when it starts and keeps it for 2 hours after its last answer. A report only waits 4 seconds; if the model is not loaded yet, that report gets the rule-based check and the load continues in the background for the next one (`OllamaProvider.load_in_background`).
- **Chat:** answers only what was asked (before, it added other facts from the same document). Special spaces the online model sometimes wrote are turned into normal ones.
- **Checked:** 252 .NET tests, 165 Python tests and the 4 live tests (twice) pass. Report check about 1 s (was about 4 s and sometimes too late), chat 2 to 4 s (was about 6 s).
- **Open:** the model answers one request at a time. While a city's daily analysis is being written (20 to 50 seconds), a new report can fall back to the rules and a chat question can wait or quote the document.

### Session 2026-12-22 - volunteers on reports, help received, volunteer profile
- **Report link:** a volunteer ad has an optional "For which report?", and an offer is accepted for a report or for an ad. One report can have many helpers, some with work and some with resources; the manager accepts each one.
- **Help received:** the manager records hours or items for an accepted applicant, and hours and/or items for an accepted offer. These hours count in Finance and on the volunteer page. Once help is recorded, the application cannot be withdrawn.
- **"Volunteers on this report":** one view component (`ViewComponents/ReportHelpViewComponent.cs`) on Review and assign, Check work, Archive and the crew's task page. Residents see only a number on their report, for example "2 volunteers helped", never names.
- **Volunteer profile:** `/resident/volunteer?tab=profile`: work and/or resources, skills, free days and times, and the municipalities they are available for. Each chosen city sees them in Volunteer work > Volunteers (filters by kind and day; no phone or email) and can invite them to an open ad. An invitation is only a notification: they apply, and the manager accepts.
- **Rules kept:** signing the home city's current policy covers every city; offers still go to the home city. Someone who withdrew can apply again; a declined person cannot.
- **Database:** migration `VolunteerProfileAndReportHelp`: new tables `volunteer_profile` and `volunteer_profile_municipality` (52 tables), new columns on `volunteer_offer` and `volunteer_application`. `DataBase/database-data.js` updated.
- **Also fixed:** the crew task page opened by staff had cards without padding.
- **Checked:** 259 .NET tests pass (4 live AI tests skipped). Whole flow done in the browser as resident and manager, light and dark, desktop and phone; test records removed afterwards. The list on Review and assign was wired but not seen with data.
- **Tools/patterns:** Repository, Unit of Work, Result, View Component. Not added: RabbitMQ (would send invitations in the background), Docker, Nginx, CI/CD (would run the tests on every push).

### Session 2026-12-22 - new design, phase 1 (look and plan) and the owner's decisions
- **Asked for:** put the approved design from `../RoadNa-design-pack` (next to the repo, not in it) on the existing pages, one phase at a time. `PROMPT-FOR-CLAUDE-CODE.md` in that folder holds the rules. Phase 1 changed no project file.
- **Before pictures:** `../RoadNa-before` (outside the repo).
- **Decisions made by the owner:**
  1. **New numbers:** in phase 4, with the dashboard and not before, add read-only counting for exactly five things: crews today with done jobs, work that came back, spread of ratings, when people report, this week against last week. Only data we already have: no new tables, no migrations, no change to how reports, crews or roles work. Add tests, keep the city filter and the role rules, and show a clear empty state when there is not enough data. After the dashboard works, the daily AI analysis gets the same numbers from the same service; show the owner before starting that AI part.
  2. **Sidebar (changed by the owner on 2026-12-23, before phase 9):** normal staff pages from 1024 px have a wide menu (264 px) with the page groups, and a top bar with search, look button, bell and person. Map pages have the narrow menu (72 px, icons only), with look, bell and person at its foot. Below 1024 px there is a top bar with menu, logo and bell, and the menu opens as a drawer. One group is open at a time. City view and Live map are pages in the Map group; there is no Classic, City, Map switch in the menu. Details: the "staff frame" entry below.
  3. **Crew phones:** add the AI chat, opened from the top bar.
  4. **Residents:** see only Received, In progress, Fixed, or Rejected with a reason. No crew names and no promised time.
- **Also decided:** archive, notifications and the staff profile are in phase 5. The home page story uses the film from the pack, not the live 3D. When the site is run for tests, the AI service starts first.
- **Phases (stop after each one for the owner's OK):** 2 foundation (colours, three themes, type, parts, logo, splash, loading, a simple Look choice on the staff profile); 3 staff sidebar, header and AI chat; 4 dashboard, AI card and the five numbers; 5 review, check work, deadlines, team tasks, archive, notifications, staff profile; 6 maps; 7 votes, volunteers, budget, cities, accounts, AI documents; 8 crew phone; 9 residents; 10 home, account pages, help, public map, 404; 11 last check.
- **Left out, because the code has no data or feature for it (waits for later):**
  - Everywhere: photos of people (initials are used), search by vehicle plate.
  - Dashboard and AI: vehicles ready, "late by 6 pm" forecasts, weather, action buttons on the AI's steps.
  - Review and Check work: "96% sure", minutes to reach a job, "Ask resident", AI comparison of photos.
  - Budget and Archive: approving payments, vehicle costs, Export to Excel.
  - Maps: close a street, ask for a photo, real distance or arrival time.
  - Staff and super admin: quiet hours, how to be notified, changing your photo, city setup progress, questions per AI document.
  - Crew phone: hours worked, breaks, vehicle problems, messages from the supervisor.
  - Residents: crew names, promised times, text message and weekly email switches.
  - Home page: sample numbers and the picture of the staff dashboard. Real numbers stay.
  - The 14 screens in section 10 of the prompt.
- **Newer than the design, so kept and restyled:** volunteers on reports, help received, the volunteer profile.
- **Problems found, fixed in their phase:** Team tasks opened by staff shows every sidebar link (`_TeamStaffLayout` does not load `access.js`; phase 3); the SLA targets table is squeezed at 1440 px (phase 5); the comment box on the resident's report page is too narrow (phase 9).

### Session 2026-12-22 - new design, phase 2 (foundation)
- **Colours and looks:** all colours are tokens at the top of `css/base.css` (page, cards, text, accent, one family per status). Three looks through `<html data-theme>`: dark, light and glass. Glass works on staff and crew screens only (`ViewData["Staff"] = true` in the four staff layouts, meta `roadna-glass`); a public or resident page shows dark instead. Without a saved choice: dark for staff and crews, light for residents and guests. A saved choice always wins (`js/theme.js`, localStorage `roadna-theme`).
- **Rules for new CSS:** use the tokens, never a colour of your own. Text on a tint uses the `-ink` token of the same family; white text on red or green uses `-solid`. Anything that floats (menu, dialog, sticky bar) uses `--popover`, because `--surface` is see-through in glass. Crew pages load `crew.css`, not `app.css`.
- **Shared parts restyled:** buttons (new `.btn--now`, amber, for the crew's main step), chips, priorities, fields, switches, segmented buttons, tables, cards, dialogs, titles. Small text is at least 13 px, except on the two map screens and the drawn home story (their own phases).
- **Logo:** `_Logo.cshtml` (whole name) and `_LogoMark.cshtml` (the road R) are the only two places it is drawn. New tab icons (staff has a dark one), phone icons in `images/icons`, `roadna.webmanifest`.
- **Splash and loading:** `_Splash.cshtml` + `js/splash.js` (first visit only, 2.3 s, a tap or a key skips it). `_Loader.cshtml` + `js/loader.js` (road R after half a second; after 8 s it explains, with "Try again" for links only, so a form is never sent twice).
- **Look choice:** card "Look" on the staff and crew profile. Saved in the browser, not in the account.
- **Fixed on the way:** squeezed comment box on the resident's report page, view-only bar hidden under the menu button on tablets, crew status tags that could not be read in dark, titles with an icon on its own line.
- **Checked:** every page in light and dark at 1440, light and dark at 768, dark at 1024, light at 390, staff pages in glass, and 12 windows: no sideways scroll, no script errors, no missing files. Text contrast measured; what is left is the text on the login artwork (the script cannot see the picture; read by eye) and decoration on the home story (phase 10). Splash, loader, looks, keyboard focus, Escape and reduced motion tested. 259 .NET tests pass (4 live AI skipped), 165 Python tests pass (1 skipped). The build still has its 2 old warnings.
- **Not checked:** a real phone, Safari and Firefox, a screen reader, Arabic pages.
- **Pictures:** `../RoadNa-before` and `../RoadNa-after` (outside the repo).
- **Good to know:** a copy of the site that runs without its AI service or Ollama rewrites the daily analyses with plain figures every ten minutes, for every copy that uses the same database. On 2026-12-22 this was the open Debug copy: nothing was running on port 8000. Start Ollama and the AI service first.
- **Tools/patterns:** design tokens (CSS variables), partial views as the single source of the logo, progressive enhancement (without scripts the pages still work). Not added: Docker, RabbitMQ, Nginx (could cache the stylesheets and pictures), CI/CD (could run the picture and contrast check on every push).
- **Next:** phase 3 (staff sidebar, header and AI chat), after the owner's OK.

### Session 2026-12-22 - new design, phase 3 (staff menu, page header, AI chat)
- **Menu (its layout was replaced on 2026-12-23, see the "staff frame" entry):** `Sidebars/_AdminSidebar.cshtml` + `css/staff.css` + `js/staff-menu.js`. Wide with groups (Reports, Crews, Map, Votes and volunteers, Budget, Platform) on normal pages. A strip of icons on Operations map, Heat map, City and 3D map, and from 721 to 1024 px; anyone can also make it small, and the browser remembers it. On phones a top bar opens the whole menu. City and 3D map have no menu on phones, as before. Only pages that exist are in it. Badges, bell, search, the super admin's city switcher and Classic, City, Map are kept.
- **Links per role:** `RoadNaAccess.NAV` in `js/access.js` decides which links show, on every staff page and now on Team tasks too. A new staff page must be added there as well as in the menu. This only hides links: the server still decides who may open a page (`[AllowRoles]`).
- **Page header:** the small line above the title is gone, and titles match the menu: Check work, Community votes, Dashboard, Budget and costs, Heat map, Cities, Deadlines. Addresses did not change.
- **AI chat:** `css/ai-chat.css` holds the chat colours of the design's `tokens.css` for the three looks, with a solid colour when there is no blur or the person asks for less transparency. The road R is the button; a car drives along it only while an answer is looked up. Kept: starter and follow-up questions, sources, Copy, Try again, new chat, counter. New: wide button, a "1" when an answer arrives after the chat was closed, "No connection". Left out: "Show me" and everything the server cannot do. The crew phone chat is phase 8.
- **Also fixed:** the extra `}` and the pulsing dot in `css/resident/report-details.css`.
- **Rule from the owner for the next phases:** when a page is restyled in its phase, replace its old colours such as `#059669`, `#64748b` and `#f59e0b` with the tokens. Two are still in `app.css` (`.minimap__pin`).
- **Checked:** the four staff roles (links on their pages and on Team tasks, what the server opens); 27 staff page views in dark and light at 1440, dark at 1024, light at 768, dark at 390, and glass at 1440, 768 and 390; 100 behaviour checks (keyboard, Escape, focus, less motion, less transparency, real answers in English and Arabic). Tests: 259 .NET passed and 4 live AI tests skipped; 165 Python passed and 1 skipped.
- **Not checked:** Firefox (not installed), Safari, a real phone, a screen reader.
- **Pictures:** `../RoadNa-after/phase-3` (outside the repo).
- **Tools/patterns:** partial views, one list of links per role, design tokens, progressive enhancement. Not added: Docker, RabbitMQ, Nginx, CI/CD (could run the picture and behaviour checks on every push).
- **Next:** phase 4 (dashboard, AI card and the five numbers), after the owner's OK.

### Session 2026-12-22 - new design, phase 4 (dashboard, AI card, five numbers)
- **Dashboard** (`Areas/Admin/Views/Dashboard/Index.cshtml`, `css/admin/dashboard.css`, `js/admin/dashboard.js`, `ViewModels/DashboardView.cs`): order is AI card, reports this week (the only teal card) beside your decisions, where the open reports are, fixed on time, load by department, due next, crews today, work that came back, what people report, busiest areas, when people report, resident rating. It opens on 7 days (was 14); 14 and 30 days stay. The supervisor sees the numbers but no decision form.
- **Five numbers:** `Repositories/TrendRepository.cs` + `Services/Figures/TrendService.cs` (`ITrendService.GetAsync()`). Read only, no migration, every query starts from or joins a table with the city filter. A week is 7 Jordan days including today, compared with last week up to the same day and hour.
- **Too little data:** a percentage needs 10 reports last week, work that came back needs 5 checks, a rating needs 5 votes, the busiest time needs 20 reports. Below that the card says so in words.
- **AI card** (`Views/Shared/Components/AiBriefing`, `css/admin/ai-briefing.css`): one card for the six pages, four states: being written, nothing to analyse, written by the model, plain figures without the model.
- **Also fixed:** chart days are counted in Jordan time (a report sent after midnight used to land on the day before); the account button at the bottom of the menu shows its arrow; the greeting comes from one place, `AmmanTime.Greeting`.
- **Helpers:** `data-h`, `data-left` and `data-top` in `js/ui.js` set a height or a place in percent, so views need no inline style.
- **Checked:** the five numbers against a direct SQL query for Greater Irbid, on the real database and on a filled test copy (same results). Dashboard in dark, light and glass at 1440, 768 and 390 and dark at 1024; tables measured at 12 widths from 390 to 1920 (nothing cut off); the AI card on its six pages; text contrast; manager, supervisor, reviewer and super admin in another city. Tests: 271 .NET passed and 4 live AI tests skipped; 165 Python passed, 1 skipped.
- **Not checked:** Firefox (not installed), Safari, a real phone, a real screen reader.
- **Known:** the AI text counts the last 7 x 24 hours and the card counts 7 Jordan days, so they can differ a little (40 and 38 on the test copy). The AI part below fixes it.
- **AI part:** done in the next entry.
- **Pictures:** `../RoadNa-after/phase-4` (outside the repo).
- **Tools/patterns:** repository and service, one source for each number, view component, charts drawn on the server as SVG and CSS, container queries. Not added: Docker, RabbitMQ (could run the daily analysis per city), Nginx, CI/CD (could run the tests on every push).
- **Next:** the AI part (next entry), then phase 5 after the owner's OK.

### Session 2026-12-22 - new design, phase 4 continued (daily AI card on six pages, animations)
- **Names:** the dashboard links say "All deadlines" and "Heat map", like the menu.
- **One source for the numbers:** the daily analysis reads `ITrendService`, the same service as the dashboard. New facts: this week against last week and the jobs each crew finished yesterday (dashboard), work that came back (Deadlines), busiest time (Heat map). Same "too little data" limits as the dashboard. "Crews today" is not used, because the analysis is written at 6 am.
- **Written at 6:00 am Amman time** (`BriefingWorker`). If the site was off at that time, it is written at start. No new table, no migration.
- **Steps check themselves** (`Services/Briefings/BriefingProgress.cs`, `StepKey.cs`): when the page opens, the same C# rules run again. A step that is really done shows as done and the headline changes by rule, without calling the model. At most three steps for today; the rest are under "Suggested this week", below, in two columns on wide screens.
- **"Since yesterday"** compares up to three figures with the last saved analysis of an earlier day, and is hidden when there is none. Two figures that read the same show "the same", never an arrow. **"Why?"** shows the saved fact, not text from the AI. The dashboard card has no bars.
- **Prompt** (`AIService/app/services/briefing_prompt.py`): written before the shift, menu names for pages, and it may not say that crews are busy or free, because no fact says so. The same goes for the weather: a sentence about rain or storms is removed unless a fact mentions it (`WEATHER` in `briefing.py`).
- **Animations** (play once, then rest; nothing moves with reduced motion): the road line on the AI card drives for about 5 seconds at open and again under the pointer or keyboard focus; a step finished since the last look in this browser changes its number into a tick and the bar fills (`js/admin/ai-briefing.js`); dashboard charts draw once when they come into view (`data-draws`, `js/admin/dashboard.js`), each under 1 second, with the numbers readable from the start.
- **Sending buttons:** `RoadNa.sending(work, button)` in `js/ui.js`. The button keeps its size, shows the road, then a tick, and ignores a second press. `RoadNa.post` and plain POST forms use it by themselves. Use it for every new button that saves or sends.
- **Checked:** 285 .NET tests passed and 4 live AI tests skipped; 166 Python passed and 1 skipped. A real analysis by the local model on a filled test copy. The six pages in dark, light and glass at 1440, glass at 1024, light at 768 and dark at 390, no contrast failure. 23 motion checks in Edge. Sending buttons: approve, assign, log in, resident vote and a crew step, each pressed twice, one request each. Which cards each role sees, and that another city shows nothing of Irbid.
- **Not checked:** Firefox (not installed), Safari, a real phone, a real screen reader. The other sending buttons use the same code but were not pressed one by one.
- **Known:** the figures and bars on the AI card are from the time it was written, so after some work is done they can differ from the live cards below. "Done since your last look" is remembered per browser, not per account.
- **Animations for later phases (owner's list, do not forget):**
  - Phase 5: the before and after photos wipe once.
  - Phase 6: a new report's pin lands once.
  - Phase 8: the crew's step bar fills to the new step.
  - Phase 9: the status road fills to the new step, and the Send and Fixed icons draw themselves.
  - Phases 5 to 10: take out the old endless effects listed in `pages/Motion.html` of the design pack: the cartoon street loop on log in and register, bobbing pins on the home cards, floating icons in "how it works", breathing dots and pulsing rings on badges and live pills, the shine on the log in button, the form shake on log in and register, and every card sliding up on log in, home and dashboard. To find them: search `infinite` in `wwwroot/css`.
- **For phase 7:** `Accounts/Index.cshtml` still says "Heatmap".
- **Pictures and recordings:** `../RoadNa-after/phase-4-ai` (outside the repo).
- **Tools/patterns:** one source for each number, rules instead of a second AI call, view component, IntersectionObserver, progressive enhancement. Not added: Docker, RabbitMQ (could run one analysis per city), Nginx, CI/CD (could run the tests on every push).
- **Next:** phase 5 (review, check work, deadlines, team tasks, archive, notifications, staff profile), after the owner's OK.

### Session 2026-12-22 - new design, phase 5 (review, check work, deadlines, team tasks, archive, notifications, staff profile)
- **Two fixes first:** for the manager the AI step says "Decide on RN-..." and links to "Your decisions" (`/admin/dashboard#escalated`); the supervisor keeps the old words. Report and job numbers never break over two lines: `js/ui.js` wraps them in `<rn-number>`, also in text a script writes later.
- **Review and assign:** three columns (reports, the open report with photo and map, who can fix it). Each urgency shows the city's own promise in hours or days. Merge, turn down with a reason, change the kind of work, waiting list, emergency and volunteers all stay.
- **Check work:** the before and after photos wipe once per job when they come into view (1.1 seconds, `@property --pos`), then the line can be dragged or moved with the arrow keys. "How this job went" lists given, sent, sent back and approved (`CheckItem.Steps`, read only).
- **Deadlines:** time bars (full at 12 hours) instead of the table, All / Close / Late, "More time" and "Escalate" windows, and new target fields that are no longer squeezed. "More time" used the server action that already existed for City mode. The supervisor no longer sees the wrong "View only" bar here.
- **Team tasks:** staff get their own view (`Areas/Team/Views/Tasks/_StaffTasks.cshtml`); the crew view is unchanged.
- **Archive:** cards with the after photo (or a small map), and a window with photos, facts and history.
- **Notifications and staff profile:** new look. `Views/Shared/_PasswordForm.cshtml` is shared with the crew profile.
- **Helpers:** `Infrastructure/DurationText.cs` (a length of time in words), `Infrastructure/CategoryLook.cs` (icon of a kind of problem), shared pieces in `css/staff.css` (`.figs`, `.sq`, `.urgency`, `.notice`, `.look-only`). A page with its own `.look-only` note does not get the yellow bar of `access.js`.
- **No migration and no new table.** New reads only: photos and crew in the archive, steps of a job, crews of a supervisor.
- **Old effects and colours:** no endless effect is left on these seven pages except the road line on the AI card, which runs only under the pointer or focus. `#059669`, `#64748b` and `#1f2933` are gone from `map.css` and `app.css`.
- **Left out, because the code has no data or no action for it:** photos of people (initials instead), a "No crew" filter and a six-month chart on Deadlines (the last 30 days stay), "What the AI sees" on Check work, "Export to Excel" on Archive, "How we tell you" on Notifications. A staff "add a report" button does not exist today, so there was nothing to keep.
- **Checked:** every action pressed on a filled test copy (assign, merge, turn down, approve, send back, more time, escalate, targets, mark as read, save profile), except emergency, waiting list, withdraw and password change, which were not submitted. Reviewer, supervisor, manager, super admin and crew leader; dark at 1440 and 390, dark at 768, light and glass at 1440: no contrast failure, no sideways scroll, no script error. Numbers measured on 18 role and page pairs at 360 px. Tests: 298 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **Not checked:** Firefox (not installed), Safari, a real phone, a real screen reader.
- **For phase 7:** `Accounts/Index.cshtml` still says "Heatmap".
- **Pictures and recording:** `../RoadNa-before/phase-5` and `../RoadNa-after/phase-5` (outside the repo).
- **Tools/patterns:** partial views, small helper classes, server-made bars, IntersectionObserver, container queries. Not added: Docker, RabbitMQ, Nginx, CI/CD (could run the tests and these page checks on every push).
- **Next:** phase 6 (maps; a new report's pin lands once), after the owner's OK.

### Session 2026-12-22 - four fixes after phase 5
- **Residents never see a promised date.** "More time" now tells them "The repair of RN-... needs more time.", with the title "The repair takes longer". There is one text for Deadlines, City mode, the 3D map and the manager's decision (`EscalationService.AddExtensionAsync`). Messages saved earlier with a date are shown without it (`NoteRow.WithoutDate`); the saved rows are not changed.
- **Deadlines, supervisor:** "More time" and "Escalate" only on jobs of their own crews (`SlaPage.CanGiveTime`, `CanEscalate`). Other crews' jobs stay visible without buttons. The server already refused them. The manager still has "More time" on every job.
- **Escalated tag:** a job with an open escalation shows "Escalated" instead of the button, for everyone who sees the page and also after a refresh (`OrderRow.Escalated`). It goes away when the manager decides.
- **Time bars:** the rows and the hours under them share one CSS grid (subgrid), so the bars stay lined up when a row has no buttons. The script that measured the buttons is gone.
- **Check work on phones:** when the photo is 420 px wide or less, only "Before" and "After" stay on it and the times stand under it.
- **Pressed to the end on a test copy:** emergency send (the crew's job went back to "assigned", its leader and the resident were told), waiting list (the report moved to Waiting), password change (wrong current password and two different new ones refused, new one logs in, old one does not). Also escalate, more time, and the manager's decision with a new deadline. "Withdraw" was not pressed.
- **Checked:** Deadlines and Check work in light at 1440 and 768 and dark at 390, no contrast failure; photo labels at 360, 390, 414, 768, 1024, 1200 and 1440. City mode's own window was not clicked; it posts to the same action as Deadlines.
- **Tests:** 304 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped. Ollama was off during the page checks, so the AI card showed its plain version.
- **Known:** a crew that got an emergency counts as "free" until its leader presses "On the way", because only on the way, arrived and working count as busy. So the page can offer the same crew again at once.
- **For phase 9:** the resident's "takes longer" message has a tick icon; a clock fits better.
- **No migration, no new table.** Pictures: `../RoadNa-after/phase-5/fixes`.
- **Next:** phase 6 (maps), after the owner's OK.

### Session 2026-12-22 - emergency crews, and new design phase 6 (City view, Operations map, Live map, Heat map)
- **Rule change, emergency crews:** a crew with a critical job it has not started is not free. It shows "Going to an emergency", is not offered or picked for another job, and the server refuses it too. Its leader can still start the emergency. The rule has one home, `Repositories/CrewRules.cs`, used by the review page, the maps, the dashboard and the figures. This closes the "Known" point of the previous entry.
- **One pin for every map:** `js/map-pins.js`, `css/map-pins.css`, `Views/Shared/_PinLegend.cshtml`. The icon is the kind of problem, the color is the state (to review, waiting for a crew, being fixed, to check, fixed), the "!" means late, a square label is a crew.
- **Landing:** a report this browser has not shown before lands once, then rests. The newest number seen is kept in the browser for each city. On the very first visit nothing counts as new. With reduced motion nothing moves.
- **City view:** the 3D city, its buildings and drawers are unchanged. Added: small building labels that open on hover or focus ("All names" opens them all), the new pins, the "Needs someone" card with Next, light (Now, Day, Sunset, Night), a green glow where something was fixed today, and a Key.
- **Operations map:** Leaflet fills the page, with state filters that show counts, one side panel, "Needs attention", and a link to the page where the report is handled. `/admin/review-assign?q=RN-...` now opens the tab that holds that report.
- **Heat map:** the real heat layer and all filters stay. Area names show their count. "Reports by district" and the bars of the AI card became one list, "Busiest areas", with the same numbers.
- **Live map:** same 3D map and vans. New: buttons with counts that go to the next one (escalated, late, to check, on the way, on the job, free), "Who can go" inside the report with one send button, zoom buttons, a new replay bar, crew labels that no longer cover each other. The heat layer was hidden under the buildings and is now drawn over them. The page stays dark in every theme, as before.
- **"Late" on the Live map** now follows the job's deadline or the city's own time to respond, as on the other maps. It was a fixed 90 minutes.
- **Escalations on the Live map:** only the manager sees the "Escalated" button and can decide. The super admin looks.
- **Shared files:** `css/map-window.css`, `Views/Shared/_MapZoom.cshtml`, new helpers in `js/map.js`. Old styles are in `BackEnd/archive/flat-map-styles-2026-12`.
- **No migration and no new table.**
- **Endless effects removed:** pulsing rings and dots on all four maps, the moving dashes in `map.css`, the blinking van light on the Live map (steady now). Kept: a van on a job moves its arm, because it is part of the 3D scene; it is still with reduced motion.
- **Left out, because there is no data or action:** travel minutes and distance, closing a street, asking for a photo, faces of the crew, crew tools, a mini map.
- **Pressed to the end on a test copy:** "More time" in City view (the resident's message has no date), sending a crew and deciding an escalation from the Live map.
- **Checked:** manager in dark, light and glass at 1440, and dark at 768 and 390; reviewer, supervisor and super admin in dark at 1440 on the maps they may open. The supervisor is sent away from the City view, Live map and Heat map, as before. No contrast failure for the manager at 1440 in three themes, no sideways scroll, no script error. The other pages with a map still load.
- **3D city speed, before and after:** desktop 55 and 55 frames a second, tablet 47 and 55, phone size 38 and 41, on this computer.
- **Not checked:** crew labels on the Operations and Heat map (they need a van position from GPS, and there is none), the crew's task page with an open job, Firefox, Safari, a real phone, a real screen reader. Ollama was off, so the AI card showed its plain version.
- **Tests:** 323 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **Pictures:** `../RoadNa-before/phase-6` and `../RoadNa-after/phase-6`.
- **Tools/patterns:** one shared pin module, one rule in one place, partial views, Three.js, MapLibre, Leaflet. Not added: Docker, RabbitMQ, Nginx, CI/CD.
- **Next:** phase 7 (votes, volunteers, budget, cities, accounts, AI documents), after the owner's OK.

### Session 2026-12-23 - three small fixes, and new design phase 7 (votes, volunteers, budget, cities, accounts, AI documents)
- **Live map:** the crew's name moves away from the report pin, so both can be read. The side panels are solid.
- **Super admin:** only the manager decides an escalation. The AI card says "Get the manager's decision on RN-...", and the dashboard says "The city manager decides" with no Decide button. One rule: `CityManagers.DecidesEscalations`.
- **Shared styles:** the cards, bars and column layout of the dashboard moved from `dashboard.css` to `staff.css`, and the "draw once" observer from `dashboard.js` to `ui.js`. All six pages use them.
- **Community votes:** the vote that waits for a decision comes first, open votes stand beside it with the time that is left, and decided votes fold. The question form is a window. Posting a decision asks first and says how many residents get the message.
- **Volunteer work:** the four tabs stay. People who wait for an answer come first. New: hours by month (counted from the same records). Finished ads show four, then "Show all". Closing an ad and publishing a policy ask first.
- **Budget and costs:** spending so far against an even plan, each department against its budget, the cost of one repair, volunteer hours, and the list of repairs with search. Each chart has a "Show the numbers" table.
- **Cities:** a road drawing of Jordan with the open reports of each live city, the chosen city with "Open this city", and jobs on time for each city. New read-only query: `FigureRepository.ListCityWorkAsync`. The OpenStreetMap map on this page is gone. City names in Arabic are no longer shown here.
- **Accounts:** people with search and role filter, a card for the chosen person, and "What each role can open". That table is read from the `[AllowRoles]` rule of each screen, so it cannot be wrong. It replaces the row of links; every link is still there. "Heatmap" is now "Heat map". Turning an account off asks first.
- **Passwords:** no password is ever shown. The person chooses their own. Email is off on this computer, so the page says to use "Forgot password" when email is off.
- **AI documents:** one card for each document with a switch, "Try a question" (opens the AI chat), and the state of the AI service. Adding a document is a window. Blocking and deleting ask first. Deleting keeps the original file in the "removed" folder.
- **Old effects and colors:** no endless effect on these pages except the road line on the AI card, which runs only under the pointer or focus. The old fixed colors are gone from their files. Grey tags on glass are a little lighter, because they were just under the contrast limit.
- **Left out, because there is no data or action:** approving payments, vehicle costs, city setup progress, questions per AI document, questions with no answer, Excel export, adding a city, changing a person's role, last seen.
- **Pressed to the end on a test copy, and twice quickly:** ask a question, decide; post and close an ad, accept, decline, write hours, accept and refuse an offer, receive it, invite, publish a policy; move money, set a budget; open a city; add a person, turn off, turn on (a crew leader is refused); add a PDF, CSV, Markdown and typed text, edit, replace, download, block, unblock, delete, sync. A real picture is refused with a clear reason. Each double press saved once.
- **Checked:** manager and super admin in dark, light and glass at 1440, and at 768 and 390; supervisor and reviewer on Volunteer work (look only). They are sent away from Community votes and Budget. No contrast failure after the fix, no sideways scroll, no script error.
- **Not checked:** an answer from the AI chat about a new document, because Ollama was off (upload and sync did work, and the AI card showed its plain version). Also Firefox, Safari, a real phone, a real screen reader.
- **Tests:** 344 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **No migration, no new table, no new package.** Pictures: `../RoadNa-before/phase-7` and `../RoadNa-after/phase-7`.
- **Tools/patterns:** repository and service, one rule in one place, reflection for the role table, partial views, IntersectionObserver. Not added: Docker, RabbitMQ, Nginx, CI/CD.
- **Next:** phase 8 (crew phones, with the AI chat in the top bar and the step bar that fills), after the owner's OK.

### Session 2026-12-23 - five small fixes, and new design phase 8 (the crew's phone)
- **Five fixes:** the Arabic city name stands under the English one on Cities (list and card); "Add a report" is gone from Community votes; the budget chart is readable with 1, 2 and 12 months and with no spending; Budget has no sideways scroll at 320 and 360; Accounts says, only when email is off, that the message and its link are in the site's log. The link itself is never on the page.
- **Rule closed on the server:** "Start work" needs a before photo. Before this session only the page locked the button, and a direct request could still start the job. `WorkOrderService.StartWorkAsync` refuses it now. A job that was sent back keeps its first before photo, so it can start again.
- **One next step:** `Areas/Team/ViewModels/CrewStep.cs` decides the one main button from the job's status, the person (leader or member) and the photos. Today, My tasks and the job page all use it (`_FocusJob`, `_CrewStep`).
- **Today:** the next job is the biggest thing, with one main button. Order: the job the crew is on, then an emergency, then a job that was sent back, then the list.
- **Job page:** the main button stays at the bottom, above the tabs. The step bar fills once to the new step, then rests. With reduced motion it does not move.
- **Photos (`js/crew/photos.js`):** the upload shows its percent. When it fails, the photo is kept with "Try again" and "Remove", and it goes by itself when the internet is back. The photo is kept while the page is open; closing the page loses it, and the page warns first.
- **AI chat:** opened from the top bar, full screen up to 1279 px, beside the page on wide screens. Crew questions of its own. It never covers the main button while it is closed.
- **Look button (owner's request, same day):** it goes light, dark, glass, then light. The icon is the look that comes next. Glass exists only on staff and crew pages; residents and public pages have light and dark.
- **Dashboard, "Due next" (owner's request, same day):** the dot of a job due in a few minutes stood on the "Now" line. It now starts clearly after it. The exact time is written beside it.
- **Shared fix:** `body` had a minimum width of 320 px, which gave a sideways scroll at 320 px next to a scroll bar. It is 300 px now, for every page.
- **Left out, because there is no data or action:** hours worked, breaks, vehicle checks and problems, messages from the supervisor, photos of people, a picture of the van, and the driving screen (04-02 and 04-04 are for later).
- **Pressed to the end on a test copy, as leader, member and supervisor:** on the way (twice quickly), arrived, before photo with a failed upload and Try again, start, note, after photo, send, sent back, fix again, approved, "can't finish", offline and online again. A member and a supervisor are refused on the server. Also: saving a wrong and a right phone number on My page.
- **AI chat checked with the local model:** one question in English and one in Arabic, both answered from the city's documents.
- **Checked:** 320, 360, 390, 768 and 1440 in dark and light, glass on the phone, and the view-only pages of supervisor, manager and super admin. No sideways scroll, no endless effect, no contrast failure, no crew control under 48 px. Empty states: no job, no crew, no vehicle, a van.
- **Not checked:** a real phone in the sun, a real camera, a real slow mobile network (it was simulated), Firefox, Safari, a real screen reader, changing the password or adding a passkey from My page.
- **Tests:** 372 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **No migration, no new table, no new package.** Pictures: `../RoadNa-before/phase-8` and `../RoadNa-after/phase-8`.
- **Tools/patterns:** one rule in one place, partial views, XMLHttpRequest for upload progress, sessionStorage for the step bar. Not added: Docker, RabbitMQ, Nginx, CI/CD.
- **For phase 9:** the resident's "takes longer" message has a tick icon; a clock fits better.
- **Next:** phase 9 (residents: the status road fills, the Send and Fixed icons draw themselves), after the owner's OK.

### Session 2026-12-23 - staff frame (menu and top bar), before phase 9
- **Asked for:** the menu did not match the design. New drawings replace the old Sidebar one: 06-02-Sidebar, 06-03 to 06-05-StaffFrame (dark, light, glass) and 06-06-StaffMap.
- **Files:** `Views/Shared/Sidebars/_StaffTopBar.cshtml` (new, search and tools), `_StaffTools.cshtml` (new: look, bell, person; used in the top bar and at the foot of the menu), `_AdminSidebar.cshtml`, `_CitySwitcher.cshtml`, `css/staff.css`, `css/map-window.css`, `js/staff-menu.js`. Team tasks uses the same parts.
- **Top bar:** normal staff pages from 1024 px. A map page sets `ViewData["MapPage"] = true` and has no top bar.
- **Menu:** one group open at a time, and a page opens its own group. Open groups are not remembered; only the small or wide size is.
- **Map group:** Operations map, Live map, City view, Heat map, Public map. `NAV` in `js/access.js` lists Live map and City view for the reviewer, the manager and the super admin, as on the server. No permission and no address changed.
- **Narrow menu:** group pages open in a small box beside the icon, on hover, focus or tap. In a short window the gaps shrink first, then the list scrolls with a soft fade, and the page you are on stays in view.
- **Search:** Ctrl K (Cmd K on a Mac) goes to the top bar. On map pages and below 1024 px it opens the drawer in its search field.
- **City view and Live map:** a rounded panel beside the narrow menu from 1024 px, like the other maps. They keep their own top bars.
- **Fixed on the way:** the person's letters and role are the same everywhere (`CrewText`): City view and Live map said "SA, Operations manager" and called the super admin "Operations manager". The counts are read once per page, not once for the menu and once for the top bar. The tabs on Check work no longer touch at 1024 px.
- **Differences from the drawings that remain:** the field says "Search for a report", because it finds reports, not jobs; the logo is the site's own; the look button shows the next look, as before; the AI button stays in its corner; when a person makes the menu small on a normal page, look, bell and person stay in the top bar only; City view and Live map show look and person twice (their own bar and the menu foot); these two pages have no menu on phones, as before.
- **Checked:** all four staff roles in dark, light and glass at 1545x810, 1366x768, 768 and 390 (one normal page and the Operations map each), every staff page in dark at 1545, City view and Live map in light and glass, and 320, 1000, 1024 and 1920 px. No sideways scroll, no cut icon or name, no contrast failure, no script error. 51 checks of clicks, hover, keyboard, Escape, drawer and account menu pass. The headers of residents and crews still work.
- **Not checked:** Firefox, Safari, a real phone, a real screen reader.
- **Tests:** 373 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **No migration, no new table, no new package.** Pictures: `../RoadNa-before/staff-frame` and `../RoadNa-after/staff-frame` (the `compare-` files show design and result side by side).
- **Tools/patterns:** partial views, one shared helper for names, the browser's Popover API, one read per request. Not added: Docker, RabbitMQ, Nginx, CI/CD.
- **Next:** phase 9 (residents), after the owner's OK.

### Session 2026-12-23 - two map fixes, and new design phase 9 (residents)
- **Staff frame:** approved and pushed by the owner.
- **Fix A:** City view and Live map hide the look button and the person in their own top bar while the narrow menu is visible. Phones keep them. This ends the "look and person twice" difference of the staff frame.
- **Fix B:** Operations map and Heat map show the "street map needs an internet connection" note in a free place, not behind the title (`noteHome` in `js/map.js`).
- **One status rule:** `Infrastructure/ReportStatus.cs` turns the stage into Received, In progress, Fixed or Rejected (plus "Withdrawn" and "Joined another report"). Chips, road, timeline, home, lists and notifications all read it.
- **Timeline:** `Services/Reports/ResidentTimeline.cs` gives one row for each status. Internal notes and crew names never reach a resident; only a rejection shows its reason. The saved history is unchanged and staff still see it.
- **After photo:** a fixed report shows the approved after photo. Without one, the page does not promise it.
- **Texts corrected:** the four texts the owner listed. Also "Show my first name" now says "Next to my public ratings", because that is the only place the name is used.
- **Pages:** Home, Report an issue, Report submitted, My reports, Report details, Votes, Volunteer, Notifications, Profile. Shared parts: `css/resident.css`, `_ResidentTopBar`, `_ResidentPerson`, `_ResidentTabs`, `_Head`, `_Road`, `_AdHero`.
- **Language switch:** hidden, its code is kept in `profile.js`. 08-12 (Arabic) is not built.
- **Volunteer:** the policy must be read to the end, then signed by hand or with "Type my name". The old agree checkbox is gone, because the button itself says "I agree".
- **Motion, once each:** the status road fills, the Send and Fixed icons draw. With reduced motion nothing moves. The old endless effect `.res-lane` in `ui.js` is removed.
- **Found and fixed while testing:** the map covered the back button in the Place step; a manager, who may only look, had an active "Join them" and saw "Report an issue"; a long typed name was cut in the signature box; pale text on teal cards was 4.31 to 1 and now passes 4.5; long titles, dates and chips were squeezed at 320 px; messages covered the phone tabs.
- **Pressed to the end on a test copy:** send with a failed send first (photo and text stayed) and a double press (one report), edit, withdraw, vote, change the vote, "Me too", follow, comment, rate, reopen, sign by hand, sign with a typed name, join an ad, offer help, take the offer back, my days, mark all read, profile and switches. There is no vote button on a person's own report, and the server refuses it.
- **Differences from the drawings that remain:** the tab says "Closed", as asked; My reports has search and sort; Received says "We will tell you when work starts"; types of problem come from the database, so names differ and there is no "Something else"; volunteer places use person icons, not trees; the first ad is big on phones too; "Join" becomes "Waiting for the city" until the city accepts; on computers Volunteer has its four tabs, and city and kind are lists; rating has a Send button; a Share button and a look button are added; Notifications has All and New; the real street map is used; the page icons are the site's own set; vote and volunteer messages that nothing sends yet are left out.
- **Checked:** 1545, 1024, 768, 390 and 320 px in light and dark: a new resident without reports, a rejected report, long names, and a manager who only looks. No sideways scroll, no script error, no contrast failure on the redesigned pages.
- **Not checked:** a real phone camera and GPS (both were simulated), Firefox, Safari, a real screen reader.
- **Before pictures:** the `submitted` files in `RoadNa-before/phase-9` show My reports by mistake. The old page cannot be pictured any more.
- **Tests:** 24 new (`ResidentStatusTests.cs`). 397 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **No migration, no new table, no new package.** Pictures: `../RoadNa-before/phase-9` and `../RoadNa-after/phase-9` (`compare-` files show design and result; `motion-` files show the frames).
- **Old file moved:** `js/resident/home.js` is in `FrontEnd/archive/resident-before-phase-9`.
- **Tools/patterns:** one rule in one place, repository and service, partial views, SVG line drawing in CSS. Not added: Docker, RabbitMQ, Nginx, CI/CD.
- **For phase 10:** the public map (08-06) and Face or fingerprint (`/account/security`) still have the old look; Help still says "This is a frontend preview".
- **Next:** phase 10 (home page, account pages, help, public map, 404), after the owner's OK.

### Session 2026-12-23 - five small fixes, and new design phase 10 (home, account pages, help, public map, 404)
- **Fixes A to E:** a Look row in the resident Profile; messages stay above the phone tabs on every resident page; "Rate the repair" shows only until the resident has rated; the bell dot on the phone Home uses the real unread count; "The problem is fixed" replaces "Your street is fixed".
- **Home:** a film story (first still at once, film after it; scroll, Play, drag and stops; five stills with reduced motion or data saving; own files for phones), the four real figures, real categories with department and vehicle, reports near you, the real open question or an empty text, real quotes, the before and after slider, volunteers as text and a link, a picture of the dashboard marked "Example", cities from the database. Code: `Views/Public/Landing.cshtml`, `js/public/story.js`, `story-track.js`, `landing.js`, `PublicPageService`, `PublicRepository`.
- **Account pages:** one dark city frame (`_AccountLayout`, `_CityLamps`). Passkeys, return address, two register steps, field errors, password rules, resend timer and the 30 minute link are kept. "Back" on `/account/security` goes to the right place for each role (`RoleHome.BackFromSecurity`).
- **Help texts changed:** removed "faces and plates are blurred" (now asks people not to show them), "This is a frontend preview", "we use your contact details to send updates", and the fixed "Greater Irbid Municipality". Says plainly that there are no monthly summaries, council dates or audit yet, and who can see a name.
- **Public map:** residents get their own top bar and tabs, guests get Log in and Sign up. "Me too" works for residents and sends a guest to log in. Phones have a Map or List switch. **404:** the unfinished road; "Take me home" follows the role.
- **Bugs found and fixed while testing:** "Send it again" did nothing (its form had no `data-server`, so `ui.js` stopped it); removing a passkey did nothing; a used reset link said "Invalid token."; the home page forgot a resident's vote after a reload; the guest bar was cut at 320 px.
- **Rule to remember:** a form that really posts needs `data-server`, or `ui.js` stops it.
- **Pressed to the end on a test copy:** register, log in, wrong password, forgot to new password, used link, add, use and remove a passkey (simulated device), vote as guest and resident, map filters, "Me too" three times fast (one vote), help search and all links, wrong address for every role. Email on was tested against an unused local port, so no email was sent.
- **Checked:** 1545, 1024, 768, 390 and 320 px, light and dark, reduced motion, a slow line (first picture and words before the film), Amman without reports. No sideways scroll, no script error, no endless animation.
- **Not checked:** a real email arriving, a real phone, Firefox, Safari, a real screen reader.
- **Known leftover:** `/directory` (an old developer list of screens) still has the old look and says "Frontend preview".
- **Tests:** 408 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **No migration, no new table, no new package.** Old files are in `FrontEnd/archive/` (`home-`, `account-` and `public-before-phase-10`). Pictures: `../RoadNa-before/phase-10` and `../RoadNa-after/phase-10`.
- **Tools/patterns:** repository and service, one status rule, partial views, progressive loading. Not added: Docker, RabbitMQ, Nginx, CI/CD.
- **Next:** phase 11, after the owner's OK.

### Session 2026-12-23 - job 1: report icons and three fixes
- **New order** from the owner: see the top of section 13. "Phase 11" now means job 2.
- **Fixes:** the public map's "no reports" message sits right under the filters; the home page map uses the public map's square pins and colours (teal Received, amber In progress, green Fixed: one rule, `PublicText.Tone` and `.status-pin` in `css/map.css`); `/directory` shows only in Development and is a 404 elsewhere.
- **One icon per category:** `CategoryLook.Icon` is the only rule. Symbols are in `_Icons.cshtml`, colours in `base.css` (`.ri`, `--ri-ink`, `--ri-broken`, `--ri-water`, `--ri-back`). A tile or a pin sets these to match itself. `is-fixed` takes the broken part away. Used on every report pin, the public map list, home page, resident home, My reports, report details, report form, News, dashboard kinds, review queue, deadlines, crew cards, the job map and the live map's side panel.
- **Resident messages** show the report's icon with a small mark (`_NoteIcon.cshtml`); votes, volunteer and policy messages have their own icons. The category is loaded in the same query.
- **Bug fixed:** two symbols shared the id `i-pin-drop`, so "new report" showed a water drop. The place pin is now `i-spot`; a test stops any id being used twice. Old pin symbols are removed.
- **Also fixed (not asked):** the dashboard was wider than a 320 px phone (the chart's hidden table, then its day box). It was so before this job.
- **Checked:** the changed pages at 1440, 1024, 768, 390 and 320 px, light and dark, staff also in glass: no sideways scroll, no script errors, no missing icon. Icons at 20, 28 and 40 px on tiles and pins. `/directory` in Production mode is a 404.
- **Not checked:** a real phone, Firefox, Safari, a real screen reader.
- **Tests:** 442 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **No migration, no new table, no new package, no new route.** Pictures: `../RoadNa-before/job-1` and `../RoadNa-after/job-1`. The test database `RoadNa_Job1` is a copy made for this job and can be dropped.
- **Tools/patterns:** one rule in one place, partial view, CSS custom properties through `<use>`. Not added: Docker, RabbitMQ, Nginx, CI/CD.
- **Next:** job 2, after the owner's OK.

### Session 2026-12-24 - phase 11, parts 1 and 2: one top bar, search, sticky bars, crew frame
- **One top bar** for staff, crews and the four maps: small numbers by role (`TopBarService`), search, look, bell, person. It stays on screen. Numbers already in the bar are hidden in the page header. Crews have no bell (they have no notifications page).
- **Maps:** the bar replaces their own headers; map tools stay under it. "Full map" hides bar and menu, the same button or Esc brings them back. Heat map: the AI analysis opens with "Read the whole analysis", so the busiest areas are no longer pushed off.
- **Search:** one new route, `GET /search`, signed in staff and crews only, city filters on. A report to review or waiting opens Review and assign; under way opens the operations map (reviewer), Check work or Deadlines; finished or turned down opens the Archive. A crew or plate opens Team tasks filtered to the crew (reviewer: the live map). A crew member opens their own job. Crew phones have no search.
- **Public bars:** one bar for guests (home, help, public map); resident and help bars stay on screen; no look button on the account pages.
- **Crews on a computer:** the staff menu and top bar, AI button bottom right. New "My page" (the old one is in `BackEnd/archive/crew-profile-2026-12/`), greeting and vehicle card on Today.
- **Supervisor profile:** "My crews" shows initials, name, status now and a link.
- **Fixed on the way:** the Help heading left a pale strip under the new bar; a test found that any role got the manager's numbers; the button on Today was behind the tabs at 320 x 568.
- **Checked:** every role at 1536, 1366, 1024, 768, 390 and 320 px: no sideways scroll, no script errors, map pages do not scroll. Light and glass on the main pages only. Search by keyboard, Full map and Esc.
- **Not checked:** a real phone, Firefox, Safari, a real screen reader, a keyboard walk of every page.
- **Tests:** 452 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **No migration, no new table, no new package.** Pictures: `../RoadNa-before/job-2` and `../RoadNa-after/job-2`.
- **Next:** parts 3 and 4, after the owner's OK. Phase 12: "Vehicle with you since" on the crew page comes from the history table.

### Session 2026-12-24 - phase 11, parts 3 and 4: smooth movement, pages fit 1536 x 734
- **Menu:** opens and closes in 0.28 s. The width moves, the words fade, the page moves with it; groups and the open button glide to their place in the strip (`js/staff-menu.js`, end of `css/staff.css`). Maps resize once, at the end.
- **Open and close:** dialogs, menus, drawers, dropdowns, "details" and tabs (end of `css/base.css`). Page to page: `@view-transition`, only `#main` fades; menu and bars stay. Reduced motion: none of it.
- **Size tokens** (`--s*`, `--f*`, `--l*`, `--h*`) replace fixed sizes in the styles; about a fifth smaller from 1024 px. Phones keep their sizes (every phone page is as tall as before); 12 px labels are now 13 px.
- **Main buttons without scrolling at 1536 x 734:** dashboard has "Decide now" in the header; votes and Accounts go side by side; "Send back", "Tell everyone who voted" and "Add this person" are visible.
- **AI button:** from 1024 px the staff pages keep a narrow lane for it. Below that, staff open the chat from the top bar, like crews.
- **Checked:** every role at 1536 x 734, 1366 x 650, 1920 x 940, 1920 x 918, 1229 x 587 (125%), 1024 x 489 (150%), 1024, 768, 390 and 320; light and glass at 1536 (light also 390): no sideways scroll, nothing under the AI button, no script errors. Drawer, dialogs, account menu, details, reduced motion, Tab on three pages.
- **Not checked:** a real phone, Firefox, Safari, a real screen reader, real browser zoom (matching window sizes were used).
- **Tests:** 452 .NET passed and 4 live AI tests skipped; 166 Python passed and 1 skipped.
- **No migration, no new table, no new package, no new route.** Pictures: `../RoadNa-before/job-2/parts-3-4` and `../RoadNa-after/job-2/parts-3-4`.
- **Next:** parts 5 and 6, after the owner's OK.

### Session 2026-12-24 - step 1: city at sign up, fix time, notification links
- **Sign up:** `DefaultCityCode` is gone. The person picks an open city (live and with areas), then its area; the form sends ids and `AuthService` checks both. "My city is not here" lists every other city. With no open city the page says so and has no form. Works without JavaScript (both steps show, areas grouped by city). A signed-in person who opens /account/register goes to their home page.
- **Fix time -23.3 h:** test data only. My job 1 script gave five rows in `RoadNa_Job1` a close date before their creation; those rows are fixed. Real reports cannot do it (both times come from the server clock). The average fix time and the public average days now leave such reports out.
- **Staff notifications:** pressing a message posts to `/admin/notifications/open/{id}` (new route, approved): own message, report of own city, marks it read, opens the page for where the report is now (`Infrastructure/StaffPages.cs`, shared with search). A manager's waiting escalation opens the dashboard decisions. Otherwise the page says "That report cannot be opened any more." and nothing changes.
- **Icon:** the supervisor's "Suggestion" box uses a pencil, not the AI sparkle; the crew's note says "Note for the crew".
- **Checked:** 462 .NET tests passed, 4 live AI skipped (Python not run, no Python change). Headless Edge on a copy with a second open city: sign up with and without scripts, no-city page, every message link, keyboard, 1536 dark, light and glass, 390 and 320.
- **No migration, no new table, no new package.** Pictures: `../RoadNa-before/job-2/step-1` and `../RoadNa-after/job-2/step-1`.
- **Known, not changed:** team leaders are sent messages but have no notifications page. Moving city (suggestion, not built): change city and area in the profile; "My reports" must then show a person's own reports from any city, because the city filter would hide the old ones.
- **Next:** phase 11 parts 5 and 6, after the owner's OK.

### Session 2026-12-24 - phase 11, parts 5 and 6: pages for long lists, one dropdown with search
- **Pages:** 20 rows or 12 cards, "Showing 21 to 40 of 96", done by the database. Page, filters and search are in the address, so Back works; a new filter starts at page 1; a page that does not exist opens the last one. Lists: archive, people and crews, deadlines, review and assign, check work (jobs waiting stay first), team tasks, volunteers, finished votes, AI documents, notifications, my reports, the list beside the public map (pins stay all, capped at 300).
- **Lifted cuts:** 15 approved jobs, 50 messages, 300 archived reports, 40 offers. "Mark all as read" marks everything.
- **Dropdowns:** one design for the closed box and the open list (`css/select.css`, customizable select where the browser has it). Over 10 choices: a search box (`js/select.js`), finds "Al-Husn" by "husn" or "alhusn", Arabic alef forms as one. A phone opens the keyboard only when the box is pressed.
- **Report picker:** new route `GET /admin/volunteers/reports?q=` (approved): this city's open reports only, 20 at most, number, title and area. An ad or offer for a report that has closed meanwhile is refused. The old `GET /admin/volunteers/board` was removed: the page now reloads its own parts.
- **Also:** City view "Your briefing" has a plain icon. View-only roles can use a list's search and filters. My job: two scripts and one view moved to `BackEnd/archive/pages-2026-12/`.
- **Checked:** 474 .NET tests passed, 4 live AI skipped; 166 Python passed, 1 skipped. Headless Edge on a copy: 1536 to 320, staff dark, light and glass, keyboard, touch, without scripts: no sideways scroll, no script errors. With 406 old reports the oldest is found by number or filter in under 0.1 s; no index added.
- **Not checked:** a real phone, Firefox, Safari, a real screen reader.
- **No migration, no new table, no new package.** Pictures: `../RoadNa-before/phase-11-lists` and `../RoadNa-after/phase-11-lists`.
- **Next:** phase 12 part A, after the owner's OK.

### Session 2026-12-24 - phase 12, maps first, and two small fixes
- **Search in lists:** "husn", "al husn" and "alhusn" find "Al-Husn"; the forms of alef are one letter. Done in the database (`Repositories/NameSearch.cs`), no migration. Two misplaced comments in `OverviewRepository.cs` moved.
- **Same reports everywhere:** every map keeps fixed reports 30 days (`Infrastructure/MapRules.cs`). City view no longer skips reports when its streets are full. The Live map no longer drops reports outside the city's outline, and removes a rejected, repeated or withdrawn report at its next refresh. Operations map starts with all four open layers on for every role.
- **Fixed layer:** off when a staff map opens; on, "7 days" or "30 days", starting at 7. "Fixed this week" is now "Fixed". The public map shows 30 days.
- **No silent limit:** over 500 the map says "Showing 500 of 624 reports" and offers one kind of problem (`?kind=`, no new route). Jobs crews have now are kept first, then open reports, then fixed ones.
- **Heat map rule:** 90 days without rejected, merged and withdrawn reports, also for the areas, kinds, busiest times and the AI's areas. New text on the page, and a line with a link when older reports are still open. Counts of reports received are unchanged.
- **Layout:** the days switch stands above the bottom bar of Live map and City view; the City bar takes two rows on a tablet (721 to 900 wide).
- **Checked:** 487 .NET tests passed, 4 live AI skipped (Python not run, no Python change). Headless Edge on a copy: before and after counts, 624 reports, dark, light, glass, keyboard, 1536 to 320, no script errors.
- **Not checked:** a real phone, Firefox, Safari, a real screen reader, a real graphics card.
- **No migration, no new table, no new package, no new route.** Pictures: `../RoadNa-before/phase-12-maps` and `../RoadNa-after/phase-12-maps`.
- **Next:** plan, tables and routes for crews and vehicles (with "My vehicle"), after the owner's OK on the maps.

### Session 2026-12-24 - phase 12: seven small map fixes (maps approved, f23fe62)
- "Fixed" stands beside "7 days / 30 days" on the three staff maps.
- Live map: the days switch stands above the map credits, whatever their height.
- A full map that shows every open report says so: "All 488 open reports are shown. 34 fixed ones are not." (staff maps and public map; `MapRules.OnlyFixedLeftOut`).
- Heat map: the opening view keeps area names clear of the filters, the key and the zoom buttons.
- Live map: a crew drives back from a report that left the list (it used its own place). "1 crew", not "1 crews". The 30 days comment in `OverviewService`.
- **Checked:** 493 .NET tests passed, 4 live AI skipped. Headless Edge on the copy, no script errors. Pictures: `../RoadNa-after/phase-12-maps-fixes`.
- No migration, table, package or route.

### Session 2026-12-25 - phase 12 part A, stop 1: crews and people
- **Pages:** Crews (board by state, closed crews apart), New crew, one crew (people, vehicle, name, leader, supervisor, open jobs, history, close) and People (search, add, move, take out, swap). Menu group "Crews and vehicles". Manager and super admin do everything; a supervisor sees the crews they check and moves members between them; a reviewer and a crew have no access.
- **Migration `CrewsAndVehicles`** (the only one for part A): `team` closed_at, closed_by; `vehicle` out_of_work_at, out_of_work_reason (used in stop 2); new `crew_history` with municipality_id and the city filter. Tested on a copy with old data: up, undo, up again. `database-data.js` and its copy in `wwwroot/database` updated; that copy was behind and is now the same file.
- **Closed crews:** one rule in `CrewRules.Open()`, used everywhere that asks who is in or leads a crew now. Old jobs, the archive, costs and history still show the name. A closed crew's name cannot be used again.
- **Members:** "2 members" is 2 people besides the leader, and the leader always has a row in `team_member`. A move may not leave a crew with fewer; the box says so before Confirm, and the server checks again.
- **Closing** is refused while a job is started, sent back or waiting for a check, with the jobs named (5, then "and N more"). Jobs not started go back to the waiting list and the reviewers are told.
- **Two people at once:** a lock per city, plus the newest history id as a version. The second one reads "Someone else changed this a moment ago." and nothing is saved. Giving a job and "On my way" use the same lock.
- **Reopened report of a closed crew:** its supervisor checks it; if that person has left, it goes to the waiting list.
- **Also:** "A crew changed" in Notifications, Crews and People in the role table on Accounts, search opens the crew's own page.
- **Left out, no data:** shifts, progress, distance, messages. "Give out a job" stays in Review and assign.
- **Checked:** 508 .NET tests passed, 4 live AI skipped. Headless Edge on the copy, 320 to 1536 px, three looks, keyboard, all roles, no script errors. Not checked: a real phone, Firefox, Safari, a real screen reader. Pictures: `../RoadNa-after/phase-12-crews` (new pages, so no before).
- **Next:** stop 2, vehicles and "My vehicle", after the owner's OK.

### Session 2026-12-25 - phase 12 part A, stop 2: vehicles and "My vehicle"
- **Four small fixes:** a supervisor cannot be turned off while a job of a closed crew waits for their check (the job is named); the Crews page says "Going to an emergency" from `CrewRules.EmergencyLabel`; an error in a box or form is not repeated at the bottom (`RoadNa.post(url, data, { quiet: true })`); New crew clears its red message when the form changes.
- **Pages:** `/admin/vehicles` (search, All / Working / Out of work, "Working now" per kind), `/new`, `/details/{id}` (out of work, fixed, give to a crew, change the details, history) and `/team/vehicle`. "Vehicles" is in the menu group and beside Crews and People. Manager and super admin do everything, a supervisor looks at their department's vehicles, a reviewer has no access, a crew only looks at its own.
- **Rules:** `Services/Fleet/VehicleAdminService.cs`, checked on the server under the same city lock, with the newest history id as the version. Out of work needs a reason (3 to 200 letters) and the crew keeps the vehicle; another vehicle replaces it; the old one stays out of work and is free for its department once fixed. A vehicle with a crew cannot change department. Every change is in `crew_history`, and the crew and its supervisor get a message.
- **"No working vehicle"** (`CrewRules.NoVehicleLabel`) is a note only: Review and assign, Live map, City view. It never stops a job.
- **My vehicle** follows 04-08 and 04-09 and opens from the vehicle card on My crew and Today. "With you since" shows only when the history has the date, the call button only when the supervisor has a phone.
- **Search** opens the vehicle's page for people who may see it; others go where they went before.
- **Left out, no data:** fuel, tyres, service dates, AI advice. No migration, package or table.
- **Checked:** 522 .NET tests passed, 4 live AI skipped. Headless Edge on a copy: all roles, six saves at the same moment, 320 to 1536 px, dark, light and glass, no script errors. Not checked: a real phone, Firefox, Safari, a screen reader. Pictures: `../RoadNa-after/phase-12-vehicles`.
- **Next:** after his OK, phase 11 parts 7 and 8 (home film, icons).

### Session 2026-12-25 - documents: new presentation and the academy's documentation
- **Presentation** (`docs/RoadNa-presentation.html`): made again after his review ("cheap AI animation", too much text). His own home film plays behind the first slides, one real report (RN-2026-0111) is the example, and the business model is slides 11 to 13 with its own button and key B. Offline, about 19 MB because the film is inside.
- **Documentation**: `docs/RoadNa-documentation.docx` and `.pdf`, 29 pages, in the academy's own template, with six diagrams and real screenshots. Yellow blanks are facts only the owner knows. The older files are in `docs/source/archive`.
- **Business model (his decision):** cities pay a yearly plan by size, residents never pay, and the price is agreed with each city. What each plan includes is still a proposal.
- **Checked:** every page and slide looked at in Word, PDF and headless Edge; 508 .NET tests passed on 85a40c5 (4 live AI skipped). Not checked: a projector, Firefox, Safari, a phone.

### Session 2026-12-25 - phase 11, parts 7 and 8: the home film and the big icons
- **Two fixes first:** a plate is compared without dashes and spaces (`VehicleRepository.AnyPlateAsync`), saved as it was written; the Live map no longer lists the leader among the members.
- **Home film:** his sharp files, copied unchanged to `wwwroot/images/public/home-film-2` and kept by the browser for a year, so **a new film needs a new folder name** (`Film` in `Landing.cshtml`, the path in `Program.cs`). The old film and its script are in `BackEnd/archive/home-film-2026-12`. It plays by itself (20 s, silent, once), is one screen tall, rests on the last picture with "Watch again", and has pause and play all the time. The two buttons stay for the whole film (his choice). It starts after the page has loaded and the splash is gone, and stops while it is off the screen. Reduced motion, data saving or a film that cannot load: still pictures only. The dark layer is only behind the words. The first text now ends a little earlier, so each text has about 4 seconds.
- **Big icons:** `Ui.RoadIcon("fixed" | "send" | "place" | "home" | "again" | "thanks" | "stop" | "find")`, drawn once (`base.css`). Report sent: send. Job done (crew and resident): fixed. Empty pages: find when nothing matches, else fixed, place, home or send. His three extra moments: thanks after a rating, again when a problem is back, stop on the new error page (`Views/Home/Error.cshtml`, on the `/error` address that existed; it said "page not found" before).
- **Motion and Loading compared with the code. Added:** the real percent while a resident's report is sent, the road inside the resident buttons, grey shapes when a list needs longer than 0.4 s (`js/list.js`), only the changed digit rolls (`RoadNa.roll`), before and after wipes once on the home page. **Removed:** numbers counting up, the shaking form, the login card sliding up, unused effects. Not built: pull to refresh (his choice, the phone has its own).
- **Checked:** 522 .NET tests (4 live AI skipped) and 166 Python tests passed (1 skipped). On a copy in headless Edge: the page and the film are equally sharp at 1536 x 734 with 125%, 1920 x 1080 and 2560 x 1440; all roles at six widths from 1536 to 320 with no sideways scroll. Not checked: a real phone, Firefox, Safari, a screen reader. Pictures: `../RoadNa-after/phase-11-film`.
- **Next:** after his OK, step 5: phase 12 part B, new cities.

### Session 2026-12-25 - step 5, new cities: three small fixes and the plan (no city code yet)
- **Small fixes, pushed in a6a0ebe:** the home film changes to the film of the other shape when a phone is turned and goes on from the same moment, playing or paused as it was, and tags show only when they fit the film (`story.js`). When the connection is lost after everything was sent, the page says "Your report may already be with the city" and links to My reports (`create-report.js`). "My vehicle" in section 13 names drawings 04-08 and 04-09.
- **What the data has now** (`RoadNa`, only read): Amman, Zarqa, Aqaba, Salt and Madaba are live without a report, resident, staff member, crew or area. Irbid has 10 reports, 6 areas and a manager who has signed in. No city has a border, and a report is only checked to be inside Jordan.
- **Owner's answers:** Irbid gets the OpenStreetMap governorate outline and its sign up stays open; the super admin can replace it later and old reports stay; the source of a border is saved and the credit stays visible; a report outside says "This place is outside Greater Irbid. RoadNa is not open there yet." and keeps the photo and text; the phone's accuracy counts near the border. Report numbers stay RN. One migration on `municipality`: `opened_at`, `opened_by`, `border_source`.
- **Plan shown, waits for his OK:** five saved steps on `/admin/municipalities/new` and `/setup/{id}`, super admin only; a city opens, and its sign up stays open, only while it has a border, an area inside it, all 6 kinds with a department, deadlines, and an active manager who has signed in.
- **Found:** signing in with a passkey does not save `last_login_at`; it must, for that check.
- **Checked:** 522 .NET tests passed, 4 live AI skipped. Headless Edge on a copy: phone turned while playing, paused, at the end and on a slow line; connection lost before and after 100%. Not checked: a real phone, Firefox, Safari.
- **Next:** his OK, then build step 5.

### Session 2026-12-25 - step 5, stop 1: opening a new city
- **His choice:** two stops. First new cities; reports to another open city only after his OK, because that changes the city filter of `Report`.
- **Built:** `/admin/municipalities/new` and `/setup/{id}` (super admin only) in five saved steps, as in drawing 16-03 without "Report numbers look like". A border is a governorate outline, a drawn line or a GeoJSON file, and its source is saved and shown. One list of checks (`Services/Cities/CityCheckService.cs`) decides if a city can open and if its sign up stays open. While email is off, a box says what that means before the city is created.
- **Reports** are accepted only inside the border, with the phone's accuracy counted. The photo and the text stay when a place is refused.
- **Migration `20261225001902_CityOpening`:** three columns, and once: Amman, Zarqa, Aqaba, Salt and Madaba back to getting ready (only without reports and accounts). Irbid gets the outline of its governorate at the first start.
- **Also:** a passkey sign in saves `last_login_at` and refuses a turned off account; a renamed department does not come back at the next start; the Live map draws the saved border; "Open this city" is now "Work in this city". `live-data.js` is in `BackEnd/archive/live-data-2026-12`.
- **Mistake, repaired:** `dotnet ef migrations remove` with `--no-build` removed the files of `CrewsAndVehicles`; they were put back exactly from the last commit. The real database was not touched, the test copy `RoadNa_Crews_Mig` may have lost that migration.
- **Checked:** 570 .NET tests passed, 4 live AI skipped. On a fresh copy of the real database in headless Edge: Zarqa opened from start to end with a manager and a resident, every staff page of the new city, refused and accepted reports, three looks, 1536 to 320 px. Not checked: a real phone, Firefox, Safari, a screen reader, dragging a border corner, email switched on. Pictures: `../RoadNa-after/phase-12-cities`.
- **Next:** stop 2 (stop 1 approved the same day, pushed in a01c574).

### Session 2026-12-25 - step 5, stop 2: reporting in another open city
- **His choices:** the resident is told at the Place step; the other city's staff see the resident's name, and the report runs like any report. New address `POST /resident/create-report/place`. No migration, table or package.
- **Built:** the report goes to the open city the resident stands in, with that city's area, reviewers, crews and hours. The own city comes first inside or near its border. The page says the city at the Place step and before sending, and asks again when the city changed. A closed city is refused at the Place step.
- **City filter:** a resident sees their own reports and the jobs on them in every city; staff numbers do not change. The few reads across the border are in `Repositories/VisitorReportRepository.cs`. A resident who moves to another city now keeps their old reports.
- **Mistakes found and fixed:** the first name read loaded whole accounts, so a hidden account could be reached (a test caught it). Older: review and assign showed another city's department once two cities were open.
- **Also:** a "Continue setup" link on every small card of a city getting ready.
- **Checked:** 575 .NET tests passed, 4 live AI skipped. In headless Edge on a copy: Zarqa, closed Amman, home, walking between cities before sending, lost connection, dark and light, 320 to 1440 px. Not checked: a real phone with real GPS; the crew, check, rating and reopen part in a browser (it is in the tests). Pictures: `../RoadNa-after/phase-12-other-city`.
- **Approved** the same day, pushed in 51a175d. **Next:** step 6 (phase 13).

### Session 2026-12-25 - step 6 (phase 13): saved AI chats, the AI page and "For you"
- **His choice:** no stop between part A and part B, and no question about the video.
- **Part A:** chats are saved for the person who wrote them (search, rename, delete with Undo, delete all), a full page at `/admin/ai` and `/team/ai`, follow-up questions, stop, and sources that open the part of the document. An answer goes on when the person opens another page. Old `/ai/ask` code: `BackEnd/archive/ai-ask-2026-12`.
- **Part B, "For you" on the dashboard:** up to three cards picked by counting pages and subjects per week for 8 weeks, never words. Pin, hide, turn off, forget everything. The web app picks the cards and shows its own numbers; the model writes one sentence per card, and a sentence with a number in it is thrown away.
- **Migration `20261225090223_AiChatsAndForYou`:** `ai_chat`, `ai_chat_message`, `ai_chat_source`, `user_activity`, `for_you_card`, and `user_setting.for_you`.
- **New addresses:** `/ai/chats` (list, one, starters, source, ask, stop, rename, delete, undo, delete all), `/admin/ai`, `/team/ai`, `GET` and `POST /admin/dashboard/for-you`, and `POST /for-you` in the AI service.
- **Checked:** 618 .NET tests (4 live AI skipped) and 178 Python tests passed (1 skipped). The real local model answered two linked questions in 8 and 6 seconds and wrote the card sentences. Pictures: `../RoadNa-after/phase-13-ai`.

### Session 2026-12-25 - new cars and people everywhere
- **Why:** the owner said the cars and people looked like cheap AI work.
- **Models:** all vehicles and people are drawn once, in `js/cityworld/cars.js` and `figure.js`. The 3D city, the Live map, the film and every picture use them. Old ones: `BackEnd/archive/cityworld-models-2026-12`.
- **Home film:** the same story, camera and 20 seconds with the new models, in `wwwroot/images/public/home-film-3`. The six problem pictures and the four vehicle pictures are new too.
- **README, presentation, documentation:** the drawings use layered pictures of the real models, so arms, heads and wheels move. The presentation has the new film. In the Word file and the PDF only the three pictures with cars were changed, inside the files, so the words are the same.
- **Checked:** headless Edge: the film up to second 18 of 20, dark, light, phone width and reduced motion; city, Live map and New vehicle in their looks; all slides; all 29 pages of the PDF. Not checked: a real phone, Firefox, Safari, the README on GitHub, the changed Word file in Word. Pictures: `../RoadNa-before/phase-13-cars-and-people` and `../RoadNa-after/phase-13-cars-and-people`.
- **Next:** his review, then step 7.

### Session 2026-12-25 - new city, real day and night, and the new look in the old sections
- **Why:** the owner liked the new cars and people, saw that the home page, the README and the presentation were still old, and asked for a better city, real day and night, and better buildings.
- **City view:** new buildings and countryside (`js/cityworld/buildings.js`, `kit.js`, `world.js`, `land.js`), and light that follows the real sun over Irbid (`sun.js`) with the buttons Now, Day, Sunset and Night.
- **Home page:** new sections in `Views/Public/Landing.cshtml`, a new film with the new buildings in `wwwroot/images/public/home-film-4`, new problem, volunteer and report pictures. Help, 404 and volunteer pages were changed too.
- **README, presentation, documentation:** 3D pictures in the parts, Jordan, city and journey drawings; new film and pictures in the presentation; two pictures changed inside the Word file and the PDF, whose text still has the older numbers.
- **Old versions:** big files in `../RoadNa-docs/archive/2026-12-25-old-buildings`, old drawings in `docs/readme/archive/before-3d-props`, old samples in `BackEnd/archive/2026-12-25-old-samples`.
- **Checked:** 618 .NET tests (4 live AI skipped) and 178 Python tests passed (1 skipped); headless Edge on the home page, City view, Live map and the slides. Not checked: a real phone, Firefox, Safari, a screen reader, the Tab key on the time buttons, the README on GitHub, the Word file in Word.

### Session 2026-12-25 - sharper pictures, a film that loops, only real vehicles
- **Why:** the owner still saw an old picture in "What is broken?" (his browser had kept the old file, because the new one had the same name), found the pictures not sharp, wanted the film to loop, and asked how a truck could be on the map with no vehicle in the city.
- **Pictures:** the six problem pictures and the volunteer picture are drawn again with leafy trees, 1200 and 2400 wide, in `wwwroot/images/public/scenes`. The browser now asks for every picture again on each visit (`Program.cs`); only the film is kept for a year.
- **Film:** drawn again at 48 pictures a second (it was 24), sharper, in `home-film-5`. It loops: 3.5 seconds of rest on the last picture, then from the start. The pause button stops it. With reduced motion there are only still pictures.
- **Vehicles on the maps:** the maps gave a crew without a vehicle an invented truck from its department. Now only vehicles from the Vehicles page are drawn (`LiveMapService.cs`, `live.js`, `live-map.js`); a crew without a working one is two people on foot.
- **Checked:** 619 .NET tests (one new, 4 live AI skipped) and 178 Python tests passed (1 skipped); headless Edge on the home page, City view and Live map, with and without a vehicle. Not checked: a real phone, Firefox, Safari, a screen reader, the README on GitHub, the Word file in Word.
- **Next:** his review, then step 7.

### Session 2026-12-25 - scan of steps 5 and 6, and one privacy fix
- **Scan, only looking:** the notes were compared with git and the code. On a copy in headless Edge 20 pages as a visitor and five roles, at 1536 and 390 px: no script errors, broken pictures or sideways scroll.
- **Fixed, "For you":** reviewers and crews were counted too, but the off switch and "Forget what I did" are only on the dashboard, which they do not have. Now only roles with the dashboard are counted (`ActivityCounter.cs`, `ForYouService.cs`, rule `ForYouCards.HasDashboard`). Their first questions in the AI chat are the usual ones. `RoadNa` had no such counts.
- **Out of date:** the documentation and slide 14 still describe 85a40c5 (508 website tests, 53 tables, city setup as future work). Update them after his next commit, and ask first if he filled in yellow blanks.
- **Checked:** 620 .NET tests passed (one new, 4 live AI skipped), 178 Python tests passed (1 skipped, before the fix, no Python changed). In the browser a reviewer's count stays the same and a supervisor's grows.
- No migration, table, package or route.

### Session 2026-12-25 - six small fixes after steps 5 and 6
- **Approved by the owner:** steps 5 and 6, the new cars and city, and the home film.
- **Late, two words (his choice):** a job past its deadline is "late"; a report with no crew after the response time waits "too long". The rules did not change. The Live map has two buttons, "Late jobs" (the same number as the dashboard) and "Waiting too long". The words are in one place, `js/map-pins.js`, for the Live map, Operations map and City view. The row of buttons now uses the whole width, so "Free" is not cut off.
- **RoadNa AI:** when the documents have no answer it says "I could not find this in your city's documents." (in Arabic to an Arabic question) and shows no source. Before, the model wrote its own sentence and every document was listed under it. A question that is half answered keeps its answer and its source.
- **New city steps on phones:** the step you are on is as wide as its name, so all five names fit their box at 320 and 390.
- **Home files:** 5197 uses `home-film-5`. `home-film-4` (16 files) and the 7 old pictures are in `../RoadNa-docs/archive/2026-12-25-home-film-4` and `2026-12-25-old-home-pictures`. `dashboard-example.webp` stays.
- **Documentation and slide 14:** 811 tests, 58 tables, 19 migrations, commit f595d34; vehicles and city setup are finished modules, not future work. Filled in from the owner: team name RoadNa JO, academy Irbid. Trainer, cohort, dates and his own words stay yellow. Contents and PDF made again in Word, still 29 pages. Older versions: `../RoadNa-docs/archive/2026-12-25-old-numbers`.
- **Told him:** `PUBLIC_URL` is on port 5180 and his site on 5197. His `.env` was not changed.
- **Checked:** 620 .NET tests passed (4 live AI skipped), 191 Python tests passed (1 skipped). Headless Edge on two test copies, and 9 questions to the real local model. Not checked: a real phone, Firefox, Safari, a screen reader.
- No migration, table, package or route.
- **Next:** his look, his unfinished sentence about the City manager, then step 7.

### Session 2026-12-25 - step 7, part A: a page for each job, with messages
- **New page `/admin/job/{id}`** (drawing 09-08) for the reviewer, supervisor, manager and super admin: the road of the job with six steps and their times, photos, map, time left, crew, what happened so far. Left out: the AI advice card of the drawing (no real data).
- **Messages about a job:** the crew, their supervisor and the reviewer write, send one photo per message (JPG or PNG, under 10 MB) and use ready answers. "Not read yet" turns into "Read by ..." only when the message was really on the screen. New messages come by themselves about every 20 seconds. The manager and super admin see the page without the messages; residents never see them. They close with the job and stay with it. The crew has them on its job page.
- **Notifications:** one unread notification for each job and person, it opens the messages. New kinds `job_message` and `job_taken_back`.
- **Give 1 more hour:** from the deadline, or from now when it is already late. The crew sees the new time, the resident is not told.
- **Change the crew:** only the crew's supervisor, only before the work starts, with a reason. The report goes back to the reviewer, who picks the new crew. The crew that had the job is now offered after the other free crews.
- **Links to the page:** Deadlines, Check work, Team tasks, a crew's page and the Operations map (the reviewer had no link there for a running job).
- **Bug found and fixed:** a longer deadline never reached the crew's pages or the late counts, they showed the first one. Now all pages use the current deadline (`WorkOrderRepository.ListDeadlinesAsync`).
- **Files:** `JobController.cs`, `JobPage.cs`, `Views/Job/Index.cshtml`, `Views/Shared/_JobTalk*.cshtml`, `JobMessageService.cs`, `JobPageService.cs`, `PhotoStorageExtensions.cs`, `css/job-talk.css`, `css/admin/job.css`, `js/job-talk.js`, `js/admin/job.js`.
- **Migration `JobMessages`:** tables `job_message` and `job_message_read` (60 tables, 20 migrations). No package. The database page of the site has both tables. The documentation and slides still say 58 and 19.
- **Checked:** 631 .NET tests passed (11 new, 4 live AI skipped). On the copy `RoadNa_Job1` in headless Edge: dark, light and glass at 1440, 1024 and 390 for supervisor, manager and leader (contrast, sideways scroll, button lines, script errors), and real actions with three people at the same time. Not checked: a real phone, Firefox, Safari, a screen reader. The Python tests were not run (no Python changed). `RoadNa` was not touched.
- **Pictures:** `../RoadNa-before/phase-14-job-page` and `../RoadNa-after/phase-14-job-page`. The photo inside the messages there is only a test picture.
- **Next:** his look at part A, then part B (notifications, late message, email choices).

### Session 2026-12-25 - step 7, part B: notifications by what needs you, late jobs, email choices
- **Order:** "Needs you" first, then "Other messages", newest first in each. The work decides what needs you, not whether you read it: a message leaves "Needs you" when the job is done. Of several messages to one person about the same report only the newest one leads (messages about a job are counted apart). A new job for the leader and a message about a job count only until they are read.
- **Crew page `/team/notifications`** for leaders and members, with a bell in both top bars. The same page as `/admin/notifications` (`Views/Shared/_StaffNotes.cshtml`, `Controllers/StaffNotesController.cs`). "A crew changed" opens the crew now. The super admin is sent to the staff page.
- **"A job is late"** (`job_late`): one message to the crew's supervisor when a job passes its current deadline, also while it waits for the check. If the deadline is moved and passes again, it is told again. It opens the job page. Jobs already late when the migration runs are marked as told and send nothing.
- **"How we tell you":** email per person, all off at first. Supervisor: job late, decision waits. Reviewer: decision waits, job sent back. Manager: decision waits. Team leader: job sent back. Members and the super admin have no email choices. At most one email for each message, only when it is unread, still waits, and came after the choice was turned on. Quiet from 9:00 pm to 6:30 am, except critical reports; the rest goes out in the morning if it still waits. While SMTP is off the page says so and keeps the choices.
- **Background work:** `StaffNoticeWorker` every minute, city by city, under a database lock. An email is marked as sent before it is sent: if sending fails it is not tried again, the message on the website is still there.
- **Migration `StaffEmailsAndLateJobs`:** five columns, no table: `user_setting.email_job_late_since`, `email_decision_since`, `email_sent_back_since`, `notification.emailed_at`, `work_order.late_told_at` (60 tables, 21 migrations). New address besides the crew page: `POST .../notifications/email`. No package.
- **Checked:** 652 .NET tests passed (21 new, 4 live AI skipped). On the copy `RoadNa_Job1` in headless Edge: five roles in dark, light and glass at 1440, 1200, 1024, 390 and 360 (contrast, sideways scroll, button lines, touch size, script errors), the switches after a reload, and who may open what. Live on the copy: a critical job became late, one message and one email came in the log within a minute, during the quiet hours. The four old late jobs sent nothing. Not checked: a real email over SMTP, a real phone, Firefox, Safari, a screen reader. The Python tests were not run (no Python changed). `RoadNa` was not touched.
- **Pictures:** `../RoadNa-before/phase-15-notifications` and `../RoadNa-after/phase-15-notifications`.
- **Next:** his look at part B, then part C (pictures for votes and volunteer ads, archive to Excel).

### Session 2026-12-25 - step 7, part C: pictures for votes and volunteer ads, archive to Excel
- **Approved by the owner:** part B.
- **One picture, if the manager wants:** the forms "Ask the city a question" and "Post a volunteer ad" have a picture field (JPG or PNG, up to 10 MB, shown before sending, can be removed). Residents see it on Votes and Volunteer, the manager on both pages. A press on a vote's picture opens all of it. A refused form leaves no picture behind. Votes and ads without a picture look as before.
- **Not on the public front page:** saved photos open only for people who are signed in, so visitors see the open question without its picture.
- **Archive, "Export to Excel":** a real .xlsx with everything the search and filters find now, not only the page. Twelve columns, real dates and numbers, Jordan time, and a second sheet that says when it was made and with which filters. No name, phone or email of a resident. Text that starts with = + - or @ stays text. One file takes the newest 10,000 reports; with more, the page and the file say so. For the reviewer, supervisor, manager and super admin, each city only its own.
- **Files:** `Services/Export/ExcelFile.cs` (writes the file without a package), `Services/Figures/ArchiveWorkbook.cs`, `Views/Shared/_PicturePick.cshtml`, `_VotePicture.cshtml`, `js/picture-pick.js`.
- **Migration `VoteAndAdPictures`:** column `photo_url` in `proposal` and `volunteer_ad` (60 tables, 22 migrations). New address: `GET /admin/archive/export`. No package.
- **Checked:** 665 .NET tests passed (13 new, 4 live AI skipped). On the copy `RoadNa_Job1` in headless Edge: the forms used by hand (wrong file, remove, send), the Excel button for seven roles, and the pages at 1440, 1024, 390 and 360 in every look. The file was opened in the real Excel. Not checked: a real phone, Firefox, Safari, a screen reader, a file with over 10,000 reports from the database. The Python tests were not run (no Python changed). `RoadNa` was not touched.
- **Pictures:** `../RoadNa-before/phase-16-pictures-excel` and `../RoadNa-after/phase-16-pictures-excel`. The pictures inside the votes and ads there are only test pictures.
- **Next:** his look at part C, then step 8 (volunteers).

### Session 2026-12-25 - step 8, part A: when a resident is free
- **Picture test first:** qwen3.5:9B on his computer reads pictures: 11 of 12 right, 4 to 5 seconds each. It missed a car plate, so part C needs its own check for plates, faces and papers.
- **One control for "My days" and "Offer help"** (`js/time-pick.js`, `css/time-pick.css`): picked days, a period, or days that repeat (weekend, weekday, every day or chosen days; every week or every second week; an end date if wanted). Hours in steps of 30 minutes, with Morning, Afternoon, Evening and Any time. A live sentence says the choice in words. Up to 10 times, 31 days in one time, one year ahead, never a past day, Jordan time, the week starts on Sunday. A time ends at midnight at the latest: later hours are a second time.
- **Hours are only a hint.** They never stop joining, inviting or accepting, and never hide a person from the manager. The page says so.
- **My days** saves every change at once. The first time asks for the signature if it is missing. **An offer** starts with the times of My days and keeps its own copy. Offers from before keep the words the resident wrote.
- **No open ads:** the big card is small, with "Offer help" and "Choose my days", the form gets the room, and the week of the resident is beside it.
- **Manager:** reads the times in words on offers and volunteers, and filters by a day of the week or by one date.
- **Files:** `Services/Volunteers/FreeTimes.cs` (rules and words), `Repositories/FreeTimeQuery.cs` (who is free then), `Data/Entities/FreeTime.cs`. The words are written twice, in C# and in `time-pick.js`; `time-act.mjs` compares them.
- **Migration `FreeTimes`:** tables `free_time` and `free_time_date`, the old days and parts of the day are moved into them, then `free_days` and `free_times` are dropped (62 tables, 23 migrations). Tried forward, back and forward on the copy. No package, no new address.
- **Checked:** 674 .NET tests passed (9 new, 4 live AI skipped), 191 Python tests passed. On the copy `RoadNa_Job1` in headless Edge: the first use with the signature, every type of time, offers and the manager's filters pressed to the end; the resident's tabs in light and dark at 1545, 1024, 768, 390 and 320, the manager's in dark, light and glass at 1545, 1024, 768 and 390 (contrast, sideways scroll, button lines, touch size, script errors). Not checked: a real phone, Firefox, Safari, a screen reader. `RoadNa` was not touched.
- **Pictures:** `../RoadNa-before/phase-17-volunteer-time` and `../RoadNa-after/phase-17-volunteer-time`.
- **Next:** his look at part A, then part B (things).

### Session 2026-12-25 - step 8, part B: lending or giving things
- **His answers:** hidden place data is taken out of all new photos; two small extras, "Offer it again" and a warning about doubles.
- **"My things" is a form** (`js/resident/thing.js`, `css/resident/thing.css`): 1 to 3 pictures, name, how many, kind (vehicle, tools, building materials, equipment, a space, something else), lend or give, back by, condition, delivery, driver, note, and the free times of part A. Only the fields that fit the kind are shown. On phones it has 4 short steps. Beside it stands what the city will see.
- **Nothing is lost:** the form is kept on the resident's own device for 14 days, with its pictures (`js/draft.js`), when the page closes or sending fails.
- **A new thing waits as "Waiting for the check".** No staff page shows it before RoadNa AI says yes, and a change sends it back to the check. **The check itself is part C, so until then every new thing keeps waiting.** The unit (pieces, bags) also comes with part C.
- **Mine:** picture, quantity, times, status. Change or take back until the city answers. After a no, or when a lent thing is back, "Offer it again" fills the form with its own copy of the pictures.
- **Manager:** a list and a detail with the pictures (they open bigger), filters by kind, day of the week and date, "Waiting for the help", "Things on loan" with the button Returned, and the figure "Things on loan".
- **Photos:** `Services/Uploads/PhotoCleaner.cs` takes the place, the time and the camera out of every photo saved from now on (reports, crew photos, votes, ads, things), without a package and without making the picture worse. Photos from before are not changed.
- **Migration `VolunteerThings`:** tables `volunteer_thing` and `volunteer_thing_photo`, and the offer status `checking` (64 tables, 24 migrations). Tried forward, back and forward on the copy. New addresses: `POST /resident/volunteer/thing`, `POST /resident/volunteer/change-offer`, `POST /admin/volunteers/offer-returned`. No package.
- **Checked:** 689 .NET tests passed (15 new, 4 live AI skipped), 191 Python tests passed. On the copy `RoadNa_Job1` in headless Edge: the form pressed to the end as resident and manager (wrong picture, too big, missing fields, no network, closed page, doubles, change, another person's offer, sending past the page, keyboard), and every page in light and dark at 1545, 1024, 768, 390 and 320, the manager's also in glass. In the copy the offers were moved past the check by hand, because the check does not exist yet. Not checked: a real phone and its camera, Firefox, Safari, a screen reader. `RoadNa` was not touched.
- **Known, from before:** the report form and the crew's photo form allow 60 MB, but the server stops at about 28 MB for all photos together, so several very big photos can fail.
- **Pictures:** `../RoadNa-before/phase-18-volunteer-things` and `../RoadNa-after/phase-18-volunteer-things`.
- **Next:** his look at part B, then part C (the AI check).

### Session 2026-12-26 - step 8, part C: the AI checks a thing before the city sees it
- **One press on "Send my offer":** the offer is saved, the page shows "RoadNa AI is checking it" with a Stop button, and a yes sends it to the city by itself. The other answers: Fix (with the reason beside its field), One question ("5 cubic metres or 5 bags?"), Not allowed, Private picture, Waiting for the check, Not sent (stopped). "I think it is right" opens a field to explain, then it is checked again. A face, a car plate or papers cannot be explained away: that needs another picture.
- **The model says facts, the code decides.** AI service: `app/services/thing_checker.py`, `POST /check-thing`, always the local model. Three kinds of questions: each picture alone, the words alone (so a nice picture cannot hide "rifle"), then all together. The website checks the answer again (`Services/Volunteers/ThingChecks.cs`): a unit outside the list, a yes with a problem in it, or an unreadable answer is never a yes.
- **Privacy:** the model gets the name of the thing, kind, number, condition, note, explanation and the small pictures. Never a person, phone or address.
- **AI off or slow:** the thing waits and is tried again after 1 to 10 minutes by `ThingCheckWorker` (it reads what is due from the database, so a restart loses nothing). When nobody looks at the page, the answer comes as a message. At most 10 checks an hour for a person, 60 seconds until "Waiting for the check", 90 seconds limit.
- **Unit:** from the check, 12 units in `Statuses.ThingUnit`, the same list in Python (a test compares them). Shown everywhere as "30 pieces".
- **Manager:** "Checked by AI" with what the picture shows. A thing without a yes is never in the page.
- **Migration `ThingChecks`:** tables `volunteer_thing_check`, `volunteer_thing_problem`, column `volunteer_thing.unit` (66 tables, 25 migrations). Things that already waited get a check. Tried back and forward on the copy. New addresses: `GET /resident/volunteer/check`, `POST /resident/volunteer/check-again`, `POST /resident/volunteer/stop-check`. No package.
- **Checked:** the real model with 41 cases and 22 different pictures, all 41 right in the last run (3.6 to 9.6 seconds, middle 4.5), after wrong answers in earlier runs were fixed by rules. All pictures are drawings, not phone photos. 715 .NET tests passed (26 new, 4 live AI skipped), 220 Python tests passed (1 skipped). In headless Edge on the copy: every answer with the real AI (`check-act.mjs`), AI off, unreadable, strange and slow with a stand-in AI (`check-off.mjs`, `fake-ai.mjs`), keyboard and three fast presses (`check-keys.mjs`), every state in light and dark at 1545, 1024, 768, 390, 320 and the manager also in glass (`check-looks.mjs`). Not checked: real phone photos, a real phone, Firefox, Safari, a screen reader. `RoadNa` was not touched.
- **Pictures:** `../RoadNa-before/phase-19-ai-check` and `../RoadNa-after/phase-19-ai-check`.
- **Next:** his look at part C, then part D (suggestions).

### Session 2026-12-26 - step 8, part D: suggestions
- **Manager, "Best matches for your ad":** up to six people and things for each open ad, with "Fits well" or "Ask first" and one sentence made of real facts. Buttons Invite and "Use it for this ad" (accepts the offer and links it to the ad in one step). "See who fits" stands on each open ad. Supervisor and admin see the list without buttons.
- **Resident, "Ads that fit your days":** up to three ads of the chosen cities in My days, with Join. No ad that fits: the title is "Open ads". No ad at all: no card.
- **The code decides, the AI only judges words.** `Services/Volunteers/AdMatching.cs` compares date, hours, city, skills and things. Hours change only the order. People who take a break, who applied already, or whose skill or thing does not fit are not suggested. Nothing happens by itself: the manager chooses, the resident decides.
- **AI service:** `app/services/fit_judge.py`, `POST /fit-ad`, always the local model. It names the kind of work, the code knows which kinds need somebody trained, so somebody without a skill is never "Fits well" for electricity, gas, a roof or teaching. (Corrected 2026-12-30: this was not true before the AI had answered, then everybody who was free that day was "Fits well" on a work ad. Fixed in phase 54. Still not safe: the model itself sometimes says "helps" for the wrong skill, see phase 54.) `AdFitWorker` asks in the background and saves one answer per ad, kind and words, never per person. No name, phone or area is sent. A name a resident writes about somebody else cannot be recognised.
- **AI off:** the list still works. (Corrected 2026-12-30: on a work ad everybody who was free that day was "Fits well" with the AI off. Since phase 54 nobody is; a shared word only helps the order, and it is enough only for a thing that is offered to an ad for things.)
- **Daily analysis:** "N volunteers are free this weekend." and the number "Free this weekend" in place of "Hours this year" (those stand on the same page). Left out when nobody is free.
- **Migration `VolunteerFits`:** table `volunteer_fit` (67 tables, 26 migrations). No new website address, no package. Help page: one new answer. `data/shared/volunteer-work.md`: a paragraph for RoadNa AI.
- **Different from the drawings:** "RoadNa suggests" instead of "The AI suggests" (true also with the AI off), "You are free then." in white instead of amber (too weak on teal), a Join button in the resident's card, a list instead of buttons for more than two ads.
- **Checked:** 741 .NET tests passed (26 new, 4 live AI skipped), 237 Python tests passed (17 new, 1 skipped). Real model: 29 jobs in English and Arabic, 120 of 121 answers right, the same in two runs, 1 to 2 seconds each; the miss is folding tables for "Hand out water". Earlier versions of the question were wrong more often, also for electric work. In headless Edge on `RoadNa_Job1`: every button to the end, the keyboard, every state at 1545, 1024, 768, 390 and 320, and once with the real AI. Not checked: a real phone, Firefox, Safari, a screen reader. `RoadNa` was not touched.
- **Pictures:** `../RoadNa-after/phase-20-suggestions`.
- **Next:** his look at part D, then step 9 (the last check of every page, role and look).

### Session 2026-12-26 - step 9, part A: every page, role, look and size
- **Checked:** 58 pages for eight kinds of visitor (not signed in, resident, crew member, crew leader, reviewer, supervisor, manager, super admin), at 1545, 1024, 768, 390 and 320, in every look: about 2,400 views, then 1,575 again after the fixes. No role can open a page it must not see. No sideways scroll, no script errors, no buttons or fields without a name.
- **Fixed:** the empty crew AI page for the super admin; the reset password page without a link from the email; the missing "View only" bar on a resident's report for the super admin (the server already refused); crew page rows and City view buttons on phones; the wrapped label in City view; the Live map said 0 everywhere while it loaded; the cut map credit; a missing icon.
- **Removed:** the old page `/directory`, moved to `BackEnd/archive/directory-page-2026-12`.
- **Problem list, waits for him:** the report form and the crew photo form say up to 60 MB, but the server stops at about 28 MB for all photos together.
- **Tests:** 745 .NET tests passed (3 of `/directory` gone, 7 new in `SmallRedirectTests.cs`), 4 live AI tests skipped. Python was not touched.
- **Not checked:** a real phone, Firefox, Safari, a screen reader. The buttons themselves are part B.
- **Pictures:** `../RoadNa-before` and `../RoadNa-after`, `phase-21-last-check`.
- **Next:** his OK, then part B.

### Session 2026-12-26 - step 9, part B: the real work pressed to the end
- **How:** real mouse presses, typing, files, place and offline mode in headless Edge on the copy `RoadNa_Job1`, several people at once. `RoadNa` was not touched, no email was sent.
- **Pressed:** a report from photo to fixed, sent back once and reopened once; withdrawn, turned down, merged, returned by the crew, more time, escalated and decided; crews, people and vehicles; a new city from the first step to open; sign up, passwords, passkey, lock after wrong passwords; votes and volunteers; everything with the keyboard only; reduced motion and rest in normal motion; the AI off, with a stand-in, and the real one.
- **Fixed, sign-in:** a turned-off person with an open browser could go on working. Now the open sessions end within about a minute. After changing your own password this browser stays signed in, all others are signed out. No new package, table or address.
- **Fixed, small:** four fields took more letters than the server (reopen reason, note for more time, crew name, ad title); a new city with an empty name now says so before it talks about email.
- **Photo limit, his yes:** four big photos together (over about 28 MB) could not be sent, and the resident read "The internet is too slow or gone". The report form and the crew photo form now take 60 MB together, 10 MB for each photo. Tried with five photos of nearly 10 MB as resident and four as crew.
- **Tests:** 747 .NET tests passed (2 new, 4 live AI skipped), 237 Python tests passed (1 skipped). The real AI: chat with its source in English and Arabic, one report, 32 checks of things, all right. A nearly full graphics card makes a thing check about 28 seconds instead of 5.
- **Not checked:** a real phone, Firefox, Safari, a screen reader, real phone photos.
- **Pictures:** `../RoadNa-after/phase-22-real-work`.
- **Next:** his OK, then part C (build warnings, all tests, the numbers in the documentation and slides).

### Session 2026-12-26 - step 9, part C: the leftovers
- **Build:** the 5 warnings are gone. A full rebuild says 0 warnings, 0 errors. No behaviour changed.
- **Tests:** 747 .NET tests passed (4 live AI skipped), 237 Python tests passed (1 skipped), none failed.
- **Documentation (Word and PDF) and slides:** 67 tables (was 58), 26 migrations (was 19), 984 tests (was 811), commit bed7605, dates to 26 December. New in the text: the messages of a job, free days, things to lend and suggestions, the check of things, three AI routes, the end of open sessions when an account is turned off, and place, time and camera taken out of photos. The route for summaries is out of the table, because the website no longer calls it. Still 29 pages; the yellow blanks are untouched.
- **Slide "It works today":** the page for team leaders' messages and the volunteer offers are finished, so they are no longer under "Next".
- **Readmes:** `BackEnd/README.md` said "no real sign-in yet", 48 tables and nine migrations; `AIService/README.md` said 165 tests. Both are right now.
- **Not changed:** the commit in the document must be changed when he submits a later one. The pictures in the document and slides are from 25 December.
- **Old versions:** `../RoadNa-docs/archive/2026-12-26-old-numbers`.
- **Next:** his OK, then step 10 (the short real video).

### Session 2026-12-26 - the glass top bar and the Cities page
- **His wish:** the top bar in the glass look was still a dark strip that looked separate from the website. His OK for step 9 part C came with it. No video yet.
- **Top bar, glass only:** at the top of the page there is no ground, blur or line behind the numbers, search, buttons and name. When the page is scrolled, a round glass card fades in behind them: corners, border and shine of the side menu, 11 px from the menu, 8 px from the top, never in the lane of the AI button. The space above the card is only blurred, so no half words stand there. With reduced motion it appears at once; with reduced transparency the card is solid. Dark and light are as before.
- **How:** `css/staff.css` draws the card with `::before`, so the search results and the account menu still open over the page. `js/staff-menu.js` says when the page is scrolled (it watches a small mark at the top, no scroll events).
- **Cities page:** the city you work in shows "You work here now" and "Open the dashboard"; the others keep "Work in this city". The number under the title is now "Open reports, all cities". An Arabic name on two lines (Aqaba) starts on the same side as the short ones.
- **Checked** on the copy `RoadNa_Job1` in headless Edge: 13 pages (normal, map and the crew's computer pages) at 1440 and 1920 with the wide and the narrow menu, search and account menu over the card, Aqaba at 1440, 390 and 320. Lowest contrast in the bar 4.59. Map pages do not scroll, so the card never appears there.
- **Tests:** build without warnings, 747 .NET tests passed (4 live AI skipped). Python was not touched.
- **Not checked:** a real phone, Firefox, Safari.
- **Pictures:** `../RoadNa-before` and `../RoadNa-after`, `phase-23-top-bar`.
- **Next:** his look. Then, before the video: the Heat map like drawing 09-04, the blocks he chose (Dashboard, Deadlines and Check work, small staff extras), then ask him about Shifts (09-03) and Work board (02-05).

### Session 2026-12-26 - the Heat map like drawing 09-04
- **His look at the top bar and the Cities page:** "Yes, it is OK". Committed by him (69507af).
- **The heat:** coloured hexagons in place of the round clouds, made from the real places of the reports. A hexagon with reports has one of four colours and its number stands in it. One that is only beside a report is pale. A press says the real number, the area and the kinds; a pale one says "0 reports here". The key explains the pale one in one line. Hexagons stay about 45 px wide, so a finer map has smaller places and each number is right for the zoom you see.
- **Filters button:** the kinds stay on the map; period, district and the layers (heat, dots, crews) are in a box. The button shows how many are changed ("Filters 2"), the line under the title says what is shown ("Last 7 days, Downtown"), "Reset" goes back to the normal view (the kind too). Esc or a press outside closes it. On a phone it comes from the bottom and the map stays visible above it.
- **Dots** are off at first. **Trend card** is one line in "Busiest areas"; its "See crews" link went with the card. The change against the period before is only said when that period lies in the 90 days the page has.
- **AI card:** new button "Show it on the map" when its sentence names an area. The drawing's "Next 7 days" with rain is not built: there is no weather data.
- **Keyboard:** Tab stops once on the hexagons, the arrow keys go to the next one, Enter says its number.
- **How:** `js/admin/heatmap.js`, `css/admin/heatmap.css`, the view, the colours `--heat-1` to `--heat-4` in `css/base.css`; the old clouds are out of `js/map.js`. No new route, table or package.
- **Checked** on the copy `RoadNa_Job1` in headless Edge: the numbers add up to the data at every zoom, for every kind, for 7 and 30 days and for one district; dark, light and glass; 320 to 1920 px. Lowest contrast of a number 4.88.
- **Tests:** build without warnings, 747 .NET tests passed (4 live AI skipped). Python was not touched.
- **Not checked:** a real phone, Firefox, Safari, a screen reader.
- **Pictures:** `../RoadNa-before` and `../RoadNa-after`, `phase-24-heat-map`.
- **Next:** his look, then the Dashboard blocks (vehicles card, small live map).

### Session 2026-12-26 - Dashboard blocks: vehicles and the small map (drawing 01-01)
- **His look at the Heat map:** "Yes, it is OK".
- **His choices:** the map stands beside "Fixed on time", "Load by department" and Vehicles share the next row, "Due next" stays wide. The map shows only what needs eyes. The colours of the other maps; late is a mark, not a colour; a key in words with the real numbers; no empty map.
- **Small map:** red waits for a crew, orange is being fixed, "!" is late. It stands still and never catches the scrolling. A press anywhere on the card opens the Live map; a supervisor may not open that one, so theirs is called and opens the Operations map. The numbers are the same as on the cards beside it. With nothing to show it says "Nothing is late or waiting now".
- **Added to his rules, so the numbers are true:** finished work that is late and still waits for the supervisor is violet with "!" ("To check, late"), because "Late now" counts it too. A report without a crew after the city's time to respond has the same "!" as on the other maps and its own line, "Waiting too long".
- **Vehicles card:** "4 of 5 working", at most 6 vehicles with picture and plate, the ones out of work first and red, "Out of work" in words. A press opens the vehicle. A supervisor gets only their department's.
- **Left out of the drawing:** crews and their routes on the map (no vehicle sends its position), the yellow truck with low pump pressure (no such data).
- **How:** `Areas/Admin/ViewModels/DashboardMap.cs`, the Dashboard view, `js/admin/dashboard.js`, `css/admin/dashboard.css`, the small dot in `js/map-pins.js` and `css/map-pins.css`. No new route, table or package. The streets load only when the card comes near the screen.
- **Checked** on the copy `RoadNa_Job1` in headless Edge: dots against numbers, press, wheel, keyboard, manager, supervisor and super admin, a city without data, 320 to 1920 px, 1 to 6 vehicles, dark, light and glass. Lowest contrast in dark and light 5.35.
- **Tests:** build without warnings, 754 .NET tests passed (7 new, 4 live AI skipped). Python was not touched.
- **Not checked:** a real phone, Firefox, Safari, a screen reader.
- **Pictures:** `../RoadNa-before` and `../RoadNa-after`, `phase-25-dashboard-blocks`.
- **His look:** "Yes, it is OK".
- **Next:** a plan for Deadlines and Check work.

### Session 2026-12-26 - Deadlines (09-02) and Check work (02-04)
- **His choices:** both pages together, with his own rules for the filter, the button and the window (below).
- **Deadlines, filter "No crew":** the first filter is now "All jobs", because reports without a crew are not in it. "No crew" always shows its number, red when one waits too long. The longest waiting is first; a row says "18 h left to answer" or "2 days too long", by the city's own "Answer in" time, with the same rule as the maps.
- **"Ask for a crew"** (manager, supervisor, super admin working in the city): every active reviewer gets a message under "Needs you", which opens the report in Review and assign and leaves by itself when the report gets a crew, is turned down, merged or withdrawn. The row says who asked and when, for everybody. Again only after 4 hours. A city without an active reviewer: "This city has no reviewer yet" and nothing is sent, with a link to Accounts for the super admin (only they may open it). The resident is told nothing. The server checks role, city and time.
- **Why not "Find a crew":** only a reviewer can assign, and a reviewer has no Deadlines page. So everybody on this page asks.
- **"On time, last 6 months":** beside "What we promise"; months of Jordan, bars from 0, "None" for an empty month, no goal line, because no goal is saved. "When a job runs late" stands under them.
- **Check work:** the crew leader's name and a call button (only when a phone number is saved), and "See the full history": the steps of the job page, newest first, with who, day, time and the reason of a rework or a moved deadline; "Open the job page" opens in a new tab; Esc and a press outside close it; it fills a phone screen.
- **Changed on the job page too:** a moved deadline now says its reason, and every line shows the day.
- **Left out of the drawings:** "What the AI sees" (no such data).
- **How:** `Services/Work/CrewAskService.cs` (the message itself is the record of who asked; no table, column or migration), `Services/Work/JobHistory.cs` and `Views/Shared/_JobPast.cshtml` (one history for both pages), `Infrastructure/DeadlineReasons.cs`, `_NoCrew.cshtml` and `_OnTime.cshtml` beside the Deadlines view, `ListOnTimeMonthsAsync` in the Dashboard service. One new address: `POST /admin/sla-orders/ask-crew`.
- **Checked** on the copy `RoadNa_Job1` in headless Edge (`.verification/tools/part26-act.mjs`, `part26-months.mjs`): asking by mouse, double press and keyboard, a refresh, another person, every role, another city, no reviewer, Needs you, search, the window with mouse and keyboard, the same lines as the job page, ticks stay, 320 to 1920 px, dark, light and glass, reduced motion. Lowest contrast 5.35.
- **Tests:** build without warnings, 773 .NET tests passed (19 new, 4 live AI skipped). Python was not touched.
- **Not checked:** a real phone and a real call, Firefox, Safari, a screen reader.
- **Pictures:** `../RoadNa-before` and `../RoadNa-after`, `phase-26-deadlines-check-work` (the phone number of the crew leader was only there for the pictures).
- **His look:** "Yes, it is OK".
- **Next:** a plan for the small staff extras.

### Session 2026-12-26 - the four small staff extras (09-05, 10-02, 10-03, 03-02)
- **His choices:** all four together, with his own rules for each one (below). The file also has every single cost.
- **Budget to Excel** (`GET /admin/finance/export?year=`, manager, and super admin in the working city): Departments, Months, Repairs, Each cost, About this file. "Each cost" adds up to "Repairs", and "Repairs" to the spent money of its department on the page. Costs no repair of the city explains are one row, "Costs that belong to no repair". Real numbers, real dates in Jordan time, notes stay text. A year without costs gives the headings and "No costs yet". The page counts months in UTC, so a month starts at 3:00 am Jordan time; the file says so.
- **Last seen on Accounts:** new column `app_user.last_seen_on`, a day and never an hour, written at most once a day per person (`Services/Auth/LastSeen.cs`, `Infrastructure/LastSeenFilter.cs`). Migration `20261226175357_LastSeenDay` fills it once with the day of the last sign-in. Residents are never written. Opening a page or doing something counts; what a page asks for by itself does not (it asks for data and not a page, or the action is marked `[ByItself]`). Staff and crew profiles say "The super admin can see the day you were last here."
- **AI documents:** "12 saved questions used it": one query for the whole list, only the number, an answer counts once per document, a deleted chat that can still be undone is not counted.
- **Small map on the Live map** (`js/admin/live-mini.js`): the whole city, dots and late mark of the other maps, a frame round the visible part, the name of the nearest area. A press or the arrow keys move the big map, Home goes back. Close, "Small map" opens it again, remembered in the browser. 178 px high, 150 px on a low screen like 1536 x 734; the crew list gives it room and scrolls. No crews on it, not on phones or in a window lower than 600 px, hidden behind an open panel at 940 px and less. It shows the reports and areas, not the saved border, because the border of Irbid is the whole governorate.
- **Checked** on the copy `RoadNa_Job1` in headless Edge (`part27-map.mjs`, `part27-map-act.mjs`, `part27-act.mjs`, `part27-self.mjs`, `part27-size.mjs`, `part27-cities.mjs`): every role, the file read back and compared with the database (5,160 JOD, 12 costs), the small map at 10 sizes against the credits, days switch, replay, open panel, 14 crews and Full map, mouse and keyboard, a city without reports, three looks, 320 to 1920 px, reduced motion. Lowest contrast above 4.5.
- **Tests:** build without warnings, 798 .NET tests passed (25 new, 4 live AI skipped). Python was not touched.
- **Not checked:** the file in Excel itself, a real phone, Firefox, Safari, a screen reader.
- **Pictures:** `../RoadNa-before` and `../RoadNa-after`, `phase-27-staff-extras` (the 12 questions and some of the days are test data of the copy).
- **His part:** back up `RoadNa` before the next build or start, because the site runs the new migration by itself.
- **His look:** "Yes, it is OK".
- **Next:** ask about Shifts (09-03) and Work board (02-05), then the video.

### Session 2026-12-26 - the Work board (02-05), to look and open
- **New page** `/admin/work-board`, first under Reports in the menu and in the role table on Accounts. For the reviewer, supervisor, manager and super admin, only the working city. It replaces "moving a card" of the step 7 list: nothing can be dragged.
- **Five columns:** To review, Waiting for a crew, Being fixed, To check, Done today (since midnight, Jordan time). The numbers come from `DashboardService.CountWorkAsync`, and the Dashboard takes its own numbers from the same method. Each column shows 4 cards.
- **A supervisor** gets the numbers and cards of their own crews in the last three columns, and the column says "Your crews". The first two have no crew yet, so they show the whole city. The server takes the person from the sign-in (`WorkBoardService`, `ReportCrews.OfSupervisor`: the crew of a report is the one on its last job).
- **Order:** late or waiting too long, then critical, then the oldest. "Late" only for jobs, "too long" only for reports without a crew. Done today shows the newest first.
- **Where cards and "more" lead** (`WorkBoardLinks.cs`): only to pages the role may open. New filters on existing pages, no new route: Deadlines `?show=fixing` ("Being fixed"), Archive `?days=1` ("Today") and `?crews=mine` (only does something for a supervisor), Operations map `?show=progress` and the other kinds for the reviewer.
- **Phones and narrow windows:** one column at a time, the five names with their numbers as tabs; the address keeps the open one, so Back returns to it. A card without a photo, or with a photo that cannot be loaded, shows a small map.
- **Left out of the drawing:** the AI line, the crew filter, buttons on the cards, dragging.
- **Known:** two old reports of the test copy (RN-2026-0102 and RN-2026-0104) are "being fixed" without a job, so the board and the Dashboard say 31 and the Deadlines list has 29.
- **Checked** on the copy `RoadNa_Job1` in headless Edge (`part28-act.mjs`, `part28-more.mjs`, `part28-last.mjs`, `part28-land.mjs`): every card and every "more" as each of the four roles, crew and residents are sent to their own page, two cities without reports, a supervisor without crews, 320 to 1920 px, 1536 x 734 without sideways scroll, keyboard, reduced motion, contrast in the three looks.
- **Tests:** build without warnings; 809 .NET tests passed (11 new, 4 live AI skipped), run again after the last change.
- **Not checked:** a real phone, Firefox, Safari, a screen reader.
- **Pictures:** `../RoadNa-before` and `../RoadNa-after`, `phase-28-work-board`.
- **Next:** his look, then Shifts (09-03), only the week plan, then the video.

### Session 2026-12-27 - his test notes, part 1

He approved the Work board (2026-12-26), tested the site himself and wrote notes in seven parts. This is part 1 only. His rules came from the question cards of this day. Before and after pictures: `phase-29-test-notes-1` in `../RoadNa-before` and `../RoadNa-after`.

- **One migration, `20261227072023_CostsPhotosPart1`:** seven columns, one changed rule, one changed view. Tried on a copy forward, back and forward: counts, sums and checksums the same. Going back keeps the marks in a helper table `going_back_20261227`: a corrected cost stands at 0 in the older version meanwhile, a message that was only a photo reads "Photo removed", and going forward puts everything back.
- **Costs (new card on the job page, `_Costs.cshtml`):** only the crew's supervisor, the city manager and the super admin; the server leaves the card out for everybody else. A cost is corrected or cancelled with a reason, once per line; the old line stays, crossed out and marked. One rule for what counts: `Repositories/CostRules.cs` (Budget, months, repairs, Excel, the view). Budget opens the job page at the card. After approving: "Add what it cost". Above 0, two decimals, and a very high amount asks once (`Infrastructure/MoneyText.cs`).
- **"See it fixed" on the home page:** the supervisor ticks "Show these two photos on the home page" while approving, or later on the job page (`POST /admin/job/home-photos/{id}`). `/public/fix-photo/{id}` checks every time: ticked, closed, city open. Nothing ticked: the card stands without photos.
- **Taking photos away:** a resident until a reviewer decides (`ReportPhotos.cs`, at least one photo stays, five at most; the reviewer is told "The photos changed, look again"); a crew on its open job (`CrewPhotoRules.cs`: the last photo from before the work stays, the leader all, a member their own); message photos by the sender while the job is open; the picture of a vote or an ad by the manager while it is open, or another one in its place. Files go to the `removed` folder, never deleted.
- **The AI suggestion** reads only title, description and flags, never the photos, so nothing runs again when photos change.
- **Phones:** "From lost messages to one clear road" and "Irbid to Aqaba" are vertical roads; log in fits 360 x 640 with "Use Face ID or fingerprint"; sign up is four steps (`js/account/register.js`, `RegisterViewModel.Refuse` opens the step the server refused), with room left for the email code and "Find my city" of part 3; the report photos are one row with buttons, and "Add another photo" never moves.
- **City view:** the light bar and "7 days, 30 days" stand in one row (`.city-bars`), so they cannot cover each other. Found while testing at 1041 to 1200 px and on phones. The open building now ends above the bar, and the long line with the time goes away under 1240 px, where it broke into three lines.
- **Mistake found and fixed:** the City Hall card in the City view always said 0 to review, 0 waiting, 0 late (`city.js` read the names with a capital letter).
- **"Take part":** the phone tab, with two halves on top of both pages (`_TakePart.cshtml`); a computer keeps both links. Home always has a volunteer card: the first open ad and how many are open, or "No open ads, offer your help".
- **"Volunteer rules"** instead of "Volunteer policy" everywhere people read it, with the one line under it. Code and table names stay.
- **Tests:** build without warnings; 844 .NET tests passed (4 live AI skipped), then 6 new sign-up tests passed; 237 AI tests passed. Browser checks on the copy `RoadNa_Job1`: `.verification/tools/part29-*.mjs` at 360, 390 and 1536 x 734.
- **Not checked:** a real phone, Firefox, Safari, a screen reader, a real password manager. That a crew member can remove only their own photo is covered by tests, not by the browser.
- **Next:** his look at part 1, then part 2 (maps).

### Session 2026-12-27 - his test notes, part 2 (maps)
Part 1 was pushed as 000bae0. No table, migration or package in part 2. Two new addresses: `POST /public/find-city` and `POST /admin/review-assign/ask-photo/{id}`.
- **Reports in one place are one round mark** on the operations map, Live map, City view, public map and home page (the Heat map keeps hexagons). The rule stands alone in `js/map-groups.js` (no map tool in it, tested with Node through `dotnet test`): the same pins at the same zoom give the same groups, in any order. What people see is in `js/map-group-view.js` and `css/map-groups.css`: ring of states, "!", a list at the side (from the bottom on phones), "Zoom in", up to 12 reports on one spot fan out and more open from the list. The opened report stays its own pin; crews are never in a group; the refresh keeps the list, the focus and the map. Tried with 2, 40 and 500 reports.
- **City view, frames per second** (1536 x 734, 65 pins): before 83 to 85 at rest and 75 to 76 while turning; after 80 to 81 at rest and 81 while turning. It counts again only when the camera rests.
- **City menu** in the heading of the home page and the public map (`Views/Public/_CityMenu.cshtml`, `js/public/city-menu.js`): open cities only, `?city=zarqa` in the address, a wrong or closed name falls back. Visitors: remembered on the device (cookie `roadna_visit`). A signed-in resident starts with their own city. One open city: only the name.
- **`PublicRepository` looks past the city filter** (`IgnoreQueryFilters`), each read for the one city it names. Nothing else does. `PublicCityTests` holds that. **Found by an older test and fixed before he got it:** past the filter, a quote showed the first name of a resident of another city. A name now shows only for residents of the city the page is about.
- **"Use my location"** (`Services/Cities/CityFinder.cs`, `Infrastructure/AskLimits.cs`): after a press only, rounded to about 100 m, not saved or logged, with a limit per visitor. At a border it shows both cities. It also gives the nearest area, for sign up in part 3.
- **"Me too" and following today:** only for a report of the resident's own city, or one they sent themselves elsewhere. So both buttons are hidden in another city.
- **Ask for a photo** (`Services/Reports/PhotoAskService.cs`): one rule for Review and assign and the Live map. Reviewer only, while the report is to review, once a day per report (Jordan day). The message to the resident (`photo_asked`) is the record, so there is no table. The first photo after it tells every reviewer (`photo_added`, "Needs you") and marks the queue.
- **Menu around the pin on the Live map** (`pinMenu` in `js/admin/live-map.js`): reviewer "Send a crew", "Ask for a photo", "Same as another" (open reports within 300 m); manager "More time". The super admin only looks. Without a free crew it says "No crew is free".
- **Mistake of part 1, found and fixed:** sending a crew from the Live map or City view was refused for a report with photos ("The photos changed"), because the maps do not send the photo check of Review and assign. Now the server compares only when the page sent it.
- **Tests:** 881 .NET tests passed, 4 live AI skipped. Browser on the copy `RoadNa_Job1`: `.verification/tools/part30-*.mjs` at 360, 390 and 1536 x 734, as visitor, resident, resident of another city, reviewer, manager and super admin. The AI service did not change, so its tests did not run again.
- **Not checked:** a real phone, Firefox, Safari, a screen reader. That sending a crew works again was checked in the browser on the Live map, not on the City view (same server code).
- **Next:** his look at part 2, then part 3 (account and sign up).

### Session 2026-12-27 - an urgent fix after 10.1, and the plan of part 3
- **Mistake of part 2, already pushed in 10.1:** the front page "/" answered with an error. It shows the landing page from another controller, which did not find the two new city menu parts. All checks had opened `/public/landing`. The parts now stand in `Views/Shared`, "/" follows `?city=` and the remembered city, `PublicPartsTests` guards it, and `.verification/tools/doors.mjs` opens every main page as every role.
- **Phone road "Irbid to Aqaba":** the names and "Soon" stand at least 13 px from the road (measured at 360 and 390).
- **Part 3:** scanned, four cards and the `.env` question answered. His rules stand in `.claude/HANDOFF.md`. The local model judged 40 test names, all right, about 2.3 seconds each. That is a small test. No code yet.
- **Tests:** 882 .NET tests passed, 4 live AI skipped.

### Session 2026-12-27 - his test notes, part 3 (account and sign up)
10.2 (9747e59) was pushed before. **One migration, `AccountPart3`:** table `sign_up_code`; columns `city_found_by`, `name_state`, `name_state_at`, `photo_key` on `app_user`; `city_found_by` on `proposal_vote`. All may be empty. It runs by itself when the site starts, **so he makes a backup first**. Tried back (script) and forward (site start) on the copy `RoadNa_Job1`. Going back loses what was saved in them.
- **Email code** (`Services/Auth/SignUpCodeService.cs`, `SignUpMemory.cs`, `Controllers/SignUpController.cs`: `POST /account/send-code`, `/account/check-code`): 6 digits, 10 minutes, 5 tries, again after 60 seconds, limits for each email (5 an hour) and address. Only a keyed hash is saved; the key is `SIGN_UP_CODE_KEY` in `.env` (his yes; made on his computer, never shown). Without the key, or with email off outside Development, sign up says that codes cannot be sent now. "Confirmed" is remembered by the server for that browser and email, never in the form. The answer is the same when the email has an account; that person gets the email "You already have an account".
- **City by location or by hand** (`HomeCityService`, `PlaceAnswer`, `POST /account/find-place`, the same code as `/public/find-city`): saved are only the city, the area and "location" or "hand". A place that is not sure within 5 km is not used. "Find my city" also stands in the profile of somebody who chose by hand. The manager reads "3 of 12 voters chose their city by hand" only on a closed vote with at least 10 voters, as it was when they voted; not known is said apart.
- **Real names** (`NameRules`, `NameChecks`, `NameReviewService`, AI service `/check-name`, `POST /account/check-name`): rules first, the same in the page and on the server, then the local model for at most 4 seconds. It only asks kindly. "Names to look at" on the Accounts page (super admin only): "The name is fine" and "Ask for the real name". Also when a resident changes the name in the profile. Staff names stay as they were.
- **A small test of the names:** 40 names (26 real, 14 not), 40 right, and 3 orders hidden in a name did not work (`tests/test_check_name_live.py`, runs only with `RUN_NAME_TESTS=1`). It shows that the question works, not how often the model is right for everybody. In the site it takes about 0.5 to 2 seconds when the model is free. While it writes the daily analysis it is busy, and then there is no question and no mark.
- **Personal photos** (`PersonPhotoService`, `PersonPhotoFiles`, `Controllers/PersonPhotoController.cs`, `Infrastructure/FaceTagHelper.cs`, `_PhotoPick.cshtml`, `js/account/photo.js`): cut in the browser to 96 and 384 pixels, the place taken out again on the server, own folder `people`, opened only by `/account/photo/{id}` after the check of who asks and the city, `no-store`. Colleagues see their city, the super admin all staff, a resident only their own. Removed photos move to `people/removed`.
- **Found on the way and fixed:** every call from the website to the AI service waited 2 seconds, because Windows tries `::1` first for "localhost". `AiServiceOptions.Address` now asks 127.0.0.1 (2,037 ms before, 40 ms after for the same call). `.env` stays as it is.
- **Mistakes of mine, fixed before he saw them:** the photo helper was not switched on for the admin and resident pages, so the photo was missing there; `doors.mjs` now looks for that on every page. The crew profile broke on phones.
- **Tests:** 944 .NET tests passed (4 live AI skipped), 246 AI tests passed (2 skipped), then the live name test passed. Browser on the copy: `.verification/tools/part31-*.mjs` at 360, 390 and 1536 x 734, all roles, dark, light and glass; sign up also with reduced motion.
- **Not checked:** a real phone and its camera, a real email (never sent from a test; the emails are checked with a fake sender), Firefox, Safari, a screen reader. The live name test ran before the last small changes, none of them in the name check of the AI service.
- **Documentation:** "A true check of who a person is" (needs an official identity service) added to Future work in `docs/source/report_text.py`; the document itself is not built again yet.
- **Next:** his backup, his look at part 3, then part 4 (votes and messages).

### Session 2026-12-27 - four small fixes of part 2, and the plan of part 4
His approval of part 2 asked for four small fixes. They were still missing in 10.2. Part 3 was pushed meanwhile as fc56e5a "The latest updates 10.3"; these fixes came after it and are not committed yet.
- **The lines from opened reports to their shared spot were invisible:** `img, svg { max-width: 100% }` made the drawing 0 px wide, because `.mfan` is 0 px wide. `max-width: none` on `.mfan svg` (`css/map-groups.css`). Checked with 2, 3 and 12 reports on the operations map, public map, home page, Live map and City view, light and dark, at 1536 x 734 (extra reports in the browser only).
- **Found while checking:** in the City view the lines were dark in the light look, so at night they could not be seen. The scene follows the sun, not the look. There the lines are now always light with a dark edge; checked by day and by night.
- The comment in `js/public/city-menu.js` names `Views/Shared/_CityMenu.cshtml`.
- **`docs/source/presentation-page.html`** is the presentation as a web page. `python docs/source/build.py page` writes it from the same slides; the pictures, the font and the film stay beside it as files, so the first slide opens at once. It came into the project with 10.2, from the session about the README and the presentation link, not from part 2. Do not edit it by hand.
- **Sending a crew from the City view was pressed for real on the copy:** the reviewer sent Roads Crew 6 to RN-2026-0003 (4 photos). The job was saved, the crew and the resident got their messages, no error. Only the reviewer has this button there; the manager does not (as before).
- **Part 4 is scanned and his card answers are in `.claude/HANDOFF.md`. No code yet.** Before pictures: `RoadNa-before/phase-32-test-notes-4`.
- Pictures: `RoadNa-after/phase-31-part-2-fixes`. Tools: `part30-lines.mjs`, `part30-lines-city.mjs`, `part30-city-send.mjs`.

### Session 2026-12-27 - his test notes, part 4, first half: votes
Built after his "Yes, build part 4". The live messages are not started: first his backup. **One migration, `VoteEnd`:** table `proposal_end` (one row per vote) and the view `vw_proposal_status`, which now knows "cancelled". It runs by itself when the site starts, **so he makes a backup first**. Tried on the copy `RoadNa_Job1` forward, back (with a cancelled vote in it) and forward: votes, questions and decisions stayed the same each time (counts and checksums). Going back loses the reasons, and a cancelled vote is open or closed again.
- **One vote, changed at most once every 24 hours** (`Services/Community/VoteRules.cs`, the only place with the rule and its sentences). A window before the vote is saved, the time of the next change after it, "this vote is final" when voting closes sooner. The time is a whole minute, rounded up. Choosing the same answer again changes nothing and does not start the 24 hours again. Votes from before follow the rule too. The resident page and the home page say the same.
- **End early or cancel** (`ProposalService.EndAsync`, `POST /admin/community/end`): two buttons on an open vote, a window for the reason, then the question once more. Only an active manager of that city; the super admin sees the vote, the reason and who did it, but has no button, and the server refuses.
- **One lock for each vote** (`proposal-{id}`): voting, ending and deciding wait for each other. 12 times a vote and an end at the same moment on the copy: 6 votes came first and 6 were refused, no wrong result.
- **"Cancelled" is known by** `ProposalService`, `ProposalBoardService`, `ProposalRepository`, `PublicRepository`, `ForYouNumbers` (through `ListUndecidedAsync`), `CommunitySource`, the City view, the results, the messages and the view in the database. No count leaves the server for a cancelled vote. Each has a test in `VoteEndTests`, except the City view, which was checked in the browser with the data the server sent. No Excel file shows votes.
- **Messages:** `vote_ended_early` and `vote_cancelled`, one for each voter, with the reason, no count and no name of staff. A message holds 300 characters, so a longer reason stops after a whole word and says that the rest is on the votes page.
- **Tests:** 958 .NET tests passed, 4 live AI skipped. AI service not touched. Browser on the copy (`part32-votes.mjs`, `part32-guard.mjs`, `part32-looks.mjs`, `part32-city.mjs`, `doors.mjs`): 360, 390 and 1536 x 734, signed out and signed in; dark, light and glass; refused with real sign-ins for super admin, reviewer, supervisor, resident and crew leader.
- **Not checked:** a real phone, Firefox, Safari, a screen reader.
- Pictures: `RoadNa-before/phase-32-test-notes-4`, `RoadNa-after/phase-32-votes` (`before-after-phone.jpg`). The questions in them are test data on the copy.
- **Next:** his backup of `RoadNa` and his word, then the live messages (SignalR).

### Session 2026-12-28 - his test notes, part 4, second half: live messages
Built after his "Backup is made". **No migration, no package.** SignalR is part of ASP.NET Core; the browser file is `wwwroot/lib/signalr/signalr.min.js` 10.0.11 from cdn.jsdelivr.net with its MIT licence beside it (the SHA-256 was compared with his before use: the same).
- **Two new addresses, only signed in:** `/live` (the line) and `/live/count` (the number of the bell). Signed out both answer 401.
- **What goes over the line:** the numbers of the jobs with something new, and yes or no for the bell. No text, name, photo or count. The page reads through the addresses it already had, with the same checks. The browser cannot ask for anything (`LiveHub` has no methods to call).
- **Who hears a job:** the server asks the database at the moment of the message: the crew, its supervisor and the active reviewers of that city, the same people `JobMessageService` lets read it. There are no groups to join, so nobody stays in an old one after leaving a crew.
- **The bell** (`UnitOfWork`, after the save): told when a notification is made, read or removed, never when the work was undone. Things within 250 ms become one update. Mark, words, "(2)" before the page name in the tab, and one polite sentence for screen readers. One view for all pages: `Views/Shared/_Bell.cshtml`.
- **Whose line closes:** sign out at once (all tabs); a blocked account or a new password within 30 seconds (`LiveDoorWorker`; 22 seconds in the test). At most 40 lines for one person.
- **Open job** (`js/job-talk.js`): only changed messages are drawn again. Reading older ones: the list stays, a "New message" button goes down. The 20 second check runs only while the line is lost.
- **`js/live.js`** loads after the page and opens the line itself again: 2 seconds, then longer up to 2 minutes, with a random part. Residents and crews rest after 1 minute hidden, office staff do not. Not on the home page, the public map, Help and the sign-in pages, also not for somebody signed in.
- **Measured on the copy** (Release, 19 people, before / after without lines / after with 200 lines): memory after warm up 320 / 308 / 308 MB, with the 200 lines open 313 MB. Dashboard 147 / 143 / 146 ms, an open job 13 / 14 / 13 ms, crew task 9 / 9 / 9 ms, notifications 12 / 12 / 12 ms, resident home 96 / 102 / 100 ms. One message with 200 lines open: heard by 86 of 86 right ones and no wrong one, the last after 268 ms.
- **Mistakes of mine, found while testing and fixed:** the 401 was turned into a "not found" answer, so a signed-out page would have asked again and again; the "New message" button showed a piece of code, and on phones it stood behind the crew's bottom bar.
- **Tests:** 969 .NET tests passed, 4 live AI skipped (new: `LiveTests`). AI service not touched. On the copy with real sign-ins: `part33-who.mjs` (another city, another crew, resident, signed out, blocked, two tabs), `part33-talk.mjs`, `part33-bell.mjs`, `part33-line.mjs` (lost and back, line not possible, hidden, signed out elsewhere), `part33-many.mjs`, `part33-load.mjs`, `part33-looks.mjs`, `doors.mjs`; 360, 390 and 1536 x 734; dark, light, glass. "Hidden" was simulated in the page.
- **Not checked:** a real phone (also with the screen off), Firefox, Safari, a real screen reader, the Cloudflare tunnel.
- Pictures: `RoadNa-after/phase-33-live` (`before-after.jpg`). The messages in them are test data on the copy.
- **Next:** his look at part 4, then part 5 (AI advice).

### Session 2026-12-28 - his test notes, part 5, first half: vehicle photos
Built after his "OK, start part 5" and four card answers (in `.claude/HANDOFF.md`). **One migration, `VehiclePhotos`:** the table `vehicle_photo`. It runs by itself when the site starts, **so he makes a backup first**. Tried on the copy `RoadNa_Job1` forward, back and forward: 5 vehicles and 66 history lines stayed the same. Going back loses the photo rows, the files stay.
- **1 to 4 photos of the vehicle and one of the plate, kept apart.** A new vehicle needs both. An old one says "Photo missing" and works as before. Manager and super admin add, change and remove; the last photo of the vehicle cannot be removed, the plate can only be changed. Each change stands in the history and uses the version check, so the second of two managers is told.
- **Own address `GET /vehicle/photo/{id}`** (`VehiclePhotoService` decides): manager and supervisor of that city, the vehicle's own crew, the super admin. Asked with real sign-ins: signed out goes to sign in, resident, reviewer and another crew get "not found", `/uploads/` never finds these files. Files stand in `vehicles` in the uploads, removed ones in `vehicles/removed`.
- **Same cleaning of files as before:** `PhotoStorage.ReadAsync` is now shared (type, size, place taken out). A refused change leaves no file behind.
- **"Who needs it"** comes from code: crews without a working vehicle in a department that uses this kind.
- **The AI advice is built and SWITCHED OFF** (`AI_READS_VEHICLE_PHOTOS`, default false). It suggests the kind, compares the plate with what was typed and says when the photo is no vehicle. It changes no field, and a vehicle can be saved without it. The model is not told what was typed. Tested in the page with a stand-in for the model, not yet with real photos.
- **His photo test is ready to run:** folder `../RoadNa-photo-test` beside the repo (`HOW-TO.txt`, `repairs.csv`, `vehicles.csv`), tool `.verification/tools/photo-test.py`. It uses the question, picture size and model of the site, runs each pair 3 times, counts a wrong "Looks fixed" apart and refuses photos that were counted already with another question. Tried on my own drawings only: 3 pairs and 3 vehicles, one run each. That says nothing about real photos. It already took a drawn patch truck for a compactor.
- **Check work is NOT built.** Only the question to the model stands ready (`repair_checker.py`, no address, no table, no page). It waits for the test.
- **Tests:** 978 .NET passed, 4 live AI skipped (new: `VehiclePhotoTests`, 9). AI service 269 passed, 2 skipped. Browser on the copy (`part34-photos.mjs`, `part34-look.mjs`, `part34-looks.mjs`, `part34-door.mjs`, `part34-more.mjs`, `doors.mjs`): 360, 390 and 1536 x 734, dark, light and glass.
- **Not checked:** a real phone camera, Firefox, Safari, a screen reader, the advice with real photos.
- **From the web, after his yes:** 6 free photos from Wikimedia Commons, in `../RoadNa-photo-test/web-vehicles` with `SOURCES.txt`. Four are in the vehicle test as W1 to W4 (1 patch truck, 2 bucket trucks, 1 van, no plates). Two are set aside: one shows only a driver in a cab, one is not clearly a patch truck. No photo yet for compactor and drain cleaning truck. **First result (small test, 4 vehicles, 3 runs each): the kind was right 4 of 4.** No plates in it, and no compactor, drain cleaning truck or photo without a vehicle. The first look at a photo took 4 to 8 seconds.
- **Mistake of mine in the test tool, fixed before his photos:** the site always sends the same seed, so 3 runs were one answer three times. Now run 1 is the site and runs 2 and 3 have another seed. With fewer than 12 pairs the tool never says "passed". The seconds of runs 2 and 3 are short because the photo is still in memory; run 1 is the real waiting time.
- **His own photos were not in the folder yet (2026-12-28), so the repair test and the plates have not run.**
- **Found by the Figma session, fixed after his yes:** on Deadlines, "On time, last 6 months", the bars of the earlier months are empty: `css/admin/sla-orders.css` line 111 mixes a colour with `--card`, which is a gradient. Now it uses `--surface`. The copy has no finished jobs in the earlier months, so the check used sample bars put into the page in the browser only (`part34-bars.mjs`): dark, light and glass, 1536, 390 and 360. Pictures: `RoadNa-after/phase-34-deadlines-bars`.
- Pictures: `RoadNa-before/phase-34-ai-advice`, `RoadNa-after/phase-34-vehicle-photos` (`before-after-phone.jpg`, `before-after-desktop.jpg`). The vehicles in them are drawings and test data, removed from the copy afterwards.
- **The vehicle photo pages are approved by him (2026-12-28).** Next: his backup, his photos in the folder, the test, and Check work only if it passes. Part 6 waits for his OK.

### Session 2026-12-28 - three small fixes, and his test notes, part 6 (movement and the compare table)
He approved parts 3 and 4 and the vehicle photos, and asked for three small fixes first. No migration, package, table or new address.
- **Long reasons in messages** (`Services/Notifications/NoteText.cs`): a message stops after a whole word and says where the rest is, for example "... Read all of it on the job page." Used for votes, sent back, escalated, the manager's decision, reopened, taken back, rejected, job messages and volunteer offers. The rest really stands there: Check work, Review and assign and the job page now show the full reason. The manager's whole decision is shown only to the one who asked, that crew's supervisor and managers.
- **Found with it and fixed:** when a job was sent back a second time with a long reason, the automatic escalation got longer than 500 characters and was refused.
- **Behind a tunnel** (`Infrastructure/Tunnel.cs`): the visitor's address and https are taken from the forwarded headers, one step only, and only from this computer (127.x and ::1). The host name is never taken. So the tunnel program must run on this computer. Known and not changed: the antiforgery cookie is not "Secure", as is the default of ASP.NET.
- **Section 13** says again what is really left. The old text is in `.claude/archive`.
- **Movement while scrolling** (`js/scroll-in.js`, one rule in `css/base.css`), on the home page and the resident pages: a heading, card or picture that comes into view moves up 20 px, once, in at most 0.47 s. Words are never faded; a single picture fades in from 40%. What is on the screen at the start does not move. Without the script or with reduced motion nothing waits and nothing moves. The Help page and the staff pages do not have it.
- **Every drawing compared with its page:** `../RoadNa-after/phase-35-compare` (35 sheets, drawing left and page right, and `TABLE.md` with all of it). In short:
  - Missing, and we have the data: numbers on the crew page (02-01), "How the day ended" (03-06), People with photos (02-03), New crew with cards (16-02), six charts (05-01), crew answers by kind of work (04-03), bigger text for crews (04-07), one crew on the Work board (02-05), open jobs by department (01-01), "This crew needs a hand" (02-02), "3 of 5 steps" on Cities (10-01), the map at the chosen area when registering (07-03).
  - Missing, no data: hours and breaks, fuel, tyres and service, minutes and distance to a job, rain, repairs to pay, AI advice for one job, text messages, "Show me" in the chat. "Questions with no answer" is left out because chats are private.
  - Its own job: Shifts (next), Arabic.
  - Found: on the Volunteer page on a computer the teal card is almost empty when a resident has many free times.
- **Tests:** 996 .NET tests passed, 4 live AI skipped (new: `LongReasonTests`, `TunnelTests`), run again at the end. AI service not touched. `doors.mjs`: every main page opens for every role. Movement on the copy (`part35-move.mjs`): home, my home, votes, report, volunteer and my reports, at 360, 390 and 1536, light and dark, signed out and signed in, reduced motion, script blocked: all right. Tunnel on the copy: visitor A was stopped after 20 tries, visitor B was still let in.
- **Not checked:** a real tunnel, a faked header from a real second computer (only in the tests, 4 other addresses ignored), a real phone, Firefox, Safari. Some drawings were compared by headings and code only; `TABLE.md` names them. Check work and the job page were seen without photos, because the copy has no picture files.
- Pictures: `RoadNa-before/phase-35-scroll`, `RoadNa-after/phase-35-scroll` (four moments of the movement), `RoadNa-after/phase-35-compare`.
- **His choice from the table:** the crew page numbers and "How the day ended", the charts "On time by priority" and "What happened to reports", crew answers by kind of work, open jobs by department, and the teal card. Later: People with photos, hours from report to fix, the crew leader's vehicle photos. Not: New crew with cards, one crew on the Work board, a switch for bigger text. His rules stand word for word in `.claude/HANDOFF.md`.
- **Next:** letter a of section 13, after he clears the chat.

### Session 2026-12-28 - letter a: "How the day ended" and the numbers on the crew page
He pushed 10.5 and approved part 6. New address `/admin/day-end` (his choice included it). No migration, package or table.
- **Numbers on the crew page** (`Services/Figures/CrewFigureService.cs`, `Views/Crews/_Figures.cshtml`): three cards. "Where the time goes" (on the way, on site before the work, working), "Jobs finished" in 14 days, and "Beside the city": approved the first time, finished on time, resident rating, each beside the whole city. Every number says its period and its jobs. Fewer than 5 jobs: "Not enough jobs yet", also for the city. A closed crew has no numbers.
- **How the day ended** (`DayEndService.cs`, `DayEndController.cs`, `Views/DayEnd/Index.cshtml`, `css/admin/day-end.css`): the finished jobs of one day on a road, day before and day after, "Biggest save", a resident's words, "First thing tomorrow". Opened by a button on the Dashboard. A supervisor sees "Your crews". A day in the future or a wrong date becomes today.
- **One rule for "on time":** `FigureRepository.Approved` is shared by the Dashboard and both new parts.
- **My choices, for him to check:** the numbers stand on top of the crew page (the drawing has them at the bottom, but the open jobs can be a very long list). The times are the middle job of 30 days, not an average. "Biggest save" is the job that was on time with the least time left. The resident's words are the newest comment of the day, also when it is a bad one; "A resident" when the person hides the name or is from another city. The title says "jobs", not "streets". "Still open" and "First thing tomorrow" show only on today. The page also has one line in the Accounts table "What each role can open".
- **Left out from the drawings:** breaks, depot, the shift line, the plan for each job, the map to the next stop (no data), and "Thank the crews" (his rule).
- **Tests:** 1,011 .NET tests passed, 4 live AI skipped (new: `DayEndTests`, 15). Browser on the copy `RoadNa_Day`: who may open it, every main page for every role, no overlap at 8 widths from 320 to 1536, the road is drawn once and stands still with reduced motion. AI service not touched, its tests not run.
- **Found while looking closely, fixed:** a hairline in the road where the bend starts.
- **Not checked:** a real phone, Firefox, Safari, a screen reader. The jobs in the pictures are samples in the copy; his real numbers will be other ones, and a crew with few finished jobs shows "Not enough jobs yet".
- Pictures: `RoadNa-before/phase-36`, `RoadNa-after/phase-36` (`sheet-1` to `sheet-6`). There is no "before" of the phone in light and glass.
- **Approved by him (2026-12-28).** Next: letter b, the two charts. In Figma, the Dashboard and the crew page are from before letter a, and "How the day ended" is not drawn.

### Session 2026-12-28 - letter b: the two charts
He approved letter a and asked for one small fix first. No migration, package, table or new address.
- **The fix:** the heading on "How the day ended" is "Next deadlines" when one of the three jobs is due later today, else "First thing tomorrow". A late job does not change it (`DayEndPage.NextTitle`, in the test that had this case).
- **On time by priority** (Deadlines, `_OnTimeByPriority.cshtml`): four rows, "89%, 16 of 18 jobs". Under 5 jobs "1 of 4 jobs" without a percent and without a bar; 0 is "No jobs". One read feeds this card and "On time, last 6 months", so both always count the same jobs.
- **What happened to reports** (Archive, `SentMonth.cs`, `SentChart.cs`, `_Sent.cshtml`): the reports sent in one month, in six groups that add up to the total. Arrows change the month; this month says "so far"; empty groups are hidden; a month without reports has one sentence. On a computer it is the flow of drawing 05-01, on a phone rows with bars. Pressing Fixed, Same as another, Turned down or Taken back shows exactly those reports in the list, and in the Excel file.
- **My choices, for him to check:** "In work" also holds accepted reports that still wait for a crew. "In work" and "Waiting for review" cannot be pressed, because the Archive has no open reports. The chart stands above the list, so the list starts lower. "When a job runs late" moved up beside "What we promise", so the two on-time cards stand beside each other. On time by priority has straight bars, not the rings of the drawing: an outer ring is longer for the same percent. The priority is the one the report has now. The chart always counts the whole city, also for a supervisor.
- **Different words:** the chart says "Turned down", "Same as another", "Taken back" (his words), the buttons of the list still say "Rejected", "Merged", "Withdrawn".
- **Tests:** 1,030 .NET tests passed, 4 live AI skipped (new: `ChartTests`, 19). Browser on the copy `RoadNa_Day`: every number in the chart against the list, months, Back, search, keyboard focus, roles, 8 widths from 320 to 1536, reduced motion, every main page for every role. AI service not touched, its tests not run.
- **Found while looking closely, fixed:** the flow drew itself again when the window was made narrow and wide again.
- **Not checked:** a real phone, Firefox, Safari, a screen reader. "Next deadlines" was seen only in the test, because the first three jobs in the copy are all late. The numbers in the pictures are samples in the copy.
- Pictures: `RoadNa-before/phase-37`, `RoadNa-after/phase-37` (`sheet-1` to `sheet-5`).
- **Next:** letter c, after his OK. In Figma, Deadlines and the Archive are from before letter b.

### Session 2026-12-28 - the same words, and the start of letter c
He pushed 10.7 and approved letter b with all my choices. No migration, package, table or new address.
- **The same words for how a report ended:** the chart says "Rejected" and "Withdrawn by the resident"; the Archive list, its cards and details, and the Excel file say "Same as another" in place of "Merged". The addresses (`?outcome=merged`), stages and database are as before. The words stand once, in `Infrastructure/OutcomeText.cs`, and the chart, the list and the file all read them there.
- **Because the word is longer:** on a small phone (up to 480 px) the five buttons stand in two rows, or "Withdrawn" was cut at the side. The Excel column "How it ended" is a little wider.
- **Not changed, he did not name them:** "merged" in the top search, on the live map and in the message after a merge in Review and assign.
- **Tests:** 1,034 .NET tests passed, 4 live AI skipped (4 new cases in `ArchiveExcelTests`). Browser on the copy `RoadNa_Day`: the words in the chart, buttons, cards and details, every number against the list, 9 widths. AI service not touched, its tests not run. Not checked: a real phone, Firefox, Safari, Excel itself (the file is read back by the test).
- Pictures: `RoadNa-after/phase-38`.
- **Letter c:** the list of crew answers for every category waits for his yes, nothing is built. The list stands in `.claude/HANDOFF.md`.

### Session 2026-12-28 - letter c: crew answers, open jobs by department, the teal card
He said yes to the list of crew answers. No migration, package, table or new address.
- **Crew answers:** 4 answers for the category of the report, then 4 general ones; an unknown category shows the general ones only. One list, `Infrastructure/CrewAnswers.cs`. They stay notes that the crew can change.
- **"Temporary fix" in Check work:** a mark on the job in the list, and a yellow note beside the decision. It is read from the crew's notes, only those written since the last check, so an old note does not mark a new repair.
- **Load by department (Dashboard):** each row says the open jobs and "1 of 2 crews out". "Open" is the same rule as Team tasks. A row with open jobs opens Team tasks for that department (`/team/tasks?dept=1`). Reports without a crew are not counted, and the card says how many they are.
- **Teal card (Volunteer):** it keeps its own height, and the other ads stand under it, beside the form (from 1024 px). First only for 2 or more free times; one free time still left it half empty, so now always.
- **Text at 200% on the crew pages:** no switch, as he said. Names, bottom bar, steps, buttons, photo tiles, job cards, people and the email table were cut or on top of each other, and are fixed. In the bottom bar "My tasks" becomes "tasks" when there is no room. The job number goes over two lines in the job header on phones up to 360 px, or the AI button covers it. At normal text size the pages look as before.
- **Tests:** 1,040 .NET tests passed, 4 live AI skipped (new: `CrewAnswerTests`). Browser on the copy `RoadNa_Day`: answers pressed, changed and saved; a job sent to check and its mark in three looks; every department number against its list, with pages; the volunteer page; the Dashboard, Team tasks and Archive at 8 widths from 320 to 1536; 9 crew pages at 200% and at 100%; every main page for every role. AI service not touched, its tests not run.
- **Not checked:** a real phone (the text size was tested in the browser only), Firefox, Safari, a screen reader. Only Roads has crews in the copy, so a second department with jobs was seen only in the test.
- Pictures: `RoadNa-before/phase-38`, `RoadNa-after/phase-38` (`sheet-1` to `sheet-4`).
- **Next:** letter d, Shifts, after his OK. First the times and the migration are shown to him.

### Session 2026-12-28 - letter d: Shifts, the week plan
He approved letter c (10.8) and said yes to the proposal. One migration (`ShiftPlan`, only on `team_shift`), three addresses under `/admin/shifts`, no package and no new table.
- **Page:** Crews and vehicles, Shifts. One row for a crew, seven days from Sunday to Saturday, Jordan time, arrows for other weeks (8 weeks ahead, 2 years back). A day is Day 7 am to 3 pm, Evening 3 to 11 pm, On call or Off. The times stand only in `Services/Work/ShiftTimes.cs`, and each row saves its own.
- **"Not planned" and "Off":** not planned is no row (an empty box with a dashed line); Off is a row (a filled box). "Clear this day" goes back to not planned.
- **Two managers:** the page sends what the person saw. If the day is different now, nothing is saved, and the box says who changed it and to what. The city's crew lock and a unique index stand behind it.
- **Copy last week:** fills only days that are not planned yet, skips past days, and uses the times of now.
- **Who:** manager and super admin change it; a supervisor reads their own crews; past days are only read. A closed crew stays only in old weeks where it had a plan. It never stops a crew from being sent.
- **Phones:** one day at a time, with seven buttons for the days.
- **Found and fixed in the browser:** the crew name was squeezed to a few letters a line on phones; the words touched the edge of the boxes at 1024 px; clearing two days one after the other lost the second press, because the shared script holds a pressed button for a moment.
- **The old row:** `team_shift` was not empty as we thought. Both copies of his data had one row (Roads Crew 4, 23 December, 7 am to 3 pm Jordan time); nothing in today's code writes it, and where it came from is not known. He chose "Keep it as Day". The migration keeps every old row with exactly the times of the day shift as a Day plan; who made it and when stay empty, so `changed_by_id` and `changed_at` may be empty. Any other old row, or two for a crew and a day, still stops the migration, and nothing is changed.
- **Tests:** 1,060 .NET tests passed, 4 live AI skipped (new: `ShiftTests`, 19, one of them runs the migration back and forth with old rows). The migration ran on both copies of his data, `RoadNa_Day` and `RoadNa_Job1`. Browser on `RoadNa_Day` with two crews: the old row, planned, cleared, copied, two people at once, roles, keyboard, 11 widths from 320 to 1536, contrast in three looks, every main page for every role. More and longer crew names were only drawn into the page to check the layout.
- **Not checked:** his own `RoadNa` was not opened. A real phone, Firefox, Safari, a screen reader. AI service not touched, its tests not run.
- Pictures: `RoadNa-after/phase-39` (three looks, on an empty test database) and `your-data` in it (on `RoadNa_Day`). There is no "before", the page is new.
- **Next:** his look. He makes a backup of `RoadNa` before he starts this version: the migration runs by itself. Then letter e.

### Session 2026-12-28 - AI plan part 1: the home page sky and street
- **His wish:** no big empty space after the hero. The numbers stand in a sky with clouds, and the lost messages and the people belong to one picture, with the ground under it.
- **What it is:** one picture from the end of the film to "What is broken?". The numbers and the heading stand in the sky. Phone call, WhatsApp group and Facebook post hang above a Jordanian town, and their tangled line comes down, turns amber and becomes the line of the road. The four people stand on the pavement. By night the town has lit windows and street lamps.
- **Pictures:** photos of our own 3D town pieces (`js/cityworld`), in `wwwroot/images/public/land`. A computer loads about 135 KB for one look, a phone about 100 KB. The big one meets at its edges, so any width is filled. No package, table, migration or address.
- **Phones:** the town stands on the horizon and the road comes out from behind the hedge and goes down, with the people beside it.
- **Movement:** the clouds slide in, the messages drop and the line draws itself, once. With reduced motion everything stands still from the start.
- **Fixed on the way:** clouds never stand behind the big words; "2.2 days" no longer breaks into two lines at 1000 px.
- **Tests:** 1,060 .NET tests passed, 4 live AI skipped in that run. Browser on `RoadNa_Job1`: widths 320, 390, 700, 768, 1000, 1180, 1200, 1440 and 1920, by day or by night, reduced motion, and no numbers at all; no script errors, no lost files, no sideways scroll, text contrast at least 4.5.
- **AI, asked by him:** the 4 live AI tests were run against my own copy of the AI service on port 8001 with the local model, and all 4 passed (report check, daily cards, staff chat, wrong key).
- **Not checked:** a real phone, Firefox, Safari, a screen reader.
- Pictures: `RoadNa-before/phase-40-home-sky` (with the old code) and `RoadNa-after/phase-40-home-sky`.
- **Next:** his look, then part 2, the report card.

### Session 2026-12-29 - AI plan part 2: the reviewer's AI card, and the old name in the bar
- **What it is:** on Review and assign every open report has a RoadNa AI card. After a resident sends a report with photos, the local model looks at each photo alone (first 3), without the words. Then it compares what it saw with the report. Code, not the model, decides the advice (Looks right, Check the kind of work, Look closer, Ask for another photo), the urgency and the confidence.
- **The person decides:** "Use this" only fills in the form. A suggestion shows only when the photos fit the words. New photos or new words make a new card. Old reports get "Ask RoadNa AI". When the AI does not answer the card says so, it is asked again by itself (after 1, 2, 3 and up to 10 minutes), and the reviewer can press "Try now" (added after his first try, when his AI service was not running yet).
- **Migration `AiCards`:** one new table, `ai_card`, also meant for parts 3 and 4. It runs by itself when the site starts.
- **Addresses:** `GET /admin/review-assign/ai-card/{id}` (reviewer; supervisor, manager and super admin only read), `POST /admin/review-assign/ai-again/{id}` (reviewer). AI service: `POST /check-report`.
- **NVIDIA:** a second try when the local model fails, behind `AI_SERVICE_PHOTO_FALLBACK`, off. Never tried live.
- **Help page:** one sentence says that RoadNa AI looks at report photos.
- **The old name in the bar (his find):** the bar reads the name from the sign-in cookie, and saving the profile did not renew it, so the old name and the old initials stayed for up to a minute and on the open page. Now a new name renews the sign-in and the page draws itself again: staff, crews and residents.
- **Email:** he filled in the Gmail settings himself. A code asked for before the site was restarted is not sent.
- **Tests:** 1,077 .NET tests passed, 4 live AI skipped; Python 304 passed, 2 skipped. Seven cases with the real model, four reports sent the whole way (cards after 4 to 16 seconds), AI off and on again, every role at both addresses, 390, 1024 and 1536 px in three looks, reduced motion.
- **Not checked:** real photos of real problems (only our own 3D pictures), NVIDIA, a real phone, Firefox, Safari, a screen reader.
- Pictures: `RoadNa-after/phase-41-report-card`. Old code of the page: `RoadNa-before/phase-41-report-card/code`; there are no "before" pictures.
- **Approved by him** 2026-12-29. Next: part 3, the crew cards, plan first.

### Session 2026-12-29 - "Refresh" on the daily AI cards
- **His wish:** refresh the daily AI cards by hand, "like two times only during the day".
- **What it is:** a "Refresh" button at the foot of the card on all six pages, for the manager and the super admin. One press writes a new analysis for the whole city in the background (34 seconds in the test), and the page shows it by itself. Two presses for each city from one 6:00 am to the next. When the AI does not answer, the old text stays and the press does not count.
- **No table:** the count comes from the analyses already saved since 6:00 am (`BriefingService.GetAgainAsync`). Who waits is only in memory (`BriefingRefresh`).
- **Address:** `POST /admin/dashboard/refresh-ai`, and the same address with GET only to see how it goes.
- **Also:** the black box inside the question field of the RoadNa AI page is gone (`ai-chat.css`).
- **Tests:** 1,082 .NET tests passed, 4 live AI skipped. Browser on `RoadNa_Job1` with the real model: both presses, AI off, no third one, six pages in three looks (1440, 1024, 390), every role.
- **Not checked:** the super admin's button in the browser (only in a test), a real phone, Firefox, Safari, a screen reader.
- Pictures: `RoadNa-after/phase-42-refresh`. Old code: `RoadNa-before/phase-42-refresh/code`.
- **Next:** his look, and his answer about live answers in the chat (tool calling).

### Session 2026-12-29 - About us and Contact us
- **What it is:** two new public pages from the drawings in `../RoadNa-about-contact`, and one road footer (`Views/Shared/_PublicFooter.cshtml`) on home, help, about and contact, with the new column "RoadNa". The full-screen map has no footer. Shared look: `css/public/public-parts.css`.
- **Addresses:** `GET /public/about`, `GET /public/contact`, `POST /public/contact`. No table, no package, no migration.
- **About us:** the sentence under "Today" counts the open and the prepared cities in the database. First line of code: October 2026 (the first commit is from 2026-10-14; the drawing said November).
- **Contact us:** `Services/Contact`. The letter goes by email to `CONTACT_EMAIL_TO` (new line in `.env`), our own address is the sender, the visitor is only in Reply-To. "Received" shows only after the mail server took the letter; if not, the text stays and the page says so. A report number is passed on as "not checked", and the answer is always the same. Limits: 5 letters an hour for each visitor, 100 a day for the site, 30 tries in 10 minutes; they are in memory, so a restart clears them. The log says only that a letter could not be sent and the kind of error.
- **Also:** "Your question is not here? Write to us" in the FAQ of the home page and on the help page; the help page says what happens to a letter.
- **Empty until he sends them** (values at the top of `About.cshtml` and `Contact.cshtml`, hidden while empty): his story, his photo, the link to the code, the public email address.
- **Tests:** 1,110 .NET tests passed, 4 live AI skipped. Browser on `RoadNa_Job1`: home, help, about and contact by day or by night from 320 to 1920 px, contrast, no sideways scroll, reduced motion, every state of the form, resident, leader and manager signed in, a mail server that does not answer.
- **Not checked:** a letter that is really sent and arrives (tests never send real email; "Received" was seen with an answer made up in the browser), a real phone, Firefox, Safari, a screen reader.
- Pictures: `RoadNa-after/phase-43-about-contact`. Old code: `RoadNa-before/phase-43-about-contact/code`.
- **Next:** his look, his four answers, then the volunteer linked to a report.

### Session 2026-12-29 - The home page: the film ends in the sky, the last part stands on the street
- **Approved by him:** 11.2 (About us, Contact us, the FAQ, the road footer, the AI card and Refresh).
- **The film:** its bottom fades into the colour of the sky, one row of clouds covers the edge, and on a computer the controls stand on their own dark plate. On phones and upright tablets the buttons stand 42 px higher, 28 px on the tablets.
- **The last part** ("What is broken on your street?"): the teal box is gone. It stands on the same street picture, by day and by night, and its road goes on into the footer. The truck drives in once, now from outside the screen at every width.
- **How:** the old rules in `css/public/landing.css` were changed in place (from 9 `!important` to 4). The old cloud 1 is out of `Landing.cshtml`, because the row stands there. No new picture, package, table or address.
- **Beyond his CSS:** on phones the fade is there too; at 320 px the group is a little smaller, so nobody is cut off; the place buttons of the last scene ("Votes", "Public map") never go below the plate, and are left out in a window that is both low and narrow (at most 1180 x 640); the labels in the film keep a little more distance from the controls (`js/public/story.js`).
- **The drawing** `home-edges-missing.png` was not on the computer. Used: his CSS and `18-01-now-and-new.png` to `18-03-phone-dark.png`.
- **Tests:** 1,110 .NET tests passed, 4 live AI skipped. Browser on `RoadNa_Job1`: 320, 390, 820, 1100, 1536 and 2560 px by day and by night, all five scenes, low and wide windows, and reduced motion: no sideways scroll, no cloud over a button or a word, no script errors.
- **Not checked:** a real phone, Firefox, Safari.
- Pictures: `RoadNa-before/phase-44-home-edges` (with the old code) and `RoadNa-after/phase-44-home-edges` (`before-after-computer.jpg`, `before-after-phone.jpg`).
- **Approved by him** 2026-12-29. Next: the volunteer linked to a report, after his yes to the plan.

### Session 2026-12-29 - Live answers in the staff chat, and the labels of the City view
- **His wish:** "how many reports now late?" must get a real answer, for the main roles, depending on the role. His yes: "Yes, build it".
- **How it works:** the website offers the lists of the person's role; the local model only names one; the website reads it with the account's own role and city; the model writes the sentence; the website checks it; the answer names its source ("Live records: late jobs, 29 December, 12:08 pm") and one press opens the list. It only reads. No new table, address or package.
- **Lists:** reviewer: today in numbers, to review, waiting for a crew, crews now, one report. Supervisor: today, late, close to the deadline, work to check, crews now, shifts, one report (only the crews they check; for the others only a number). Manager and super admin (the chosen city): all of that, and decisions, budget, votes, volunteers, trends. Leader and member: own crew's jobs and shifts. Residents: AI part 6.
- **Where:** `Services/LiveRecords` (`LiveLists.cs` who may ask what, `LiveRecordService.cs` what stands in a list, `LiveNumbers.cs` the check), `ChatService.AnswerLiveAsync`, `AIService/app/services/live_chat.py`, `js/ai-chat.js` (starter questions for each role).
- **The check:** every number and report number must stand in the list; "none" or "one" is refused when there are more; at most five rows, and never without the full count. If it fails, the person gets the list itself.
- **What the real model got wrong first, and is right now:** the oldest report (the list now says it in words), "one item waits" when there were four, ten rows without saying 48, a follow-up "which crews?", a job due today called late, "not in your documents" when the model was busy.
- **It cannot see** a right number beside the wrong thing. That is why the list is one press away.
- **City labels:** they jumped because two parts of the code kept their own move in the same field (`it.dy`), so a label was moved twice, back and forth, every frame. Now each has its own (`it.lift`). Then two more faults could be seen and were fixed: labels over each other, and labels pushed behind the top bars. A name without room folds to its round icon; pointing at it shows the name.
- **Tests:** 1,148 .NET tests passed, 4 live AI skipped; 328 Python passed, 2 skipped. 35 real questions in English and Arabic as five roles with qwen3.5:9B: all right (`part45-ask.mjs`). Chat in the browser in three looks and on a phone (`part45-look.mjs`). Labels: before, up to 9 jumped in 9 of 10 states; now none (`part45-labels.mjs`).
- **Not checked:** the super admin with the real model (only in the tests), the NVIDIA provider, a real phone, Firefox, Safari, a screen reader. With several questions in the same second an answer takes 10 to 20 seconds; alone 2 to 8.
- Pictures: `RoadNa-after/phase-45-live-answers`, `RoadNa-before` and `RoadNa-after/phase-45-city-labels`. Old code: `RoadNa-before/phase-45-*/code`.

### Session 2026-12-29 - "Good questions" on the home page: a person answers
- **Approved by him:** 11.3. His choice: idea A, from his drawing `19-01` to `19-04`, `19-good-questions.html` and `.css` (they lie in `Master Piece` itself, not in a folder `RoadNa-good-questions`).
- **From 1000 px:** the six questions on the left, one teal stage on the right; the open answer stands in a speech bubble and a person of ours says it. **Below 1000 px:** the list as before, without the people. The words did not change.
- **How:** still `<details name="faq">`, so one is open and no script is needed. The old `.faq` rules in `css/public/landing.css` were changed in place, so his extra name `faq--ask` was not needed. In `js/scroll-in.js` the whole `.faq__list` comes in as one piece: the answer is placed from the list.
- **Small differences from his CSS:** colours come from the tokens (the light circle is mixed from `--hero` and `--teal-soft`, a little bluer than his); the sizes for 1000 to 1240 px are values at the top of the section, not a second set of rules.
- **With the mouse** the open question cannot be closed, only another one opened (his design). With the keyboard it can, and the stage says "Choose a question."
- **Checked** (`part46-check.mjs`): 320, 390, 820, 1000, 1240, 1536 and 2560 px by day and by night, all six answers; Tab, Enter and Space; reduced motion; scrolling down with motion on, frame by frame: the answer never left the stage. The film and the last part of the home page still pass (`part44-check.mjs`).
- **Not checked:** a real phone, Firefox, Safari, a screen reader.
- Pictures: `RoadNa-before` and `RoadNa-after/phase-46-good-questions` (`compare-computer.jpg`, `compare-phone.jpg`, `all-answers.jpg`). Old code: `RoadNa-before/phase-46-good-questions/code`.
- **Next:** his look. Then the volunteer linked to a report, after his yes to the plan.

### Session 2026-12-29 - The chat keeps earlier answers here, and the six emails have the new look
- **Approved by him:** 11.5 (live answers in the chat, the City labels, "Good questions").
- **Privacy fix (`AIService/app/services/chat.py`):** to understand a follow-up, the last answers were sent to the main model. With `AI_SERVICE_PROVIDER` on nvidia or anthropic, live records (budget, late jobs) left this computer. Now only the local model rewrites the question, and when it is off the plain question is used. One step more than he asked: the rewritten question can repeat a number from an answer, so an online model does not get it either. It gets only what the person wrote. The new test has two models and fails on the old code.
- **Emails, new look:** sign up code, already have an account, reset password, staff messages. **Two new ones:** "Your RoadNa account is ready" for new staff (from the accounts page and from the setup of a city, also "Send link again" for somebody who has not signed in yet), and "Your RoadNa password was changed" after a reset and after a change in the profile (staff, crews, residents). If that email cannot be sent, the new password still counts.
- **His choice:** the first link of new staff works 3 days, one time. The reset link stays 30 minutes. Both stand in `Services/Auth/LinkTimes.cs`. The first link stops when a password is chosen or the account is turned off.
- **How:** one layout (`Services/Email/Layout/layout.html`), one small text for each email (`Emails.cs`), HTML and plain text made from the same words (`EmailPage.cs`), logo and person inside the email. Every value is encoded. No new package, table or address. The Contact us letter stays plain text.
- **Changed on the way:** with real email on, an email to a .test address was written into the log with its link; now only its subject. A very long work address no longer makes the email wider than a phone. Staff messages say the full name, as in the drawing.
- **To know:** a new person who chooses the first password also gets "Your password was changed". It is on purpose: the first link lives 3 days, and this tells them if somebody else used it.
- **Tests:** 1,183 .NET tests passed, 4 live AI skipped; 330 Python passed, 2 skipped. A reset link of 29 minutes works and one of 31 minutes does not; a first link works just before 3 days and not after. The whole path on the test site with email off: account, first link, used link refused, sign in, change in the profile. The words are the same as in his six text files (only "3 days" in email 4). Pictures by day and by night at 600, 390 and 320 px.
- **Not checked:** a real email in Gmail, Outlook, Apple Mail or on a phone (no real email is ever sent from a test). Outlook on Windows shows square corners.
- Pictures: `RoadNa-after/phase-47-emails` (`all-six-day.jpg`, `all-six-night.jpg`, `all-six-phone-320.jpg`, `all-six-phone-390.jpg`). Old code: `RoadNa-before/phase-47-emails/code`.

### Plan 2026-12-29 - Ask one volunteer for one report (only the plan, no code)
- **His wish:** the manager links a volunteer to one report, so the crew gets help.
- **There already:** an ad or an offer can be for a report, and the crew sees the accepted names on the job page. Missing: asking one person straight.
- **1. The manager asks.** On Volunteers, beside each available volunteer, a button "Ask for a report" next to "Invite". A small box: which report (the search we have, only open reports of this city), what help, and when (a day, from, to).
- **2. The volunteer answers.** The bell tells them. On their Volunteer page a card "The city asks for your help": the report's title and area, what and when, and "Yes, I will help" or "No, not this time". A no needs no reason. They never see the name of the person who reported, a crew name, or when the repair will be done.
- **3. After a yes** the crew sees the name and the help on the job page, by the list that is there now. After a no or no answer the crew sees nothing. The manager gets the answer in the bell, and records the hours as today.
- **Rules:** only the city's manager (and the super admin, as with "Invite"); only a volunteer who signed the rules and is available; one question for each person and report; after a no they are not asked again for that report; when the report is finished or the time is over, the question closes by itself.
- **Database:** one small migration: the word `asked` in the check of `volunteer_offer.status`. No new table or column: `what`, `report_id` and the free times are there.
- **Addresses:** `POST /admin/volunteers/ask-for-report`, `POST /resident/volunteer/answer-ask`.
- **He decides:** (1) only volunteers of the own city first (recommended), or also of other cities; (2) only work first (recommended), or also things to lend; (3) the manager can take a question back while there is no answer (recommended, one more address: `POST /admin/volunteers/take-back-ask`); (4) only the bell (recommended), or also an email.
- **Tests:** who may ask, twice the same question, yes and no, a finished report, another city, two answers at the same time, and what the crew and the resident see.

### Session 2026-12-29 - Ask one volunteer for one report (phase 48)
- **His yes:** the plan above, with the four recommended choices: only volunteers of the same city, only work, the manager can take a question back before the answer, only the bell.
- **Built:** on Volunteers a button "Ask for a report" and a box (which report, what help, when). On the volunteer's page the card "The city asks for your help" with yes or no. After a yes the crew sees the name on its job page (`/team/task/{id}`).
- **Migration `VolunteerAsk`:** the word `asked` in the check of `volunteer_offer.status`. No new table or column. It runs by itself when the site starts: first a backup of `RoadNa`.
- **Addresses:** `POST /admin/volunteers/ask-for-report`, `/admin/volunteers/take-back-ask`, `/resident/volunteer/answer-ask`.
- **To know:** a volunteer cannot take back a yes. "Late" is worked out, not saved.
- **Checked:** `VolunteerAskTests.cs`, and the whole path in the browser (`part48-ask.mjs`). Looked at in dark (manager) and light (resident), at 390 and 1440 px only.
- Pictures: `RoadNa-after/phase-48-volunteer-for-a-report`.

### Session 2026-12-29 - Budget and costs: the next step first, and the missing departments (phase 49)
- **The bug:** the list of departments started from the budgets (`vw_department_money`), so a department without a budget was lost, and its costs too. Now `FigureRepository.ListMoneyAsync` starts from the departments. The view is not changed, no migration.
- **One rule everywhere** (page, chart, repairs, City view, AI card, live answers, Excel): budget empty = "No budget yet", 0 = a real budget of 0. "Spent" counts all departments, "Left" only those with a budget, and one line says what the others spent.
- **The next step** (`Services/Finance/BudgetPlanService.cs`, the lines in `BudgetRules.cs`, no AI): a budget is missing, a department is over (move money, or change its budget when nobody has enough), spends too fast (more than 10 points ahead, the same as the AI card), December and next year is empty, all is well. A finished year and a planned next year have their own words.
- **Two windows:** "Set the budgets" (all or none, `POST /admin/finance/set-budgets`, the only new address) and "Move money" (both departments before and after, "Only what is missing").
- **Changed on the way:** a year of money is now the year in Jordan everywhere (it was UTC, three hours late). The amount in "Set the budgets" is the budget as the page shows it, with the moved money in it; before, moved money was counted twice. An emptied budget is refused: write an amount, or 0. The old address `set-budget` still works, but no page uses it.
- **Removed:** "Each department against its budget", "Left for the rest of the year", the old two windows. Old code: `RoadNa-before/phase-49-budget/code`.
- **Found by the browser check and fixed:** "12,5" in an empty field was left out in silence while the others were saved; at 320 px the name and the amounts lay on each other in "Move money".
- **Tests:** 1,219 .NET tests passed, 4 live AI skipped (`BudgetPlanTests.cs` is new). The AI service was not changed, its tests were not run again. In the browser on the copy: the whole path with a mouse (`part49-flow.mjs`, 31 checks), only the keyboard and the City view (`part49-keys.mjs`, 16 checks), 320, 390, 768, 1000, 1230 and 1536 px in three looks with both windows, also with amounts of 98 million (`part49-sizes.mjs`). `part49-state.mjs missing|over|tight|big|back` sets the copy.
- **Not checked:** "Spends too fast" on a real page (at the end of December nobody can be 10 points ahead; the rule is tested, its colour was tried by hand), the new AI card with the real model, a real phone, Firefox, Safari, a screen reader.
- **To know:** the text on the AI card is written in the morning, so it can be older than the next step above it. "Refresh" writes it again.
- Pictures: `RoadNa-before/phase-49-budget`, `RoadNa-after/phase-49-budget` (`before-after-light-1440.jpg`, 01 to 12).

### Session 2026-12-29 - The chat chooses better between records and documents (phase 50)
- **His picture:** "Which jobs are close to the deadline?" got "not in your documents", and "What waits for my decision?" got a wrong answer from the documents. **The cause:** his AI service on 8000 was started at 09:26, before the live answers were written. It did not know the lists the website sent, and ignored them without a word. It must be started again.
- **So it cannot happen in silence again:** the AI service says `looksAtLists` in every chat answer. When it is missing, the website shows "The AI service is still an older version and must be started again", in English or Arabic, and never an answer from the documents.
- **A second fault, in the new code:** "Who works today?" after "Who approves finished work?" went to the documents, because the model wrote it as the question before. Now code decides what a follow-up is (`needs_the_chat` in `live_chat.py`); a clear question is chosen, and searched, without the chat before it.
- **A second look:** when the documents have no answer, the lists are tried before "not found". The documents are told that they never know what is true at this moment.
- **Volunteers:** the list had one number for applications and offers (37), and the answer called all of them offers. Now each has its own line (1 and 36).
- **Tests:** 1,222 .NET passed, 4 live AI skipped; Python 345 passed, 2 skipped. Real model: `part50-choose.py` 107 of 109 right (17 of 18 on questions never used to make the rules), `part45-ask.mjs` all 29 questions of five roles, `part50-chat.mjs` his chat, `part50-look.mjs` pictures.
- **Still wrong in the check:** "Which reports have nobody working on them?" gives the reports to review, not those that wait for a crew. "Can I see the reports of another city?" is not sent to the documents first, but they are searched anyway.
- **Not checked:** numbers in answers from the documents ("4 hours") are not compared with the document by code. Only live numbers are.
- No migration, no new address. Pictures: `RoadNa-after/phase-50-chat`.

### Plan 2026-12-29 - The hidden helper (only the plan, no code, nothing downloaded)
- **His wish:** he says its name, a character flies in, talks with him and flies away. No chat box, no text. It replaces his earlier idea of a talking helper on top of the chat. First a test page OUTSIDE the project, in `../RoadNa-helper-test`, only after his yes.
- **His rules:** off by default; a small light while the microphone is on; one click stops it; a key opens it too; captions can be turned on; the same role rules as the chat; it answers and opens pages and never changes anything; a number is spoken only after the website checked it.
- **Test 1, the name and the character, no AI.** 30 tries, and one hour of normal talk; leaves after "thank you" or 10 quiet seconds.
  - openWakeWord (his idea): code Apache 2.0, but its training data (`openwakeword_features`, 17.5 GB) is CC BY-NC-SA 4.0, not for commercial use. 
  - LiveKit WakeWord 2 (my advice): code, encoders and models Apache 2.0; `@livekit/wakeword` 0.1 MB, model 7 MB, `onnxruntime-web` (MIT) about 15 MB in the page. Its own test: 89% heard at 0.5 wrong wake-ups an hour, openWakeWord 46% (the maker's numbers). Training needs a graphics card or Google Colab, 4 GB of sounds, and a free LiveKit account that he makes himself: only the words of the name go out, never his voice. One name costs about $1.60 of the free $2.50.
  - Its training sounds are LibriSpeech, MUSAN and DNS noise. The project does not state their licences: read them before training.
- **Test 2, talking, only after his yes, behind one switch.** (a) here: faster-whisper (MIT, base.en 145 MB or small.en 484 MB), our qwen3.5:9B, Kokoro (Apache 2.0, 92 to 326 MB). `kokoro-onnx` brings `phonemizer` and espeak-ng (GPL 3): use `misaki` (Apache 2.0) with our own small list of names. (b) one online voice model, only a demo city with invented data: it speaks by itself, so "a number only after the website checked it" cannot be promised there.
- **This computer:** RTX 3070 with 8 GB, 385 MB free while the model is loaded, so hearing and speaking run on the processor (8 cores, 34 GB of memory free). Their speed is not measured.
- **The biggest risk:** every page of RoadNa is a full page load, so the microphone and the character start again on every page. Test 1 must have two pages, to see it.
- **His answers (question card, 2026-12-29):** LiveKit WakeWord 2; "Hey RoadNa" first; a small bird with an orange road worker's vest: his own drawing, `22-characters.js`, `22-helper-demo.html`, `22-moods.png` in `Master Piece` itself (3D with three.js; it flies in, says hello, listens, thinks, talks, points); training on this computer. Before the training he makes the free LiveKit account himself. He has not said yes to building Test 1 yet.

### Session 2026-12-29 - Live answers with a card (phase 51, job 1)
- **His words:** phases 47 to 50 are approved and pushed as 11.7. His design is `23-ai-answers.*` in `Master Piece` itself.
- **What it does:** a live answer is one or two short sentences, one card, and one quiet line ("Live records, 2:48 pm" and a copy icon). Three shapes: rows, money, tiles. Volunteers and trends fit none and keep clean text. 5 rows, then "Show more"; over 10 it says "10 of 48 are shown here" and links to the page.
- **Where:** `Services/LiveRecords`: `LiveCard.cs` (the shapes), `LivePick.cs` (which rows the question is about), `LiveWords.cs` (English and Arabic), `LivePages.cs` (the page of each list for each role), `LiveRecordService.cs` (text and card from the same rows). The view is `cardOf` in `ai-chat.js`.
- **Migration `AiChatCard`:** one nullable column `card` on `ai_chat_source`, nothing else. He approved it. Old answers without it work as before.
- **Which rows, by fixed rules, not by the model:** every word of the question must be known (priority, area, crew, department, step, late, a day...). One unknown word, or a question that goes on from a part: no card, only the sentence and the quiet line.
- **When it is shown:** the same check as the source (person, city, role). The page of a row is worked out then, so an old chat opens the report where it is now.
- **New checks on the sentence, each found with the real model:** the right language; "left" must stand with the number of the card (it wrote the whole budget, 55,000, as what is left); "all 27" is refused when it is 27 of 28; a crew never reads "in the city"; "today" needs both its numbers; Arabic "two days" in one word is a number; a sentence that began with a report number is not shown without it. When a check fails, the first sentence of the records stands there.
- **The model gets less:** for money and today only the sentences it needs, not every number.
- **"Which reports have nobody working on them?"** now gives those that wait for a crew (the descriptions of two lists in `LiveLists.cs`).
- **Changed on the way:** a long answer stands with its question at the top, so the first sentence is always seen; before, the chat went to the very bottom.
- **Where the design did not fit the code:** crews have no page for one report, their rows open the task; crews have no shift page, and a reviewer cannot open Crews, so no link there; a reviewer's "today" opens Work board, because Dashboard is not theirs. "Which crews are free?" shows only the free ones (his picture shows busy ones too, his words say only the asked rows). Crew and shift rows open nothing. A department without a budget has no bar.
- **Tests:** 1,253 .NET passed, 4 live AI skipped (`LiveCardTests.cs` is new); Python 349 passed, 2 skipped. Real model: `part50-choose.py all` 108 of 109 (was 107), `part51-ask.mjs` for six roles. Browser on the copy: `part51-look.mjs` 23 views (window and page, three looks, 1536 x 734 and 375, English and Arabic, 0, 1, 4, 5 and more than 10 rows, a department over), `part51-keys.mjs` 21 checks (keyboard, copy, source, Back, reduced motion, 35 links of five roles, a title with code in it).
- **Not checked:** "No cost is written down for 2026 yet" only in a test, not in the browser; not every look in every size; a real phone, Firefox, Safari, a screen reader. The buttons of the chat ("Ask in English or Arabic", the next questions) stay English in an Arabic chat, as before. "48 عمل" is not perfect Arabic grammar: the model writes it.
- **Still wrong:** "Can I see the reports of another city?" says "no live list" in the first step, and is then searched in the documents.
- Pictures: `RoadNa-after/phase-51-ai-answers` (three sheets), before: `RoadNa-before/phase-51-ai-answers` (the old look, from phase 50).

### Session 2026-12-29 - The hidden helper, step 1a: the bird, in a test folder only

- He approved job 1 (phase 51, in 11.8) and asked for step 1a: "the bird, only in ../RoadNa-helper-test. No microphone, no account, no training, no change in the project except the notes in section 16."
- **Built:** `../RoadNa-helper-test`: two pages with links and invented numbers, his own bird (`22-characters.js`, not changed), the three.js of the project (r180), nothing downloaded. Open it with `start.cmd` (http://localhost:5290). Alt + B calls it (also on an Arabic keyboard), "Thank you" is a button, two buttons on each page make it point at a card.
- **The other page:** when the page closes, the bird's last picture, its place and its movement are kept in `sessionStorage`. A small script at the top of the next page puts the picture back before the page is shown; the 3D bird starts behind it and takes over. RoadNa's page fade runs as before, and the bird does not fade.
- **Gone: 0 ms.** Filmed 21 page changes: it is on every picture, in the same place. It stands still for about 0.1 second (77 to 156 ms); with a processor made 4 times slower 0.3 to 0.5 second. Control without the saved picture: gone 103 to 145 ms, so the film does show a gap.
- **Pictures, processor, memory** (his computer, RTX 3070, 165 Hz, Edge, window 1536 x 734): hidden 0 pictures, about 0.5% of one core, at most 7 MB more than the page without it; here 24 a second, 11% of one core (0.7% of the processor), about 40 to 50 MB more; flying without a stop 55 a second, 29% of one core (1.8%), about 50 to 75 MB more, graphics card 1%, no step of the screen over 13 ms. 12 seconds after "thank you" about 25 MB is still held.
- **Hidden** = no 3D file is loaded, no canvas, no timer of the bird. The 3D part (about 740 KB, not packed) is loaded at the first call and closed when it leaves.
- **Words:** 64 cases (8 cards, 8 window sizes from 320 to 1920), counted in the bird's real pixels: 0 of the words of its card. After a page change it stands in the same place first; if it hides words there, it glides aside after 1.5 seconds.
- **Reduced motion:** no flight, it stands there at once, a still picture, 4 pictures drawn in all.
- **Found and fixed on the way:** a page change while it flew in left it stuck outside the window; the browser skipped the page fade in 11 of 28 page changes until the early script read the style once (28 of 28 after; RoadNa's own pages: 16 of 16, nothing to fix there).
- **For later, in RoadNa:** the test page has an import map in the page, and RoadNa allows no script in a view: two import lines of `22-characters.js` must name the path instead. Alt + B is free. The chat button stands bottom right, where the bird likes to stand.
- **Not checked:** the bird on a real RoadNa page; a real phone, Firefox, Safari, a screen reader; a real weak computer (without a graphics card, on his strong processor: 24 pictures here, 27 flying, still for 0.45 second). When the page is scrolled while it stands in its corner, words can pass behind it (clicks go through it).
- Checks, in `RoadNa-helper-test/check` (Node): `behave.mjs` 34 ok, `words.mjs`, `gap.mjs` with `gap.py`, `cost.mjs`, `memory.mjs`, `weak.mjs`. Pictures: `RoadNa-helper-test/pictures`. No test of the project was run: nothing in it changed but the notes.
- **On hold (2026-12-29, his words: "let's hold the whole bird thing"):** no step 1b, no voice, nothing in the project. `../RoadNa-helper-test` stays as it is.

### Session 2026-12-29 - AI plan part 3, the crew cards: the plan, no code yet

- **His wish:** "Crew cards for leader and member: what to do, which report first, the best order, with reasons."
- **Found:** the crew's list (`TaskBoardService.GetTasksAsync`, `TaskList.Focus` and `After`) is: the job they are on, an emergency, a job sent back, then the order in which the reviewer gave the jobs (`queue_position`). The deadline plays no part, so a job with one hour left can stand last.
- **Who decides what:** the website works out the order and the reasons by fixed rules, so they are always right, always up to date, and there without the AI. The model writes only one line for each job, from the words of the report, the supervisor's reason when it was sent back, and what the report card saw in the photos (`ai_card.shows`). As in part 2: the code decides, the model describes.
- **Proposed order:** the job they are on, emergency, sent back, late (longest first), then by deadline; on the same day a job close by may go first, but never before a job with less than 3 hours left. The leader is still free to start any job.
- **One order everywhere:** Today, My tasks, the chat and the staff pages that show a crew's next job read the same rule.
- **Never:** how long a repair takes or "you will be on time" (we have no such data), a repair method the model made up, names or phone numbers to the model, the online model.
- **No migration:** one row for each job in `ai_card` (kind `crew`, `report_id` and `team_id`, the line in `explanation`). **No new page address.** One new address in the AI service: `POST /job-line`. Written in the background when a job is given or sent back; new after a change of the report.
- Drawing, with invented names: `RoadNa-after/phase-52-crew-cards-plan/two-ideas.jpg` (A: one list with reasons, B: a separate card).
- **Next:** his answers.

### Session 2026-12-29 - Phase 52: AI plan part 3, the crew cards (approved by him 2026-12-29)

- **His choices:** the order "Deadline, then near", the look "A: one list", the AI line "What is there", his own list of care words, all four ticks of the resident, close = 1 km. Word for word in `.claude/HANDOFF.md`.
- **One order, one place:** `Services/Work/CrewOrder.cs`. The job they are on, emergency, sent back, late, under 3 hours left, then the deadline (with extra time); on the same day in Jordan a close job may go first. Read by Today, My tasks, the chat, Team tasks, the crew pages for staff, the maps, the review board and the trends. `queue_position` decides nothing any more.
- **It does not jump:** the place of the vehicle is read as it was at the last change (a job started, ended, given, sent back, more time, or under 3 hours left), not as it is now. Fresh = at most 10 minutes old at that moment. **No vehicle sends its place yet**, so today "Close to you" comes only from the job the crew is on.
- **On the pages:** number 1 on the big job, 2 and on below; one reason on each row (Late, 2 h left, Close to you, Sent back, Emergency; staff read "Close to the crew"). The numbers took the place of the kind icons in the list, and "High" no longer stands on a row.
- **The order changes while the page is open:** `js/crew/order.js` reads the same page again every minute, and at once when the bell rings, and says one quiet line with "Show". No job moves by itself.
- **Care words:** `Services/Work/CareWords.cs`, never from the model. "Worse at night" on the list from 17:00 to 07:00.
- **The sentence:** `POST /job-line` in the AI service (new, same key, only the local model) and `JobLineService`. It uses what the report card saw; the photos are looked at only when there is no such answer. The code refuses numbers, names, danger or safety words, tools, repair, time, depth, price and people. Saved in `ai_card` (kind `crew`). No table, column, package or page address was added.
- **AI off or an old AI service:** same order, numbers, reasons and care words, no sentence. It asks again later and the sentences come by themselves.
- **Tests:** website 1,295 passed, 4 live AI skipped; AI service 376 passed, 2 skipped.
- **Tried on the copy `RoadNa_Job1` with the real model:** `part52-order.mjs` (same order everywhere, three states), `part52-place.mjs` (fresh, old and no place), `part52-live.mjs` (real steps of the reviewer and the supervisor, the clock, keyboard, no signal), `part52-life.mjs` (danger to life, contrast 5.0 to 10.1), `part52-off.mjs` (AI off, old AI service), `part52-chat.mjs`, `part52-window.mjs`, `part52-look.mjs` (22 views, 320 to 1536 px, light, dark, glass). All ok. A sentence takes 0.6 to 0.8 second; after the AI came back all four were there in 51 seconds.
- **"Danger to life" was set by hand in the copy:** in these photos the model saw "real" at most.
- **Not checked:** a real phone, Firefox, Safari, a screen reader, a real vehicle that sends its place.
- Pictures: `RoadNa-after/phase-52-crew-cards`.
- **Before he uses it:** start the AI service on 8000 again, or there is no sentence. No migration.

### Session 2026-12-29 - Phase 53: a job paused for an emergency keeps its place

- **His words:** the crew cards (phase 52) are approved and pushed as 12.1. "The paused job should come after emergencies, sent-back jobs, late jobs and jobs with under 3 hours left, but before all the others. Its reason is "Paused for an emergency"."
- **The fault was real:** a new test with the real steps (on my way, then an emergency) put the paused job last, 5 of 5. After the change it is 4 of 5.
- **How we know that a job is paused, without a new column:** it is "assigned" again and its own steps (`work_order_event`) already have "on my way". Only the pause in `ReviewService` puts a job back to "assigned". The code asks for the step, not for the words of the note. When the crew sets out again it is an ordinary job.
- **Do not break:** if another action ever puts a job back to "assigned" after "on my way", this rule must be looked at again (`CrewOrderRepository.ListJobsAsync`).
- **The rule** stands in `CrewOrder.cs` (group `Paused`). Late and "2 h left" win over "Paused". Two paused jobs: the earlier deadline first. A close job does not pass it.
- **The reason is read** on Today, My tasks, Team tasks, the crew pages for staff and in the chat (also in Arabic).
- **Old comments corrected** in `WorkOrder.cs`, `ReviewService.cs`, `WorkOrderService.cs`, `LiveMapService.cs`, and the same sentence in both copies of `database-data.js` and `database.html`. `queue_position` is still written, also the 1 at a pause, but it decides nothing.
- **Tests:** website 1,298 passed (3 new), 4 live AI skipped; AI service 376 passed, 2 skipped (not changed). Browser on the copy `RoadNa_Job1` (`part53-paused.mjs`): one line at 320 and 375 px, same order for the crew, staff read it too. In the browser the steps of a pause were put in by hand; the real pause is in the tests.
- **Not checked:** the chat's answer with the real model, a real phone, Firefox, Safari, a screen reader. No migration.
- Pictures: `RoadNa-after/phase-53-paused-job`.

### Plan 2026-12-29 - AI plan part 4, the repair card (only the plan, no code)

- **His rules:** the AI never approves and never sends back, the supervisor decides. It says "looks fixed", "not sure" or "does not look fixed", with a short reason. A wrong "looks fixed" is the worst mistake. Only the local model. The page works the same when the AI is off. The resident and the crew never see it.
- **What is there:** `repair_checker.py` asks the model for facts (same place? problem in photo 1? gone in photo 2? photos good?), and code makes the answer. "Looks fixed" needs all of them clear, anything unclear is "Not sure". No address calls it. The second answer stays "Look closer": those are his words on the cards.
- **How it would work:** when the crew sends the job, the worker of the report card asks in the background, after the chat and the reviewer's cards and before the crew's sentences. Nobody waits. The answer belongs to exactly those photos: sent again = asked again. Decided first = not asked any more. 3 tries, then "No AI advice for this job".
- **No table, column or migration:** `ai_card` has the kind `repair` already, and `advice` has `accept`, `look`, `send_back` for the three answers. The numbers of the job photos say which job it is. **No new page address.** One new address in the AI service: `POST /check-repair`. One switch in `.env`, `AI_CHECKS_REPAIRS`, off until his test passes. The address and the switch need his yes.
- **More guards against a wrong "Looks fixed":** it never fills a tick, never says "approve", shows no percent, and "Looks fixed" is not green. The sentence for the crew (`send_back`) is only a suggestion: it goes into "What is still wrong?" when the supervisor presses "Use it", and they can change it.
- **Who sees it:** the supervisor of the crew and the manager (his earlier rule), only on Check work and only while the job waits for a check.
- **How the photo test decides (his rules, they replace the 8 of 10 in my plan):** 20 jobs, 8 fixed and 12 not (6 nothing done, 3 partly done, 3 another place), at least 6 with road damage. He writes the right answers before the test. 3 runs each. One wrong "Looks fixed" in any run = the card stays off. At least 5 of the 8 fixed jobs must say "Looks fixed" in all 3 runs.
- **What a small test cannot say:** only the pairs that are NOT fixed can show this mistake, and 3 runs of one pair are not 3 pairs. 0 wrong in 6 such pairs still allows a real rate up to about 39%, in 12 up to about 22%, in 20 up to about 14% (95% sure).
- **After it is switched on:** a job with "Looks fixed" that the supervisor sent back, or that was opened again, can be counted from the saved cards and checks. No new column.
- **Not known yet:** if the model is good enough with real photos. His folder `repairs` is empty.
- Drawings, with invented words: `RoadNa-after/phase-53-repair-card-plan` (A: under the photos, B: press to see it).
- **His answers came the same day:** the look is B (closed, one button), and the photos follow his own rules. Word for word in `.claude/HANDOFF.md`. What was built after that is in the next entry.

### Session 2026-12-29 - AI plan part 4, only the small part that the photo test needs

- **Built:** his photo rules in `AIService/app/services/repair_checker.py`, the test tool `.verification/tools/photo-test.py` that uses exactly these rules, and `HOW-TO.txt` and `repairs.csv` for 20 jobs in `../RoadNa-photo-test`. The old two files are in its `archive`. The question to the model is not changed.
- **The rules:** at most 3 before and 3 after photos, the newest; after photos only from this round; first the pair of the page, then other before photos when the place is not the same; at most 6 looks. "Look closer" when one matching pair still shows the problem. "Looks fixed" only when every before photo has a matching after photo and all look fixed. Everything else is "Not sure".
- **My choices, for him to check:** it stops as soon as "Look closer" is sure; an after photo that fits no before photo is fine only when no problem is seen in it; a photo that cannot be opened counts as not looked at.
- **The tool:** `photo-test.py repairs --check` says what is missing, without the model. The test writes a page with his photos, his answer and every run (`result-repairs-<time>.html`), and refuses photos that were counted with another question or other rules.
- **Tried once with 6 jobs from our own drawings, real model, 3 runs. This is not a result.** The tool works from start to end. "Looks fixed" was never said when it was wrong. One fixed job said "Look closer" in 1 of 3 runs, because the cracks around the patch were still there.
- **Seconds on his computer:** one look about 3 when the model is warm, 4 to 5 on average in the first run, 9 for the very first one. A job with one pair 3 to 5, with two sides 6 to 8. A job with 6 looks was not measured, by the same speed about 20 to 25. Small drawings; real photos may take longer.
- **Tests:** AI service 388 passed (12 new), 2 skipped. The website was not changed after its 1,298.
- **Not built, only planned (after his test passes and his yes):** the card on Check work (look B), `POST /check-repair`, and the switch `AI_CHECKS_REPAIRS`, off by default. The worker asks in the background when the crew sends the job; new reports of the reviewer go first; a new or removed photo throws the old answer away; no table and no migration (`ai_card` has the kind `repair`). The column `advice` already allows the three answers: `accept` = Looks fixed, `look` = Not sure, `send_back` = Look closer.
- **Not checked:** real photos.

### List 2026-12-29 - the documentation and the slides (letter e): only a list, nothing is changed

Counted 2026-12-29 from the code and a copy of the database: website tests 1,298 passed (4 skipped), AI service tests 388 passed (2 skipped), together 1,686. 71 tables, 7 views, 35 migrations, 62 pages, 7 roles, 12 cities (Irbid open, 11 getting ready), 17 addresses of the AI service. Count again at the very end.

**Wrong numbers**

| Where | It says | Now |
|---|---|---|
| Report 5.1 | 747 website, 237 AI service | 1,298 and 388 |
| Report 6.3, 8.2 and slide "It works today" | 984 tests | 1,686 |
| Report 3.4 | 67 tables, 26 migrations | 71 and 35 |
| Report figure 3.1 (architecture) | 53 tables | 71 |
| Slide "It works today" | 67 tables | 71 |
| `BackEnd/README.md` | 67 tables, 26 migrations, the last is `VolunteerFits` | 71, 35, `AiChatCard` |
| `AIService/README.md` | 237 tests, "the 4 routes" | 388, 17 |
| `DataBase/database-data.js` | 68 tables | 71 (the copy in `wwwroot/database` is right) |

Right already: 7 views, 7 roles, 12 cities, 16 tables in the ERD picture. The number of pages stands nowhere.

**Old in the report**

- 2.3 FR-10: a vote can be changed at most once every 24 hours. A vote can also be ended early or cancelled.
- 3.6: four addresses are missing: `/check-report`, `/check-name`, `/job-line`, `/read-vehicle` (built, switched off). Also the switch for NVIDIA photos, off.
- 3.7: "only signed-in people can open a photo" is not true for the two repair photos that a supervisor puts on the home page. The email code at sign up is missing.
- 4.1: SignalR (live messages) and MailKit are missing.
- 4.4: the pictures are from 25 December. Figures 4.2, 4.3, 4.4, 4.6 and the home page must be looked at beside the pages of today.
- 4.5 and 5.1: commit bed7605 of 26 December.
- 5.5: email is off = "Low". Nobody can sign up without it, so it is High.
- 6.2 and 6.3: the work after 26 December. 7.2: the email settings and `SIGN_UP_CODE_KEY`. 7.3: Register has the email code now.
- 8.3: all four rows are still not built, so none moves to the features. New rows: the AI on Check work, reading a plate, a true check of who a person is.
- Pictures: the use case picture misses the new work; the workflow and the sequence picture miss the AI card that looks at the photos after sending.

**Missing in the report (4.2, 2.3, 5.2 and the pictures)**

- Residents and visitors: email code and city by location, real names check, own photo, "Good questions", About us and Contact us, choosing a city, the home page sky and street, the new emails.
- Reviewer and maps: the AI card that looks at the photos, "Ask for a photo", reports in one place as one mark, the menu around a pin.
- Crews: the order of jobs with its reason, the care words, the sentence "what is there", the paused job, answers in the job's messages, live messages.
- Supervisor and manager: Work board, Shifts, How the day ended, numbers on the crew page, the two charts and open jobs by department, vehicle photos, correcting costs, Budget with its next step, budget to Excel, asking one volunteer for one report, ending or cancelling a vote.
- AI chat: live answers from the records, with a card.
- New test cases: votes once in 24 hours, the email code, the order of the crew's jobs, the photo card.
- Honest limits: the AI on photos was only tried on drawings and a few reports, a real email in Gmail or Outlook was not checked, the volunteer rules in Irbid are temporary.

**Slides**

- "It works today": the two numbers. "Staff ask": the AI also looks at the photos, and it answers from live records. About 10 pictures show older pages (from the list of 2026-12-28, they were not compared again). Shifts, the Work board and the crew order have no slide: his choice if one is needed.
- The film on the first slides is from 25 December. The copy in `../RoadNa-docs` is older than the one in `docs`.

**READMEs**

- Main README: its numbers are right. "The robot helper" misses the photo card, live answers and the crew's sentence. The setup misses the email settings. The film of screens may show old pages.
- `BackEnd/README.md`: the services `AiCards`, `Contact`, `Live`, `LiveRecords`, and three settings (`SIGN_UP_CODE_KEY`, `CONTACT_EMAIL_TO`, `AI_READS_VEHICLE_PHOTOS`). `AIService/README.md`: `/check-name` and `/job-line`, and the list of services at the end.
- `DataBase`: `vehicle_photo`, `proposal_end`, `ai_card` and the state `asked`. Make it the same as the copy in `wwwroot/database`.

**Only he can fill in (yellow in the report):** trainer's name, cohort, submission date, feedback from people, the planned dates and the planning dates, what he did himself and which help or tools he used, what he learned, the day he last opened the links.

**Next:** his yes to the list. Nothing is written before that.

### Session 2026-12-30 - Letter e: the documentation and the slides are written, after his "Yes, start writing"

**Numbers, counted again at the end and the same everywhere:** website 1,298 passed, 4 live AI skipped; AI service 388 passed, 2 skipped; together 1,686. 71 tables, 7 views, 35 migrations, 7 roles, 17 addresses in the AI service. Commit in the report: 3f3304f.

- **Report** (`docs/RoadNa-documentation.docx` and `.pdf`, 30 pages, was 29): the features since 25 December, new requirements and test cases TC-13 to TC-15, honest limits, future work (the AI on Check work, reading a plate), new pictures, four new diagrams. The 16 yellow places are still yellow; nothing is invented.
- **Slides:** 1,686 and 71 on "It works today", new pictures, the note of "Staff ask". No new slide. The film is still from 25 December.
- **READMEs:** the main one (photo card, live answers, crew sentence, email settings), `BackEnd`, `AIService`. The moving pictures `peek` and `pocket` show the pages of today: the pictures inside the SVG files were swapped, because `build.py` needs the package `uharfbuzz`, which is not installed. A new `build.py` run gives the same with `docs/readme/source/art`.
- **Database:** `DataBase/database-data.js` is the same as the copy in `wwwroot/database`. The site opens without errors and says 71.
- **Old versions:** `../RoadNa-docs/archive/2026-12-30-old-numbers` (from `docs`) and `2026-12-30-old-copies` (the old copies of `../RoadNa-docs`).
- **Tools** in `.verification/tools`: `doc-letter-e.py <old docx> <new docx>` (all edits; start from the archived docx, not from the new one), `doc-diagrams.py`, `part55-docs.mjs` (pictures), `slides-all.mjs`, `slides-look.mjs` (corrected: it counted boxes as slides), `db-look.mjs`, `svg-look.mjs`.
- **Sample data:** pictures come from the copy `RoadNa_Docs2` (his account row is renamed "Sample resident" there). `RoadNa` was not touched. Not deleted: that copy and the file `RoadNa_Docs_copy.bak` in the SQL Server backup folder.
- **Not in step:** `docs/source/report_text.py` holds the old text of the first Word file. Do not run `report.py`.
- **Not checked:** a real phone, Firefox, Safari, a screen reader, a real email, the report in another program than Word. Two checks of `part55-docs.mjs` failed on the script's side ("Cones placed" button not on that page, an empty toast read as "not approved"; the database shows the job approved and the report closed), and one chat question gave no "answered" mark though its answer is in the picture.

**Next:** his OK, his answers for the yellow places, then the video (letter f) last.

### Session 2026-12-30 - The lamps on log in and register go off and on
- **His choice:** "Slowly, all the time". After the lamps light up as before, every few seconds a small group of about 8 of the 155 lamps fades off and comes on again. Mostly 1 to 3 of the 20 groups are off, at most 5. It is an exception to "play once, then rest" (also written in `CLAUDE.md`).
- **Code:** only `wwwroot/css/account.css` (`lamp-off`) and a comment in `_CityLamps.cshtml`. All pages in the account frame have it (log in, register, password, face or fingerprint). With reduced motion all lamps stay on.
- **Checked** in headless Edge with `.verification/tools/lamps.mjs` on log in and register: 1440 and 375 px, dark and light, reduced motion. No sideways scroll. The page works a little more than before, about 4% of one processor core on this computer, 15 to 18% when it is made 4 times slower. No .NET test was run, because no C# changed. Not checked: a real phone, Firefox, Safari.
- **To know:** on a phone the form covers most of the picture, so only a few lamps can be seen on register.
- Pictures: `RoadNa-after/lamps-off-and-on`.

### Session 2026-12-30 - Phase 54: the city invites volunteers to an ad
- **What it does:** the best matches stand on the ad in the Ads tab and open after "Post the ad". "Invite the 5 who fit well" shows the names first, and every person has an Invite button. The volunteer gets the card "The city asks for your help". Yes is a place at once (rules signed first), No needs no reason. For things they offer a thing, and the manager says yes.
- **Database:** migration `VolunteerInvite`, only on `volunteer_application`: the status words `invited` and `ended`, and the column `invited_times`. It runs when the site starts, so a backup of `RoadNa` comes first. Still 71 tables and 7 views, now 36 migrations.
- **New addresses:** `POST /admin/volunteers/take-back-invite`, `POST /resident/volunteer/answer-invite`, `POST /resident/volunteer/offer-for-ad`.
- **Code:** `InviteRules.cs` holds the 3 questions, the 7 days and the 2 invitations. `VolunteerInviteService` sends, answers and takes back. `AdPlaces` ends invitations and frees things when an ad is full, closed or started. `AdFitSignal` wakes the worker at once and knows when the AI is silent for a minute.
- **The one changed rule:** `AdMatching.FitsWell` needs an answer of the AI. Before, everybody who was free that day was "Fits well" on a work ad until the AI answered.
- **Two at the same time:** every place goes through a lock per ad, every question through a lock per person (in that order). `VolunteerInviteRaceTests` uses real separate connections, and it fails when the locks are taken out.
- **Tests:** website 1,318 passed (20 new), 4 live AI skipped; AI service 388 passed, 2 skipped.
- **On the copy `RoadNa_Job1`, with the real model:** the first answer came after 33 seconds, by itself. Also tried: a late yes, a cancelled place, invite again, take back, electric work, signing first, a thing with one press, choosing between two, a new thing with its check. With the AI off: the line after one minute, no group button, one by one, a No, a checked thing accepted. Manager's page in dark, light and glass at 1440, 1024 and 375; card in light and dark at 1280, 375 and 320.
- **Stricter for trained work (after his "Yes, add it", 2026-12-30):** the real model said "helps" to the wrong people for trained work. For "Repair the electric wires", with the skills sent together, it said yes to "I am not an electrician, but I can hold a lamp" and "I have a ladder and tools"; on the site it said yes to a painter with a ladder. So these can be "Fits well" and in the group button; the manager sees the skill beside each name before sending. One line was added to `WORK_AD` of `fit_judge.py`: for trained work only the same trade helps. Measured once on 4 such jobs before it was added: wrong yeses fell from 11 to 3, and planting and painting stayed the same. It is better, not perfect: "I have a ladder and tools" was still a yes for garden lamps and a roof. Ads that were judged before keep their old answers; only new ads get the new line. AI service tests now 389 passed, 2 skipped. Measured again after it was added, once, with the real model on 11 jobs (8 for trained people, one in Arabic, 4 with things): wrong yeses fell from 14 to 4, no right person was lost, and the answers about things stayed the same. The 4 that stay: "Fix the lamps in the garden" (yes to "I am not an electrician, but I can hold a lamp" and to "I have a ladder and tools") and two roofs (yes to people who only have a ladder).
- **Sharper for lamps and roofs (after his "Make it sharper", 2026-12-30):** other words alone did not help: three sharper texts gave 3 to 6 wrong yeses on 18 jobs, the line of before gave 4. So the model now also names the trade of each person ("I have a ladder" and "I am not an electrician" are "none"), and the code compares it with the trade the job needs. All in `fit_judge.py`: no new address, no database change, the website gets the same answers. Measured once with the real model: 18 jobs for trained people, 0 wrong yeses, 3 right people missed (a mechanic for a bus, a roofer for a water tank, a carpenter for benches: jobs the model only calls "repairing"). They are not in the matches then, but stand on the Volunteers tab and can join. 11 easy jobs such as flags, tables and litter stay open for everybody. One question takes the model about 3 to 6 seconds instead of 2. Do not rename the word "repairing" to something with "other": easy jobs landed on it. AI service tests: 400 passed, 2 skipped. Tools: `part54-judge.py`, `part54-judge-easy.py`.
- **To know:** a new thing is shown to the manager only after the AI check. An ad cannot be edited, so "judge again when changed" has nothing to do yet. For things only people of the own city can be invited. A thing used from Offers without an invitation takes no place on the ad. Old invitations were only messages; those people can be invited again.
- **Not checked:** a real phone, Firefox, Safari, a screen reader. The Word report and the slides of letter e still say 1,298 tests and 35 migrations.
- **Tools:** `part54-seed.sql` (clean start on the copy), then `part54-invite.mjs`, `part54-things.mjs`, `part54-looks.mjs` (AI service on 8001), `part54-off.mjs` and `part54-offered.mjs` (AI off). The one failed line, `/account/photo/6`, is an old photo that is missing in the copy.
- Pictures: `RoadNa-after/phase-54-invitations`.
- **Approved by him 2026-12-30.**

### Session 2026-12-30 - Phase 56, part 1 of his last list: "check" for trained work, and a button for the lights
- **His rule:** work that needs a trained person is never "Fits well" and never in the group button. The person shows "Ask first" and "Check their training before you invite them." (an offer: "before you use this offer"). Invite one by one still works.
- **How:** a new answer word `check` in `volunteer_fit`. Migration `VolunteerFitCheck`: only the check constraint, no data. Now 37 migrations, still 71 tables and 7 views. The way back was tried on the copy.
- **Found while building:** the AI named the kind of work again for every 8 people, and not always the same: "Garden lamps" was "something else" for two of five lists, so everybody would have been "Fits well". Now it is asked about the job alone, first (`KINDS` in `fit_judge.py`), and one part that needs training is enough ("Plant trees and repair the garden lamps"). It costs about half a second for each question.
- **Old answers:** every answer now carries the rules it was made with, behind the name of the model (`qwen3.5:9B r2`; `RULES` in `fit_judge.py`, `FitWords.Rules` in the website, a test compares them). Answers without it never count, are deleted and asked again when the site runs. An AI service that was not started again is not heard, so nobody is "Fits well" then. Change both words when a rule gets stricter.
- **Real model, measured once:** 24 titles for trained people, 0 missed; 18 easy titles, 0 too strict. 18 jobs for trained people with 8 people or things each: 0 plain yeses, 0 wrong people, 2 right people missed (a mechanic for a bus, a carpenter for benches). The older list of 121 answers gives the same as before, only "check" in place of "helps". It is a model: a job it does not understand can still get the wrong kind.
- **The lights:** "Stop the lights" / "Start the lights" beside Privacy, Terms and Accessibility on all account pages (`js/account/lights.js`, `account.css`). Kept in this browser (`roadna-lights`). No button with reduced motion. While somebody types, and 4 seconds after the last key, no lamp changes, also in the middle of a change. On phones up to 380 px the card has more room at the bottom, because the links take three lines.
- **Tests:** website 1,322 passed (4 new), 4 live AI skipped; AI service 420 passed (20 new), 2 skipped. Together 1,742.
- **On the copy `RoadNa_Job1`, real model:** three ads with old answers, then the site starts: all judged again by themselves. Roof: nobody. Garden lamps: only the electrician, "Ask first"; not the painter with a ladder, not "I am not an electrician". The server refuses the group there. Trees: "Invite the 5 who fit well", as before. Light, dark and glass at 1440 and 375. The one failed line is `/account/photo/6`, an old photo that is missing in the copy.
- **Not checked:** a real phone, Firefox, Safari, a screen reader.
- **Tools:** `part56-kind.py`, `part54-judge.py` (now also counts plain yeses, must be 0), `fit-check.py`; `part54-seed.sql` and `part56-seed.sql` (both with `sqlcmd -f 65001`, or the Arabic breaks), then `part56-check.mjs`; `part56-lights.mjs`. `part54-judge-easy.py` lies in `tools/archive`.
- Pictures: `RoadNa-after/phase-56-check-and-lights`.
- **For his site:** a backup of `RoadNa`, rebuild (the migration runs by itself), and start his AI service on 8000 again. Without that second step the page says that the AI is not answering.
- **Next:** his OK, then part 2 (his points 3 to 7, word for word in `.claude/HANDOFF.md`).

### Session 2026-12-30 - Phase 57, part 2 of his last list: the finish (points 3 to 7), no new features
- **Two sessions:** the first one was cut at 13:50 (the subscription of that account), the second one finished from the files and its record. No git actions in the project.
- **Point 3, numbers:** report, slides and READMEs say 1,742 tests (1,322 + 420), 37 migrations, 71 tables, 7 views, 7 roles. Invitations are in them, and report 3.5 tells about the lamps and their button. The report has 31 pages now (30 before): two new test cases and one new known limit.
- **Point 4:** the report says "tag v1.0" in place of a commit number, and in 5.5 (and the README) that a safety officer must read the care words before a real city uses them. One yellow place asks him to make the tag on GitHub. Still 16 yellow places.
- **Point 5, start from zero:** (1) a clone from GitHub in `C:\RoadNa-zero\RoadNa` (version 12.4, because phase 56 is not pushed), SQL Server at localhost, new empty database, ports 5290 and 8010. (2) The files of today with the corrected README in `C:\RoadNa-zero\again\RoadNa`, LocalDB, ports 5290 and 8011; it used the Python packages and AI models of (1). Both: 7 accounts, 8 sample reports, every main page opens for all seven roles. Tests: 1,318 in (1), 1,322 in (2) on LocalDB.
- **Wrong or missing in the README, now corrected:** no git clone step; the example password is too weak, so no account was made and only the log said why; how to make the two keys; sign up works without email in Development (the code shows on the page); the tests on LocalDB; stop the website before the tests; Node.js for the first preview.
- **Point 6:** `Test.yml` and `RoadNa-redesign-crew` are in `archive/2026-12-30-not-used`, the five old data files in `BackEnd/archive/js-old-data-2026-12`. All compared with git: unchanged. Nothing uses them. The licence of Inter (OFL 1.1) stands beside the font in its four folders.
- **Point 7, the demo plan:** one page, `../RoadNa-docs/RoadNa-demo-plan.pdf`, change it in the `.html` beside it. Not in the project, because it is his own page. The path was rehearsed twice on the second copy with a set place (6 m) and email off: internet blocked and AI off, then both on. 19 checks ok each time.
- **Learned in the rehearsal:** without AI the same pothole is only "Low"; without internet the Live map is empty and City view works; with the AI the photo card was there about 4 seconds after the reviewer opened the report, and the chat answered in 3.
- **Found, not changed:** on the phone page "Report an issue" without internet, the line "The street map needs an internet connection" lies partly under the back button and the title.
- **Not checked:** a real live place from his computer, a real phone, Firefox, Safari, a screen reader, a clone of the version with phase 56 (only after his push).
- **Tools:** `doc-part2.py` (the report), `part57-demo.mjs` (the demo path; `NET=off` blocks the internet in the test browser; its original ran, this kept version for `site.sh` only had a syntax check).
- **Left on the computer, not deleted:** `C:\RoadNa-zero`, `C:\RoadNa-doc`, and the test databases `RoadNa_Zero`, `RoadNa_Zero_Tests` (localhost) and `RoadNa_Zero2`, `RoadNa_Zero_Tests` (LocalDB). He can delete them.
- **Next:** his OK and his push, then the tag v1.0, his answers for the yellow places, and the video (letter f).

### Session 2027-01-02 - Phase 58: last checks for the new year, no new features
- **His list:** part 2 is approved, 12.5 (d27059a) is pushed. Six points: tests with today's date, the January pages on a copy, the demo plan for 2027, the street map line on the phone, a clone of 12.5, and the plan for the video. The yellow places stay yellow. No git actions.
- **Tests with the date 2 January 2027:** all passed before any change (1,322 website, 420 AI service). None fails because of the new year. After the fixes below: 1,324 website (2 new), 4 live AI skipped; AI service not changed, 420 passed, 2 skipped. Together 1,744. **The report, slides and READMEs still say 1,742 and 1,322:** change them together with his yellow answers, because the Word file and the PDF are made again then.
- **January pages:** on `RoadNa_Jan`, a fresh copy of his real `RoadNa` (both new migrations ran: 35 to 37). Budget and costs (2026, 2027, 2028), Dashboard, Deadlines, City view, Archive, Volunteer work at 1440, three of them at 375 px. Also with no 2027 budget, budgets of 0, one over, one too fast, and nothing at all, each with the chat and the Excel file. No division by zero, no broken number.
- **Three January mistakes found and fixed, the first two with a test that failed before:**
  1. Between 00:00 and 03:00 on 1 January the year came from UTC, so Volunteer work still counted the old year, and a new report, job or ad got a number of the old year. Now the year in Jordan everywhere (`AmmanTime.Today(now).Year`).
  2. The daily card compared the money with a card of last year: "Year gone 1%, was 100%", "Spent 0 JOD, was 300,000 JOD". Now money and "Hours this year" are never compared with a day of another year (`BriefingService.NumbersAsync`). Jobs and reports still are.
  3. (His point 4) "Report an issue" on a phone without internet: the line about the street map stands at the bottom of the map now (`create-report.css`). 320 to 1440 px, light and dark: it touches nothing. The same check finds the old mistake.
- **Found, not changed:**
  - "What one repair costs" divides all money of this year by the reports FIXED this year. In January the money of December repairs has no repair to stand with: after the demo it says "1,615 JOD on average, over 1 fixed report" for four repairs. His choice: count the repairs that have a cost this year, or leave it.
  - The chat knows only the money of this year. Asked about 2026 in English it gives the 2027 number and says 2027; in Arabic it leaves the year out. Before a cost is written the English answer has no year either. Other years would be a new feature.
  - The model wrote "starts today" for an ad of tomorrow, although the record gave the right date.
- **Demo plan for 2027:** `../RoadNa-docs/RoadNa-demo-plan.pdf`. The front is the demo, still one page; the back says what to write before. The five 2027 budgets of Irbid are in his database already; there is no cost at all, in any year. Four finished jobs with example amounts (1,615 JOD together), tried on the copy through the real form. Step 7 shows the top of Budget and costs and asks "How much of the budget is left?". The old version: `../RoadNa-docs/archive/2027-01-02-demo-plan-2026`. The whole path was rehearsed on the copy with the AI on: 18 of 19 checks; the failed one was the outside map server of the Live map, which did not answer for a few minutes. Later it loaded without an error.
- **Clone of 12.5:** `C:\RoadNa-zero\v12.5\RoadNa`, by the README, new database `RoadNa_Zero125` on LocalDB, ports 5290 and 8010. 37 migrations, 7 accounts, 12 cities, 8 sample reports, every main page opens for the visitor, resident, reviewer, manager, supervisor and super admin, leader and member sign in, the chat answers. No step of the README was wrong. The Ollama model and the embedding models were on this computer already, so their download was not tried. The tests were not run in the clone. There is no tag v1.0 on GitHub yet, and the report names it.
- **Plan for the video (only the plan, nothing is made):** the real website, one pothole from photo to fixed, 36 seconds, 1920 x 1080, no sound, short English words on the picture. Recorded on a copy.

| Scene | Seconds | What | In the slides, in place of this part of the old film |
|---|---|---|---|
| 1 | 0 to 3 | The home page opens, the name | Slide 1 "RoadNa JO" (0 to 3.3) |
| 2 | 3 to 7 | The photo of the pothole, slowly closer | Slide 2 "One hole. A whole street waits." (3.3 to 9.3) |
| 3 | 7 to 14 | Lina's phone: camera, photo, place, send, the number | Slide 3 "One photo tells the city." (9.3 to 12.7) |
| 4 | 14 to 18 | Hala: the AI card, then "Send Roads Crew 4" | Slide 3, the second half |
| 5 | 18 to 25 | Omar's phone: On my way, before photo, Start work, after photo, Send | Slide 4 "A crew comes and fixes it." (12.7 to 16.2) |
| 6 | 25 to 29 | Eng. Rana moves the line between the two photos and approves | Slide 4, the second half |
| 7 | 29 to 32 | Lina's phone: "The problem is fixed", the stars | Slide 5 "Now picture every street." (16.2 to 19.7) |
| 8 | 32 to 36 | City view turns slowly, the name | Slide 5, and its last picture stands on "Thank you" (19.7 to 19.9) |

  There is only one old film in the slides (`docs/source/film.webm`, 20 seconds, the 3D town), cut into these six parts. It goes to the archive. The film on the home page stays. The README gets the same video. Open: his OK, and which two photos (our drawn ones, or his own of one real place).
- **Not checked:** a real phone, Firefox, Safari, a screen reader, a real live place, the real 1 January at midnight (only with a test clock).
- **Tools:** `part58-january.mjs`, `part58-hard.mjs`, `part58-costs.mjs`, `part58-refresh.mjs`, `part58-ask.mjs`, `part58-chat.mjs`, `part58-offline.mjs` (`OLD=1` shows that it finds the old mistake). Site: `COPY=Jan AI_URL=http://localhost:8001 sh site.sh`. `hand.mjs` takes `COPY=Jan` too now.
- Pictures: `RoadNa-after/phase-58-january`.
- **Left on the computer, not deleted:** `C:\RoadNa-zero\v12.5`, the databases `RoadNa_Jan` (localhost) and `RoadNa_Zero125` (LocalDB), and `RoadNa_for_Jan_copy.bak` in the backup folder of SQL Server (his whole database of today).
- **For his site:** a backup of `RoadNa`, then rebuild: the migrations `VolunteerInvite` and `VolunteerFitCheck` run by themselves. His AI service on 8000 must be started again, if it still runs an older version.
- **Next:** his look and his push, his answer about "What one repair costs", his yellow answers (with the numbers 1,744 and 1,324), the tag v1.0, then the video after his OK for the plan.

### Session 2027-01-02 - Phase 59: what one repair costs, and one still for each of the 8 video scenes
- **His words:** 12.6 (f73e03b) is checked and approved. Three answers: change "What one repair costs", the video plan is approved with changes (show the stills first, record only after his yes), and the chat stays as it is. No other new features, no git actions.
- **1. What one repair costs (changed).** The money of the year divided by the number of different reports that have a cost in that year, never by the reports closed in it. On the copy `RoadNa_Jan` it says "404 JOD on average, over 4 repairs with a cost this year." (before: 1,615 over 1). Without a cost: "No cost is written down yet this year." For another year the same sentences name that year ("in 2026"), because "this year" would be wrong there.
  - The same rule for each department. A report that two departments paid for is one repair in the city and one in each department, so the departments can add up to more than the city. Two costs on one report are one repair. A cancelled cost counts nowhere.
  - Code: `FigureRepository.ListCostedReportsAsync` (it took the place of `CountFixedByDepartmentAsync`, which nothing else used), `RepairAverage` and `RepairsWithCost` in `FinanceService.cs`. The server divides, `finance.js` only shows it. No migration, no new address.
  - The Excel file never showed this number, so it did not change.
  - Two new tests in `BudgetPlanTests`: a December repair that gets its cost in January, and one report with two departments, another city and a cancelled cost.
- **Tests, all of them:** website 1,326 passed, 4 live AI skipped; AI service 420 passed, 2 skipped. **Together 1,746.**
- **Page checked** on `RoadNa_Jan` at 1440 light, 1024 glass and 375 dark, this year and 2026: 18 of 18 checks (`part59-average.mjs`).
- **2. The video: 8 stills, nothing is recorded.** `../RoadNa-after/phase-59-video-stills/scene-1-name.jpg` to `scene-8-city.jpg`, 1920 x 1080. Each one is the last picture of its scene. Every screen is the real website, on the new clean copy `RoadNa_Film` (made from `RoadNa_Docs2`, which has no account of a real person; `RoadNa_Jan` has some, never record there).

| Scene | Seconds | Words on the picture | How long each picture stays |
|---|---|---|---|
| 1 | 0 to 3 | RoadNa JO. Report a street problem. Watch it get fixed. | 3 |
| 2 | 3 to 7 | One hole. A whole street waits. | 4 |
| 3 | 7 to 14 | The photo. / The place. / The number. | they come one after another and stay: 7, 4.7 and 2.4 |
| 4 | 14 to 18 | AI checks the photo. / A person decides. | 4 and 2 |
| 5 | 18 to 25 | On the way. / Repaired. / Sent to check. | 7, 4.7 and 2.4 |
| 6 | 25 to 29 | Before and after. / Then approved. | 4 and 2 |
| 7 | 29 to 32 | It is fixed. / The resident gives stars. | 3 and 1.5 |
| 8 | 32 to 36 | RoadNa JO. Now picture every street. | 4 |

  - His rules: scenes 3 and 5 show only his three things. The words stand above the pictures, 54 px or more (most are 68 px and up), and the tool fails when they touch a picture, leave the screen or get too small. No sound is needed.
  - Staged for the picture: the buttons and menus of the home page and City view are hidden in scenes 1 and 8, the clock on the two photos is hidden in scene 6 (both were taken in the same minute), and the line under the number in scene 3 is drawn. The names in the pictures (Lina, Eng. Rana, Omar Haddad) are the made-up sample accounts.
  - For the slides, to do with the video: (a) each film slide also keeps the last picture of its part as an image, and shows it when the video cannot play; (b) the slides' own big words on these slides are hidden, because the same words are in the picture now; only "Thank you" keeps its own, over scene 8 without words.
  - The report number is RN-2027-0001 in the video and RN-2026-0111 on the slide "Example". Both are samples.
- **If he brings two photos:** only scenes 2 to 7 change, scenes 1 and 8 stay. Run with `PHOTO_BEFORE=` and `PHOTO_AFTER=`. Needed: two sideways photos (4:3), 2400 x 1800 pixels or more, the normal camera without zoom. The hole in the middle, about half of the width, with road all around it, because the sides are cut off. Standing about 2 metres away, the phone at chest height, looking down at about 45 degrees. The second one from the same spot, the same height and the same side, with the same fixed thing in both (a kerb or a road line). Daylight, no people, car plates, shop names or house numbers.
- **3. The chat stays as it is.** To write in the report (table 5.4, known limits) together with his yellow answers, in the same edit as the numbers: "The staff chat knows only the money of this year. Asked about another year, it answers with the number of this year, and in Arabic it may not say which year it means." The numbers then: 1,746 and 1,326 in the report, the slides and the READMEs (they say 1,742 and 1,322 now). Nothing in the documents was changed in this phase, because his yellow answers are not here yet.
- **Not checked:** the stills on a real projector, a real phone, Firefox, Safari, a screen reader.
- **Tools:** `part59-fresh.sh` (puts `RoadNa_Film` back to clean; stop the site first), `part59-film.mjs <folder> all` (one report through the site, all pictures, about a minute, the AI must run), `part59-stage.mjs <pictures> <out>` with `part59-stage.html`. Site: `COPY=Film AI_URL=http://localhost:8001 sh site.sh`.
- **Left on the computer, not deleted:** the database `RoadNa_Film` and `RoadNa_Film_copy.bak` in the backup folder of SQL Server.
- **For his site:** a rebuild. No migration in this phase.
- **Next:** his yes (or changes) for the 8 stills, then the recording. Still open: his yellow answers, the tag v1.0.

### Session 2027-01-02 - Phase 60: the video is recorded, and it is in the slides and the README
- **His words:** 12.7 (2e30a19) is checked, the cost fix is approved. "The video: yes, with these five changes. Then record it, you don't need another yes for the pictures." No other new features, no git actions.
- **The video: `docs/RoadNa-video.mp4`**, 36 seconds, 1920 x 1080, 30 pictures a second, H.264, no sound, **6.8 MB**. Copies in `../RoadNa-docs` and `../RoadNa-after/phase-60-video` (with the last picture of each scene and the moments of the presses).
- **His five changes:**
  1. Scene 2: the hole moved up, the words stand on one line under it (the tool checks that they do not touch).
  2. Scene 4: the AI card keeps "Looks right", the sentence about the photo and "Roads & Potholes, High". Everything else is hidden, no word of the AI was changed.
  3. Scene 5: a finger presses "On my way", then the step Drive is active. A finger presses "Send for checking", then the step Check is active. The whole repaired part is in the middle photo.
  4. Scene 6: a finger presses "Approve and close", then the same column shows "Approved" and "The resident sees Fixed."
  5. Scene 8: on the film copy the ten late and waiting jobs were finished through the site (reviewer, crew, supervisor). The switch "Fixed, 30 days" is on. Green marks, two jobs still being fixed (orange), no red "!". "Sample data" at the bottom.
- **Done on top, so it is easy to read:** the report number in scene 3 is magnified from the same picture, the phones of scene 5 stand larger (a smaller phone screen), the city in scene 8 stands more to the right, away from the name. Scene 1 is the first 3 seconds of the home page film, scene 8 is the real City view moving.
- **Seconds:** as in the table of phase 59. Every picture stays 1.5 seconds or more, also before and after each press.
- **Slides:** still 16. Slides 1 to 5 play 0 to 3, 3 to 7, 7 to 14, 14 to 25 and 25 to 36. Their own big words are gone, the words are in the video. Each keeps its last picture (`docs/source/images/film-*.jpg`), shown when the film cannot play, is not there after 4 seconds, or does not move for 1.5 seconds. The last slide is the green city with "Thank you. Questions?". The menu stands on a dark bar on these slides. On a 4:3 or 16:10 screen the film is shown whole, with dark bars. The file is 17.6 MB (before: 28.2).
- **README:** a picture with a play mark (the last picture of the video) that opens `docs/RoadNa-video.mp4`, and a link at the top. GitHub shows no player for a file of the project inside a README, so it is a link. `docs/README.md` names the video too.
- **Archive:** the old film and the old slides source are in `docs/source/archive/2027-01-02-old-film`, the old slides file in `../RoadNa-docs/archive/2027-01-02-old-film`. The home page film did not change.
- **Checked:** slides from 1 to 16 with the arrow key, without internet, 24 moments, and back; the same with a broken film; reduced motion; 1280 x 800 and 1024 x 768; the web page version: 30 of 30 (`part60-slides.mjs`). By eye: two pictures of every second, and all slides. Found and fixed by eye: "Thank you. Questions?" could not be read on the bright city.
- **Tests, all of them:** website 1,326 passed, 4 skipped; AI service 420 passed, 2 skipped. Together 1,746. No C#, page or database of the site changed in this phase.
- **Not perfect:** the photos are drawings, and a bit soft when they fill the screen; the small words inside the phones cannot be read from far (the large words carry the story); scene 6 is the fullest one; the big marks in the city are groups, so the green pins are rings with a number. The names in the picture (Lina, Eng. Rana, Omar Haddad) are made-up sample people, the street names come from OpenStreetMap.
- **Not checked:** a real projector, Firefox, Safari, a phone, and the link on GitHub (it is not pushed).
- **Not changed, as he asked:** the report, and the numbers 1,742 and 1,322 in the report, the slides and the READMEs. They wait for his yellow answers, in one edit, with the chat limit (the sentence is in phase 59).
- **Set up on the film copy only:** eight made-up accounts (`film.light`, `film.parks`, `film.check` and so on) and two crews made on the site, because the copy had no lighting crew and no parks crew. The jobs got our drawn road photos, also the lamp and the tree; nobody sees those in the video.
- **Tools:** stop the site, `part59-fresh.sh`, start it with `COPY=Film`, `part60-late.mjs`, `part60-save.sh save` (or `back`), `part59-film.mjs <pictures> all` and then `city`, `part59-stage.mjs` (the checks), `part60-video.sh` (about a minute), `docs/source/build.py` and `build.py page`, `part60-slides.mjs`. Scene 1 needs the first 3 seconds of the home film as `home/000.jpg` and on, 30 a second. His own photos: `PHOTO_BEFORE=` and `PHOTO_AFTER=` for the film and stage tools.
- **Left on the computer, not deleted:** `RoadNa_Film`, `RoadNa_Film_copy.bak` and `RoadNa_Film_green.bak` in the backup folder of SQL Server.
- **Next:** his look at the video, his push, his yellow answers, the tag v1.0.
