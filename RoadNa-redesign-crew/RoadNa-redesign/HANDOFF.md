# RoadNa JO: field-crew screens and staff profile (handoff)

Visual references for the Razor build. Open any file in `mockups/` in a browser; `screenshots/after/` has a PNG of each.
The markup already uses the class names below, and every style lives in `mockups/assets/roadna.css`. You can copy that stylesheet as the starting point. It has no inline styles and no framework, and it uses logical properties, so `dir="rtl"` mirrors the layout.
Classes that start with `.mock-` only frame the mockup pages (captions, cropped state frames). Don't ship them.

## Files

| File | What it shows |
|---|---|
| `mockups/crew-Shell-1440.html`, `-390.html` | The frame every crew screen sits in, plus the view-only variant |
| `mockups/crew-Today-1440.html`, `-390.html`, `-390-ar.html` | Today: main, loading, no jobs yet, view only; Arabic RTL phone |
| `mockups/crew-MyTasks-1440.html`, `-390.html` | My tasks |
| `mockups/crew-Task-1440.html`, `-390.html`, `-390-ar.html` | Task: 9 states; Arabic RTL phone |
| `mockups/crew-Crew-1440.html`, `-390.html` | Crew, and not in a crew yet |
| `mockups/crew-Profile-1440.html`, `-390.html` | Crew profile |
| `mockups/staff-StaffProfile-1440.html`, `-390.html` | Staff profile in the existing staff sidebar |
| `Components.html` | All shared parts with their classes (phone-only parts in a 390 px frame, from `mockups/_components-phone.html`) |

Layout switches at **1024 px**: below it the phone frame (top bar + bottom tabs), from it the desktop frame (sidebar). Step labels hide below 600 px; the "Step 4 of 5 · Working" line always shows.

## Touch targets

| Thing | Size | Class |
|---|---|---|
| Every button, link, input, chip, nav item | **48 px** min height | `--tap` (48px) on `.btn`, `.input`, `.quick-chip`, `.nav-item`, `.icon-btn`, `.logo` |
| The one main action of each step | **56 px**, full width on phones | `.btn--main` (`--tap-main`) |
| Bottom tab | 64 px tall, 1/4 width | `.tabbar__item` |
| Sidebar user card | 56 px | `.sidebar__user` |
| Dialog choice row, route stop | 56 px / 64 px | `.choice`, `.route-stop` |
| Task card | whole card is the link (title `::after` covers it), 120 px+ | `.task-card__title a` |

Focus ring: `:focus-visible` gets a 2 px white + 2 px deep-teal ring (`--focus`). Skeleton shimmer stops with `prefers-reduced-motion`.

## Shared parts (classes)

- **Shell:** `.app` > `.sidebar.sidebar--crew` + `.app__col` > `.topbar`, `main.app__main`, `.tabbar`. Sidebar: `.sidebar__plate`, `.sidebar__face`, `.sidebar__brand`, `.sidebar__tag`, `.lane`, `.sidebar__label`, `.nav-item` (`aria-current="page"`), `.nav-item__count`, `.sidebar__foot`, `.sidebar__user`. Tabs: `.tabbar__item`, `.tabbar__badge`; `.tabbar` pads `env(safe-area-inset-bottom)`, `.topbar` pads `env(safe-area-inset-top)`.
- **View only:** `.viewonly-bar` at the top of `.app__col`. Every crew action renders with `aria-disabled="true"`, a lock icon, and the reason "View only. Crew actions are turned off." (`.btn-reason`).
- **Logo:** `.logo` (`dir="ltr"` always), `.logo__r`, `.logo__jo`, `.logo--on-teal`. Lane motif: `.lane`.
- **Page head:** `.page-head`, `__eyebrow`, `__title`, `__sub`.
- **Cards:** `.card`, `.card__head`, `.card__title`, `.card__sub`, `.section-title`, `.stack`, `.row`, `.meta`, `.meta__item`, `.kv`.
- **Stat tiles:** `.stat-tiles` > `a.stat-tile` (`--teal` new, `--amber` in progress, `--red` sent back, plain waiting, `--green` approved) > `__num`, `__label`. 5 across from 600 px, 2 across below.
- **Route strip:** `.route` > `ol.route__list` > `a.route-stop` (`--sent-back`, `--next`, `--in-progress`, `--done`) > `__dot`, `__title`, `__sub`. Vertical on phones, horizontal from 1024 px. Each stop links to its job.
- **Task card:** `article.task-card` (`--sent-back`, `--next`, `--large`) > `__tags` (`__flag` "Next job"/"Next up", `.prio`, `.chip`), `__title a`, `__reason`, `.meta`, `__foot` (codes + Directions).
- **Step bar:** `.steps` > `ol.steps__bar` > `li.step` (`--done`, `--current`, `--todo`, `--rework`, `aria-current="step"`) > `__line`, `__label`; `.steps__text`.
- **Buttons:** `.btn` + `--main`, `--primary`, `--secondary`, `--quiet`, `--danger`, `--danger-solid`, `--block`. Disabled = `aria-disabled="true"` (dashed outline, muted text 5.6:1) + `.btn-reason` linked with `aria-describedby`.
- **Chips:** `.chip--assigned`, `--on-the-way`, `--arrived`, `--in-progress`, `--sent-back`, `--waiting`, `--approved`, `--returned`. **Priority:** `.prio--critical`, `--high`, `--medium`, `--low`.
- **Alerts:** `.alert--sent-back` (red, 6 px start border), `.alert--info`, `.reassess`, `.member-note`.
- **Task parts:** `.task-head` (`__codes`, `__title`), `.task-layout` (`__work`, `__side`, order classes `.o-reason`, `.o-action`, `.o-place`, `.o-report`, `.o-photos`, `.o-notes`, `.o-finish`, `.o-activity`), `.action-card`, `.photos`, `.photo`, `.photo-add`, `.map-still`, `.quick-chips`, `.quick-chip`, `.note`, `.note-form`, `.checklist__item--done/--todo`, `.activity__item`, `.report-quote`, `.report-private`.
- **People:** `.person`, `.avatar` (`--lg`, `--leader`, `--on-teal`), `.leader-tag`, `.icon-btn`.
- **Profile:** `.profile-head` (`__avatar`, `__name`, `__role`, `__line`), `.form-grid`, `.field`, `.input`, `.badge-verified`, `.setting-row`.
- **Feedback:** `.empty-state` (`__icon`, `__title`, `__text`), `.skeleton` (`--title`, `--line`, `--tile`, `--card`, `--row`), `.loading-label`, `.toast-region` > `.toast` (`role="alert"`), `.dialog-scrim` > `.dialog` (`role="dialog"`, bottom sheet on phones), `.choice`.

