using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Services.Reports;

/// <summary>The city a public page is about: the visitor's own city when signed in, otherwise the first live city.</summary>
public sealed record PublicCity(int Id, string Name, string ShortName, string Code, string Center);

/// <summary>The public map: the city's open reports and recent fixes, and the categories they use.</summary>
/// <summary><see cref="Reports"/> are the map's pins (every report that matches); <see cref="Rows"/> is one page of them for the list.</summary>
public sealed record PublicMapPage(PublicCity? City, IReadOnlyList<PublicReportRow> Reports, Paged<PublicReportRow> Rows, IReadOnlyList<string> Categories,
    ViewerMarks Viewer, DateTime Now, string? OnlyFixedLeftOut = null);

/// <summary>What the visitor asked for on the public map. Status: null for all, "submitted", "progress" or "resolved". Sort: null for newest, or "votes".</summary>
public sealed record MapQuery(string? Status = null, string? Category = null, string? Words = null, string? Sort = null, int Page = 1);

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
    /// <summary>The city's open reports and its newest repairs. With a viewer, also which of them that resident sent or already said "Me too" to.</summary>
    Task<PublicMapPage> GetMapAsync(int? municipalityId, int? viewerId = null, MapQuery? query = null);
    Task<LandingPage> GetLandingAsync(int? municipalityId, int? viewerId = null);
    /// <summary>A photo of a repair that everybody may see, or null. Asked for every time the photo is opened.</summary>
    Task<(Stream Content, string ContentType)?> OpenFixPhotoAsync(int photoId);
}

public sealed class PublicPageService(IPublicRepository pages, IMunicipalityRepository cities, IRepository<Category> categories, ICityMapService maps, IPhotoStorage storage, TimeProvider clock) : IPublicPageService
{
    private const int NearLimit = 4;

    public async Task<PublicMapPage> GetMapAsync(int? municipalityId, int? viewerId = null, MapQuery? query = null)
    {
        query ??= new MapQuery();
        var now = clock.GetUtcNow().UtcDateTime;
        var city = await CityAsync(municipalityId);
        if (city is null) return new PublicMapPage(null, [], new Paged<PublicReportRow>([], 0, 1, Paging.Rows), [], ViewerMarks.None, now);

        var since = now.AddDays(-MapRules.FixedDays);
        var filter = new MapFilter(
            query.Status is "submitted" or "progress" or "resolved" ? Stages.Where(s => PublicText.Status(s).Key == query.Status).ToList() : null,
            string.IsNullOrWhiteSpace(query.Category) ? null : query.Category,
            PagedQuery.Words(query.Words)?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(6).ToList(),
            query.Sort == "votes");
        var pins = await pages.ListReportsAsync(city.Id, since, MapRules.Pins, filter);
        var rows = await pages.PageReportsAsync(city.Id, since, filter, query.Page, Paging.Rows);
        var note = rows.Total <= pins.Count ? null
            : MapRules.OnlyFixedLeftOut(pins.Count, rows.Total, await pages.CountOpenAsync(city.Id, since, filter),
                pins.Count(r => r.Stage != Statuses.ReportStage.Closed));
        return new PublicMapPage(city, pins, rows,
            await pages.ListMapKindsAsync(city.Id, since),
            viewerId is int viewer ? await pages.GetViewerMarksAsync(city.Id, viewer) : ViewerMarks.None, now, note);
    }

    private static readonly string[] Stages = [.. Statuses.OpenReportStages, Statuses.ReportStage.Closed];

    public async Task<LandingPage> GetLandingAsync(int? municipalityId, int? viewerId = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var local = AmmanTime.ToLocal(now);
        var city = await CityAsync(municipalityId);
        var kinds = await KindsAsync(city?.Id);
        // The road on the page runs from the north of Jordan to the south.
        var centers = await maps.CentersAsync();
        var road = (await cities.ListAsync()).OrderByDescending(c => centers[c.Id].Lat).ThenBy(c => c.Id)
            .Select(c => new CityStop(ShortName(c), c.Status == Statuses.MunicipalityLive)).ToList();
        if (city is null) return new LandingPage(null, new PublicFigures(0, null, null, 0), local.Year, [], [], null, null, kinds, road, now);

        // "This year" starts on 1 January in Jordan, not in UTC.
        var yearStart = AmmanTime.ToUtc(new DateTime(local.Year, 1, 1));
        var reports = await pages.ListReportsAsync(city.Id, now.AddDays(-MapRules.FixedDays), MapRules.Pins);
        return new LandingPage(
            city,
            await pages.GetFiguresAsync(city.Id, yearStart),
            local.Year,
            Near: Near(reports),
            Quotes: await pages.ListQuotesAsync(city.Id, 3),
            Proposal: await pages.GetOpenProposalAsync(city.Id, now, viewerId),
            Photos: (await pages.ListFixPhotosAsync(city.Id, 5)).FirstOrDefault(p => storage.Has(p.BeforeFile) && storage.Has(p.AfterFile)),
            Kinds: kinds,
            Cities: road,
            now);
    }

    public async Task<(Stream Content, string ContentType)?> OpenFixPhotoAsync(int photoId) =>
        await pages.FindPublicPhotoAsync(photoId) is { } url ? storage.Open(url[PhotoStorage.UrlPrefix.Length..]) : null;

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
        return city is null ? null : new PublicCity(city.Id, city.Name, ShortName(city), city.Code, await maps.CenterAsync(city.Id));
    }

    // "Greater Irbid Municipality" is "Irbid" in a sentence, and "Aqaba (ASEZA)" is "Aqaba".
    public static string ShortName(Municipality city) =>
        city.Name.Split('(')[0].Replace("Greater ", "").Replace(" Municipality", "").Trim();
}
