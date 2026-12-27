using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>A small finished city: one department that fixes one category, a crew, the people who work with it, and an SLA.</summary>
public sealed record World(
    Municipality City, Category Category, Department Department, Team Team,
    AppUser Resident, AppUser Reviewer, AppUser Leader, AppUser Member, AppUser Supervisor, AppUser Manager);

/// <summary>
/// Base class for service tests. The real services are built with the real repositories (the same modules the web app uses),
/// on the test's rolled-back transaction, with a clock the test controls.
/// </summary>
public abstract class ServiceTest : RepositoryTest
{
    protected FixedClock Clock { get; } = new(new DateTime(2098, 3, 10, 8, 0, 0, DateTimeKind.Utc));

    /// <summary>The AI service of every service test: switched off until a test gives it an answer.</summary>
    protected FakeAiClient Ai { get; } = new();

    /// <summary>Photos of a service test stay in memory.</summary>
    protected FakePhotoStorage Photos { get; } = new();

    /// <summary>What open pages would hear.</summary>
    protected FakeLiveSignals Live { get; } = new();

    private ServiceProvider? provider;

    /// <summary>One scope = one request. Services resolved from it share one database context.</summary>
    protected IServiceProvider Services => provider ??= BuildProvider(null);

    private readonly List<ServiceProvider> signedIn = [];

    /// <summary>The services as this person has them after signing in: the city filter counts, on the same test data.</summary>
    protected IServiceProvider SignedIn(AppUser person)
    {
        signedIn.Add(BuildProvider(new FakeCurrentUser(person.MunicipalityId, person.Role, person.Id)));
        return signedIn[^1];
    }

    /// <summary>The super admin, working in this city.</summary>
    protected IServiceProvider SignedInTo(AppUser person, int cityId)
    {
        signedIn.Add(BuildProvider(new FakeCurrentUser(cityId, person.Role, person.Id)));
        return signedIn[^1];
    }