## Screens

### crew-Shell
- **Sections:** desktop sidebar (logo, "Field crew" tag, Today, My tasks with count, Crew, Profile, name and role at the bottom); phone top bar (logo, avatar) and bottom tabs (same 4 items, red count on My tasks when a job is sent back).
- **States:** normal; view only (dark bar on top with "Back to Team tasks", the viewer's own name in the sidebar).

### crew-Today
- **Sections, in order:** page head → **sent-back alert on top** (red, supervisor's reason in quotes, job, code, due, Open job) → stat tiles (New, In progress, Sent back, Waiting for check, Approved recently) → **next job** large card (flag, priority, status, title, place, due, `.btn--main` for its status, codes, Directions) → route strip of today's jobs in due order → In progress card → Your crew (vehicle, supervisor with Call).
- **Desktop:** two columns from 1024 px (next job + route left, in progress + crew right).
- **States:** main; loading (skeletons); no jobs yet (empty state + Refresh); view only.

### crew-MyTasks
- **Sections:** To do (sent back first, then the "Next up" card, then in progress), Waiting for the supervisor (with one line on what happens), Approved recently.
- **Desktop:** 2 columns, To do wide (1.6fr), the other two beside it (1fr).
- **States:** main. Use the Today empty state when a list is empty.

### crew-Task
- **Sections:** back link → codes, title, priority, status, place, due → step bar → (sent-back reason) → Next step card (main action) → Photos (before, after) → Team notes (quick-note chips, note field) → Finish the job checklist → Place (still map, Get directions, Copy address) → Resident's report (photo, description, "Contact details stay private") → Activity.
- **Phone:** one column in that job order (CSS `order` on the `.o-*` classes). **Desktop:** work left (reason, action, photos, notes, finish), place, report and activity right (sticky).
- **States shown:**
  1. In progress, leader: Add after photo; Submit disabled "Add an after photo first. 2 of 3 items done."; Can't finish this job?
  2. Assigned: On my way.
  3. Arrived, no before photo: Take the before photo; Start work disabled with its reason.
  4. In progress, member: note that only the leader submits; **Tell Omar it's ready** instead of Submit; no Can't finish.
  5. Sent back: red reason box on top with the Reassessment · suggestion; step 4 reads **Rework** (red); Add a new after photo; Submit disabled.
  6. Waiting for check: no main action; what happens next; Add a note.
  7. View only: every action visible but `aria-disabled` with the lock reason.
  8. Error toast: "The after photo didn't upload. Check your signal and try again." + Try again.
  9. Can't finish this job? dialog (leader): 4 reasons (belongs to another department, needs equipment or another team, blocked by weather or access, not safe to work), note, Return the job (status becomes Returned), Cancel.

### crew-Crew
- **Sections:** page head (crew name, department, city, leader, head count) → Leader and members (avatar, Leader tag, role, **what each is on now** as a status chip + work-order code + title, or "No job right now", Call) → Vehicle (kind, plate) → Supervisor (Call, Email).
- **States:** main; not in a crew yet (empty state + Refresh).

### crew-Profile
- **Sections:** profile header (initials, name, role, city · crew · department) → Your details (full name, email with Verified, phone, Save changes) → Security (Change password, Passkeys: Face ID or fingerprint, Add a passkey) → Sign out.
- **States:** team leader. A team member sees the same page with the role "Team member".

### staff-StaffProfile
- The same body as crew-Profile, inside the existing teal staff sidebar (Operations console: Check work, Operations map, Team tasks, SLA & orders, Archive, Public map; the user card at the bottom is the current page). The phone version uses the top bar with the menu button.
- **States:** supervisor. Reviewers and managers get the same page; only the role chip, line and their sidebar items change.

## Arabic RTL
`crew-Today-390-ar.html` and `crew-Task-390-ar.html`: `<html lang="ar" dir="rtl">`, same classes. The logo, work-order codes, report numbers, plates and phone numbers stay left to right (`<bdi class="ltr" dir="ltr">`; inputs for email and phone have `dir="ltr"`). The back arrow flips (`.icon--flip`). Font stack falls back to Noto Sans Arabic / Segoe UI / Tahoma for Arabic.

## Data used
Only fields from the brief, filled from `shared/sample-work.js` (Roads Crew 4, Omar Haddad, Khaled Al-Momani, Yousef Bani Hani, Eng. Rana Al-Khatib, Asphalt patch truck · 24-61873, work orders WO-2026-0079 to 0121). The repo's "Normal" priority is shown as **Medium**. Emails and phone numbers are sample values.
