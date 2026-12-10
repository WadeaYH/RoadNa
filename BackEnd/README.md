# BackEnd

## RoadNa.Web (ASP.NET Core MVC, .NET 10)

The project serves every screen from Areas and shared layouts, loads its settings from `.env`, and has the whole database (46 tables and 7 views, EF Core on SQL Server). There is no real sign-in yet and the screens still show sample data.

The shape follows the TenderSystem project: one **Area per role**, each with `Controllers`, `Models` and `Views`; shared layouts and partials in `Views/Shared`; the assets in `wwwroot/css|js|lib|images|data|fonts`.

## Setup (first time)

1. Copy `RoadNa.Web/.env.example` to `RoadNa.Web/.env` and fill in your values. `.env` is ignored by git.
2. Run the site (below). In Development it applies the migrations and adds the 12 cities by itself.
3. Open `/health`. It shows `"status":"ok"` and the number of cities when the database is connected.

Open `RoadNa.slnx` (repo root) in Visual Studio, or run:

```
dotnet run --project BackEnd/RoadNa.Web --urls http://localhost:5180
```

## Structure (`RoadNa.Web/`)

| Folder | What goes there |
| --- | --- |
| `Areas/Admin` | Staff screens (reviewer, supervisor, manager, super admin): 14 pages. `Controllers/`, `Models/`, `Views/<Page>/Index.cshtml`. |
| `Areas/Resident` | Resident screens: 9 pages. |
| `Areas/Team` | Field team screens: 2 pages. |
| `Areas/_ViewImports.cshtml` | Imports for all area views. Each area has `Views/_ViewStart.cshtml` that picks its layout. |
| `Controllers` | Screens outside the areas: `Account` (sign-in, register, recovery), `Public` (landing, public map, help), `Home` (`/`, `/directory`, `/not-found`), `Health`. |
| `Views` | Views for those controllers, plus `Shared/`. |
| `Views/Shared` | `_Layout` (base page), `_AdminLayout`, `_ResidentLayout`, `_TeamLayout`, `_AccountLayout`, `_PublicLayout`, `_MapLayout`, `_Icons` (one SVG sprite). |
| `Views/Shared/Sidebars` | `_AdminSidebar`, `_ResidentTopBar`, `_ResidentTabs`. The highlighted link comes from `ViewData["Active"]`. |
| `Models`, `ViewModels` | View models (empty so far; each page gets one when it gets real data). |
| `Repositories` | One interface + EF class per table group (`IReportRepository`, `IWorkOrderRepository`, ...), a generic `IRepository<T>` for the simple tables, and `IUnitOfWork` (save once, or run several saves as one transaction). Only repositories touch the `DbContext`. |
| `Services` | The business rules. `Auth` (sign-in, passkeys), `Reports` (create, review, assign, neighbour activity), `Work` (crew steps, supervisor check, escalation, deadlines, SLA dates), `Community` (proposals and votes), `Volunteers` (policy, ads, offers), `Finance`, `Figures` (SLA targets, dashboard), `Fleet` (vehicles, live positions), `Notifications`, `Ai` (AI client with keyword fallback, staff assistant), `Uploads` (photo storage), `Common` (`Result`, history). Controllers call a service and show its `Result`. Each service group is registered in its own `...Module`. |
| `Data/Entities` | One class per table (46), matching [../DataBase](../DataBase/). |
| `Data/Configurations` | How each entity maps to its table: snake_case names, CHECK lists, unique and filtered indexes, foreign keys. Found automatically. |
| `Data/DbSets` | The `ApplicationDbContext` sets, one partial file per table group. |
| `Data/Views` | Read-only rows for the SQL views (department money, work order due date, team status, volunteer places, report closed time). |
| `Data/Seed` | Startup data (the 12 cities). Safe to run again. |
| `Migrations` | Nine migrations: `InitialMunicipality`, one per table group, and `SqlViews`. Add one with `dotnet ef migrations add <Name>` inside `RoadNa.Web`. |
| `Infrastructure` | `IFeatureModule`, `Statuses.cs` and `Statuses.Values.cs` (every allowed status word as a constant), `SlugifyParameterTransformer`, `Options/` (the `.env` values as typed options). |
| `Services` | Business logic, one folder per feature (`Health` so far). |
| `wwwroot` | `css/` (shared files; page CSS in `css/<area>/`), `js/` (shared; page JS in `js/<area>/`; `js/data/` is the sample data; `js/cityworld/` the 3D engine), `lib/` (Leaflet, MapLibre, Three.js), `images/`, `fonts/`, `data/buildings/` (map footprints), `database/` (the database design site). |

### Addresses
Each page is a controller with an `Index` action; the address is lowercase and dashed: `Areas/Admin/Controllers/CheckWorkController` answers `/admin/check-work`. `/admin`, `/resident` and `/team` open their front pages (dashboard, home, tasks). The routes are set in `Program.cs`.

### Adding a screen
1. Controller in `Areas/<Area>/Controllers/<Name>Controller.cs` with `[Area("<Area>")]` and `Index()`.
2. View in `Areas/<Area>/Views/<Name>/Index.cshtml`. Set `ViewData["Title"]`, `["Description"]`, `["BodyClass"]`, `["Active"]` (sidebar item), fill `@section Styles` and `@section Scripts`.
3. Put its CSS in `wwwroot/css/<area>/` and JS in `wwwroot/js/<area>/`.

Tag helpers are off on purpose while the screens are a preview (the form and select helpers add tokens and re-encode text). Turn them on in a view with `@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers` when it becomes a real form.

`.env` keys: `DB_CONNECTION`, `PUBLIC_URL`, `UPLOAD_*`, `AI_SERVICE_*`, `SMTP_*` and `SEED_*`. A real environment variable wins over the file.

### The static frontend
`FrontEnd/` is still the clickable design reference and runs on its own. It is no longer copied into this project: the old export script is in `FrontEnd/archive/tools/export-mvc.mjs` and would overwrite the views, so do not run it. Change screens here.

## Next
1. **Sign-in:** ASP.NET Core Identity instead of the preview role picker (`wwwroot/js/access.js` becomes `[Authorize(Roles = ...)]`).
2. **City scoping:** the signed-in user's municipality as a claim, with EF Core global query filters, instead of `wwwroot/js/tenants.js`.
3. **Data:** replace the sample data files (`wwwroot/js/data/*.js`) with services and view models, screen by screen.

What each screen expects is described in [../FrontEnd/README.md](../FrontEnd/README.md).

## Tests (`RoadNa.Tests/`)

xUnit integration tests that run against a real SQL Server database called `RoadNa_Tests` (created and migrated on the first run; every test is rolled back). Run them with:

```
dotnet test BackEnd/RoadNa.Tests
```

To use another SQL Server, set the `TEST_DB_CONNECTION` environment variable.