    private ServiceProvider BuildProvider(FakeCurrentUser? person)
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        services.AddSingleton(As(person));                 // one context for the whole test; without a signed-in user it sees every city
        new RepositoryModule().Register(services, configuration);
        new ServiceModule().Register(services, configuration);
        services.AddSingleton<TimeProvider>(Clock);        // the last registration wins
        services.AddSingleton<RoadNa.Web.Services.Ai.IAiClient>(Ai); // never call a real AI service from a test
        services.AddSingleton<RoadNa.Web.Services.Auth.ICurrentUser>(person ?? new FakeCurrentUser()); // nobody signed in unless a test says so (AddMoreServices)
        services.AddSingleton<RoadNa.Web.Services.Uploads.IPhotoStorage>(Photos);
        services.AddSingleton<RoadNa.Web.Services.Live.ILiveSignals>(Live);
        AddMoreServices(services);
        return services.BuildServiceProvider();
    }

    /// <summary>A test class that needs more than the report-flow services (for example ASP.NET Identity) adds them here.</summary>
    protected virtual void AddMoreServices(IServiceCollection services) { }

    protected T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    /// <summary>
    /// Changes data through the same context the services use, so what they have already loaded stays in step
    /// (a second context would change the database behind their back and they would still see the old values).
    /// </summary>
    protected async Task ChangeAsync(Action<ApplicationDbContext> change)
    {
        var db = Get<ApplicationDbContext>();
        change(db);
        await db.SaveChangesAsync();
    }

    /// <summary>Reads with a fresh context so the test sees what really reached the database.</summary>
    protected ApplicationDbContext Fresh() => As();

    protected async Task<World> SetUpWorldAsync(string cityCode = "TA", int fixHours = 48, int respondHours = 4)
    {
        var city = await AddCityAsync(cityCode, live: true);   // reports are only taken in an open city
        var category = await AddCategoryAsync();
        var department = await AddDepartmentAsync(city);
        var resident = await AddUserAsync(city);
        var reviewer = await AddUserAsync(city, Statuses.AppUserRole.Reviewer);
        var leader = await AddUserAsync(city, Statuses.AppUserRole.TeamLeader);
        var member = await AddUserAsync(city, Statuses.AppUserRole.TeamMember);
        var supervisor = await AddUserAsync(city, Statuses.AppUserRole.Supervisor);
        var manager = await AddUserAsync(city, Statuses.AppUserRole.Manager);
        var team = await AddTeamAsync(department, leader, supervisor);

        await using var db = As();
        db.DepartmentCategories.Add(new DepartmentCategory { MunicipalityId = city.Id, CategoryId = category.Id, DepartmentId = department.Id });
        db.TeamMembers.Add(new TeamMember { TeamId = team.Id, UserId = member.Id });
        db.SlaTargets.Add(new SlaTarget { MunicipalityId = city.Id, Priority = Statuses.ReportPriority.Medium, FixHours = (short)fixHours, RespondHours = (short)respondHours });
        db.SlaTargets.Add(new SlaTarget { MunicipalityId = city.Id, Priority = Statuses.ReportPriority.Low, FixHours = (short)fixHours, RespondHours = (short)respondHours });
        db.SlaTargets.Add(new SlaTarget { MunicipalityId = city.Id, Priority = Statuses.ReportPriority.High, FixHours = (short)fixHours, RespondHours = (short)respondHours });
        await db.SaveChangesAsync();
        return new World(city, category, department, team, resident, reviewer, leader, member, supervisor, manager);
    }

    /// <summary>A square border around a place, two tenths of a degree wide unless told otherwise.</summary>
    protected static NetTopologySuite.Geometries.Geometry Square(double lat = 32, double lng = 36, double half = 0.1) =>
        RoadNa.Web.Services.Cities.CityBorder.Read(FormattableString.Invariant(
            $"{{\"type\":\"Polygon\",\"coordinates\":[[[{lng - half},{lat - half}],[{lng + half},{lat - half}],[{lng + half},{lat + half}],[{lng - half},{lat + half}],[{lng - half},{lat - half}]]]}}")).Value;

    /// <summary>A report as the wizard sends it: sent from the spot (fresh, accurate GPS) with a photo.</summary>
    protected NewReport Spot(string title, string description, decimal lat, decimal lng, int? categoryId = null,
        string? address = null, IReadOnlyCollection<string>? flags = null, IReadOnlyCollection<string>? photoUrls = null,
        int accuracy = 12, DateTime? takenAt = null) =>
        new(title, description, lat, lng, categoryId, address, flags, photoUrls ?? ["/uploads/a.jpg"], accuracy, takenAt ?? Clock.GetUtcNow().UtcDateTime);

    /// <summary>A resident reports and a reviewer assigns the report to the crew. Returns the report id and the work order id.</summary>
    protected async Task<(int ReportId, int OrderId)> AssignedJobAsync(World w, decimal lat = 32.5568m, string title = "Deep pothole on Al-Nuzha street")
    {
        var report = (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, "The hole is growing.", lat, 35.8469m, w.Category.Id))).Value;
        var order = (await Get<IReviewService>().AssignAsync(report.Id, w.Reviewer.Id)).Value.Order!;
        return (report.Id, order.Id);
    }

    /// <summary>The crew does the whole job (on my way to submitted), taking the given hours on site.</summary>
    protected async Task SubmitJobAsync(World w, int orderId, double hoursOnSite = 2)
    {
        var work = Get<IWorkOrderService>();
        Assert.True((await work.OnMyWayAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await work.ArrivedAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await work.AddPhotoAsync(orderId, w.Member.Id, Statuses.WorkPhotoKind.Before, "/uploads/before.jpg")).Succeeded);
        Assert.True((await work.StartWorkAsync(orderId, w.Leader.Id)).Succeeded);
        Clock.Advance(TimeSpan.FromHours(hoursOnSite));
        Assert.True((await work.AddPhotoAsync(orderId, w.Member.Id, Statuses.WorkPhotoKind.After, "/uploads/after.jpg")).Succeeded);
        Assert.True((await work.SubmitAsync(orderId, w.Leader.Id)).Succeeded);
    }

    protected override Task DisposeAsyncCore() { provider?.Dispose(); signedIn.ForEach(p => p.Dispose()); return Task.CompletedTask; }
}
