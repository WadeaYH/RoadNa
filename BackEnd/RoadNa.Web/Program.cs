using DotNetEnv;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Seed;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;

// RoadNa JO, ASP.NET Core MVC. Every screen is still a Razor view that the controllers just choose;
// now the project also has its settings (.env) and its database (EF Core on SQL Server).

// 1) Load the .env file. It sits next to this file; parent folders are searched too, so it works from
//    Visual Studio, `dotnet run` and `dotnet ef`. .env is NOT committed: copy .env.example to .env.
//    NoClobber: a real environment variable (a server, your shell) wins over the file.
Env.NoClobber().TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// 2) Database (SQL Server + EF Core). Classes are in Data/Entities, their mapping in Data/Configurations.
var connectionString = Env.GetString("DB_CONNECTION")
    ?? builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "DB_CONNECTION is missing. Copy .env.example to .env and set your SQL Server connection string.");

builder.Services.AddDbContext<ApplicationDbContext>(options => options
    .UseSqlServer(connectionString, sql => sql.UseNetTopologySuite())
    // A child table (report_photo) points at a filtered parent (report). That is intended: the city filter applies to the parent.
    .ConfigureWarnings(w => w.Ignore(
        CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning,
        CoreEventId.MappedEntityTypeIgnoredWarning)));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// 3) Settings from .env (public URL, uploads, AI service, email, test accounts) as injectable options.
builder.Services.AddAppOptionsFromEnv();

// 4) MVC, and every feature's own services (each class that implements IFeatureModule).
// Addresses stay lowercase and dashed (/admin/check-work); controller names are CheckWork (see SlugifyParameterTransformer).
builder.Services.AddRouting(options => options.ConstraintMap["slugify"] = typeof(SlugifyParameterTransformer));
// Every POST must carry the anti-forgery token (forms add it by themselves; the passkey scripts send it in a header).
// The super admin may only look inside a city (SuperAdminViewOnlyFilter refuses every change there).
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<SuperAdminViewOnlyFilter>();
});
builder.Services.AddFeatureModules(builder.Configuration);

var app = builder.Build();

// 5) Database setup at startup.
//    Development: apply pending migrations automatically (no need to run `dotnet ef database update`),
//    then add the starting data (cities, categories, departments...) with the seeders in Data/Seed.
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (app.Environment.IsDevelopment())
        {
            await db.Database.MigrateAsync();
            await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().RunAsync();
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Database setup failed. Check DB_CONNECTION in .env and that SQL Server is running.");
        throw;
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

// Unknown addresses show the RoadNa "page not found" screen.
app.UseStatusCodePagesWithReExecute("/not-found");

// Map data the browser asks for that ASP.NET does not know by default.
var types = new FileExtensionContentTypeProvider();
types.Mappings[".geojson"] = "application/geo+json";
types.Mappings[".webmanifest"] = "application/manifest+json";
app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = types });

app.UseRouting();

// Who is it (the sign-in cookie), then may they open this page ([Authorize] on the controllers).
app.UseAuthentication();
app.UseAuthorization();

// The three role areas first: /admin/dashboard, /resident/home, /team/tasks. Each prefix opens its own front page.
app.MapAreaControllerRoute(name: "admin", areaName: "Admin",
    pattern: "admin/{controller:slugify=Dashboard}/{action:slugify=Index}/{id?}");
app.MapAreaControllerRoute(name: "resident", areaName: "Resident",
    pattern: "resident/{controller:slugify=Home}/{action:slugify=Index}/{id?}");
app.MapAreaControllerRoute(name: "team", areaName: "Team",
    pattern: "team/{controller:slugify=Tasks}/{action:slugify=Index}/{id?}");

// Everything else: /account/login, /public/help ... ("/", "/directory" and "/health" are set on their controllers).
app.MapControllerRoute(name: "default", pattern: "{controller:slugify}/{action:slugify=Index}/{id?}");

app.Run();
