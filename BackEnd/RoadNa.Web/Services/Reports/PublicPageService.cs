using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Services.Reports;

/// <summary>The city a public page is about: the visitor's own city when signed in, otherwise the first live city.</summary>
public sealed record PublicCity(int Id, string Name, string ShortName, string Code);

/// <summary>The public map: the city's open reports and recent fixes, and the categories they use.</summary>
public sealed record PublicMapPage(PublicCity? City, IReadOnlyList<PublicReportRow> Reports, IReadOnlyList<string> Categories, ViewerMarks Viewer, DateTime Now);

/// <summary>A city on the home page's road: its short name, and whether it already works on RoadNa.</summary>
public sealed record CityStop(string Name, bool Live);

/// <summary>One kind of problem, the department that fixes it in this city, and the truck that department drives. Null when the city has not decided yet.</summary>
public sealed record ProblemKind(string Name, string? Department, string? Vehicle);

/// <summary>The reports of one public status (Received, In progress or Fixed), newest first.</summary>
public sealed record StatusGroup(string Key, string Label, IReadOnlyList<PublicReportRow> Reports);

/// <summary>The live parts of the landing page. Lists may be empty: the page then shows a plain note instead of examples.</summary>
public sealed record LandingPage(
    PublicCity? City, PublicFigures Figures, int Year, IReadOnlyList<StatusGroup> Near,
    IReadOnlyList<PublicQuote> Quotes, PublicProposal? Proposal, PublicFixPhotos? Photos, IReadOnlyList<ProblemKind> Kinds, IReadOnlyList<CityStop> Cities, DateTime Now);

public interface IPublicPageService
{
    /// <summary><paramref name="municipalityId"/> is the signed-in person's city, or null for a visitor and the super admin.</summary>
    /// <summary>The city's open reports and its newest repairs. With a viewer, also which of them that resident sent or already said "Me too" to.</summary>
    Task<PublicMapPage> GetMapAsync(int? municipalityId, int? viewerId = null);
    Task<LandingPage> GetLandingAsync(int? municipalityId, int? viewerId = null);
}

public sealed class PublicPageService(IPublicRepository pages, IMunicipalityRepository cities, IRepository<Category> categories, TimeProvider clock) : IPublicPageService
{
    /// <summary>Fixed reports stay on the public map this long, so neighbours see the repair, then they move to the archive.</summary>
    public const int FixedDaysOnMap = 30;
    private const int MapLimit = 300;
    private const int NearLimit = 4;

    public async Task<PublicMapPage> GetMapAsync(int? municipalityId, int? viewerId = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var city = await CityAsync(municipalityId);
        if (city is null) return new PublicMapPage(null, [], [], ViewerMarks.None, now);
        var reports = await pages.ListReportsAsync(city.Id, now.AddDays(-FixedDaysOnMap), MapLimit);
        return new PublicMapPage(city, reports, reports.Select(r => r.Category).Distinct().Order().ToList(),
            viewerId is int viewer ? await pages.GetViewerMarksAsync(city.Id, viewer) : ViewerMarks.None, now);
    }

    public async Task<LandingPage> GetLandingAsync(int? municipalityId, int? viewerId = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var local = AmmanTime.ToLocal(now);
        var city = await CityAsync(municipalityId);
        var kinds = await KindsAsync(city?.Id);
        // The road on the page runs from the north of Jordan to the south.
        var road = (await cities.ListAsync()).OrderByDescending(c => CityCenters.Latitude(c.Code)).ThenBy(c => c.Id)
            .Select(c => new CityStop(ShortName(c), c.Status == Statuses.MunicipalityLive)).ToList();
        if (city is null) return new LandingPage(null, new PublicFigures(0, null, null, 0), local.Year, [], [], null, null, kinds, road, now);

        // "This year" starts on 1 January in Jordan, not in UTC.
        var yearStart = AmmanTime.ToUtc(new DateTime(local.Year, 1, 1));
        var reports = await pages.ListReportsAsync(city.Id, now.AddDays(-FixedDaysOnMap), MapLimit);
        return new LandingPage(
            city,
            await pages.GetFiguresAsync(city.Id, yearStart),
            local.Year,
            Near: Near(reports),
            Quotes: await pages.ListQuotesAsync(city.Id, 3),
            Proposal: await pages.GetOpenProposalAsync(city.Id, now, viewerId),
            Photos: await pages.GetLatestFixPhotosAsync(city.Id),
            Kinds: kinds,
            Cities: road,
            now);
    }

    // The same reports as the public map, split by the three words the public sees.
    private static List<StatusGroup> Near(List<PublicReportRow> reports) =>
        reports.GroupBy(r => PublicText.Status(r.Stage))
            .OrderByDescending(g => ReportStatus.Of(g.First().Stage).Step)
            .Select(g => new StatusGroup(g.Key.Key, g.Key.Label, g.OrderByDescending(r => r.ClosedAt ?? r.CreatedAt).Take(NearLimit).ToList()))
            .ToList();

    private async Task<List<ProblemKind>> KindsAsync(int? cityId)
    {
        var departments = cityId is int id ? await pages.ListDepartmentsAsync(id) : [];
        return (await categories.ListAsync()).OrderBy(c => c.Id).Select(c =>
        {
            var department = departments.GetValueOrDefault(c.Id);
            var vehicle = department is null ? null : CrewText.Vehicle(LiveMapService.DefaultVehicle(LiveMapService.KindOf(department))).Name;
            return new ProblemKind(c.Name, department, vehicle);
        }).ToList();
    }

    private async Task<PublicCity?> CityAsync(int? municipalityId)
    {
        var all = await cities.ListAsync();
        var city = all.FirstOrDefault(c => c.Id == municipalityId)
            ?? all.Where(c => c.Status == Statuses.MunicipalityLive).OrderBy(c => c.Id).FirstOrDefault()
            ?? all.OrderBy(c => c.Id).FirstOrDefault();
        return city is null ? null : new PublicCity(city.Id, city.Name, ShortName(city), city.Code);
    }

    // "Greater Irbid Municipality" is "Irbid" in a sentence, and "Aqaba (ASEZA)" is "Aqaba".
    private static string ShortName(Municipality city) =>
        city.Name.Split('(')[0].Replace("Greater ", "").Replace(" Municipality", "").Trim();
}
