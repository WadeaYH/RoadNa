# BackEnd

## RoadNa.Web (ASP.NET Core MVC, .NET 10)

The project serves every screen from Areas and shared layouts, loads its settings from `.env`, and has the whole database (71 tables and 7 views, EF Core on SQL Server). People sign in with a password or a passkey (ASP.NET Core Identity), and the screens show the data of the database. Each city sees only its own rows: EF Core global query filters keep them apart.

The shape follows the TenderSystem project: one **Area per role**, each with `Controllers`, `ViewModels` and `Views`; shared layouts and partials in `Views/Shared`; the assets in `wwwroot/css|js|lib|images|data|fonts`.

## Setup (first time)

1. Copy `RoadNa.Web/.env.example` to `RoadNa.Web/.env` and fill in your values (the table in the main [README](../README.md#-take-it-for-a-spin) says which ones). `.env` is ignored by git.
2. Run the site (below). In Development it applies the migrations and adds the 12 cities by itself.
3. Open `/health`. It shows `"status":"ok"` and the number of cities when the database is connected.

Open `RoadNa.slnx` (repo root) in Visual Studio, or run:

```
dotnet run --project BackEnd/RoadNa.Web --urls http://localhost:5180
```

## Structure (`RoadNa.Web/`)

| Folder | What goes there |
| --- | --- |
| `Areas/Admin` | Staff screens (reviewer, supervisor, manager, super admin). `Controllers/`, `ViewModels/`, `Views/<Page>/Index.cshtml`. |
| `Areas/Resident` | Resident screens. |
| `Areas/Team` | Crew screens, made for a phone first. |
| `Areas/_ViewImports.cshtml` | Imports for all area views. Each area has `Views/_ViewStart.cshtml` that picks its layout. |
| `Controllers` | Screens outside the areas: `Account` and `SignUp` (sign-in, sign up, recovery), `Public` (landing, public map, help, about us, contact us), `Home` (`/`, `/not-found`), `Health`. |
| `Views` | Views for those controllers, plus `Shared/`. |
| `Views/Shared` | `_Layout` (base page), `_AdminLayout`, `_ResidentLayout`, `_TeamLayout`, `_AccountLayout`, `_PublicLayout`, `_MapLayout`, `_Icons` (one SVG sprite). |
| `Views/Shared/Sidebars` | `_AdminSidebar`, `_ResidentTopBar`, `_ResidentTabs`. The highlighted link comes from `ViewData["Active"]`. |
| `ViewModels` | What a page needs, ready to show. |
| `Repositories` | One interface + EF class per table group (`IReportRepository`, `IWorkOrderRepository`, ...), a generic `IRepository<T>` for the simple tables, and `IUnitOfWork` (save once, or run several saves as one transaction). Only repositories touch the `DbContext`. |
| `Services` | The business rules. `Auth` (sign-in, sign up with an email code, passkeys), `Reports` (create, review, assign, neighbour activity), `Work` (crew steps, the order of a crew's jobs, shifts, supervisor check, escalation, deadlines, SLA dates), `Community` (proposals and votes), `Volunteers` (policy, ads, invitations, offers, free days, things, suggestions), `Finance`, `Figures` (SLA targets, dashboard), `Fleet` (vehicles, live positions), `Notifications`, `Ai` (AI client with keyword fallback, staff chat), `AiCards` (the AI card about the photos of a report, the crew's sentence), `LiveRecords` (the lists the staff chat reads for a live answer), `Live` (messages to open pages, SignalR), `Contact` (the letters of Contact us), `AiDocuments`, `Briefings` (daily analysis), `ForYou`, `Cities` (setup and opening checks), `Email`, `Export` (Excel), `Health`, `Uploads` (photo storage), `Common` (`Result`, history). Controllers call a service and show its `Result`. Each service group is registered in its own `...Module`. |
| `Data/Entities` | One class per table, matching [../DataBase](../DataBase/). |
| `Data/Configurations` | How each entity maps to its table: snake_case names, CHECK lists, unique and filtered indexes, foreign keys. Found automatically. |
| `Data/DbSets` | The `ApplicationDbContext` sets, one partial file per table group. |
| `Data/Views` | Read-only rows for the SQL views (department money, work order due date, team status, volunteer places, report closed time). |
| `Data/Seed` | Startup data (the 12 cities). Safe to run again. |
| `Migrations` | 37 migrations, from `InitialMunicipality` to `VolunteerFitCheck`. Add one with `dotnet ef migrations add <Name>` inside `RoadNa.Web`. |
| `Infrastructure` | `IFeatureModule`, `Statuses.cs` and `Statuses.Values.cs` (every allowed status word as a constant), `SlugifyParameterTransformer`, `Options/` (the `.env` values as typed options). |
| `wwwroot` | `css/` (shared files; page CSS in `css/<area>/`), `js/` (shared; page JS in `js/<area>/`; `js/cityworld/` the 3D engine), `lib/` (Leaflet, MapLibre, SignalR, Three.js), `images/`, `fonts/`, `data/buildings/` (map footprints), `database/` (the database design site). |

### Addresses
Each page is a controller with an `Index` action; the address is lowercase and dashed: `Areas/Admin/Controllers/CheckWorkController` answers `/admin/check-work`. `/admin`, `/resident` and `/team` open their front pages (dashboard, home, tasks). The routes are set in `Program.cs`.

### Adding a screen
1. Controller in `Areas/<Area>/Controllers/<Name>Controller.cs` with `[Area("<Area>")]` and `Index()`.
2. View in `Areas/<Area>/Views/<Name>/Index.cshtml`. Set `ViewData["Title"]`, `["Description"]`, `["BodyClass"]`, `["Active"]` (sidebar item), fill `@section Styles` and `@section Scripts`.
3. Put its CSS in `wwwroot/css/<area>/` and JS in `wwwroot/js/<area>/`.

Tag helpers are off on purpose (the form and select helpers add tokens and re-encode text). A form that really posts needs `data-server`, or `js/ui.js` stops it.

`.env` keys: `DB_CONNECTION`, `PUBLIC_URL`, `UPLOAD_*`, `AI_DOCUMENT_*`, `AI_SERVICE_*`, `AI_READS_VEHICLE_PHOTOS`, `SMTP_*`, `CONTACT_EMAIL_TO`, `SIGN_UP_CODE_KEY` and `SEED_*`. A real environment variable wins over the file.

- `SIGN_UP_CODE_KEY` is the secret behind the email codes of sign up. Without it nobody can create an account. With `SMTP_ENABLED=false` the code shows on the page in Development, and outside Development sign up is closed.
- `CONTACT_EMAIL_TO` is who reads the letters of the Contact us page. It needs `SMTP_ENABLED=true` too.
- `AI_READS_VEHICLE_PHOTOS` is `false`: reading a plate from a photo waits for a test with real photos.

### The static frontend
`FrontEnd/` is still the clickable design reference and runs on its own. It is no longer copied into this project: the old export script is in `FrontEnd/archive/tools/export-mvc.mjs` and would overwrite the views, so do not run it. Change screens here.

## Tests (`RoadNa.Tests/`)

xUnit integration tests that run against a real SQL Server database called `RoadNa_Tests` (created and migrated on the first run; every test is rolled back). Run them with:

```
dotnet test BackEnd/RoadNa.Tests
```

They use the SQL Server at `localhost`. For LocalDB or another server, set the `TEST_DB_CONNECTION` environment variable. Stop the website first, or the build may say that a file is locked.
