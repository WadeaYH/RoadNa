using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Services.Reports;

/// <summary>
/// The city a public page is about, and the open cities a visitor can change to. <see cref="Slug"/> is its name in the address (?city=zarqa).
/// <see cref="Own"/>: the signed-in person lives or works there.
/// </summary>
public sealed record PublicCity(int Id, string Name, string ShortName, string Code, string Center, string Slug, bool Own, IReadOnlyList<CityOption> Open)
{
    /// <summary>With one open city there is nothing to choose.</summary>
    public bool CanChange => Open.Count > 1;
}

/// <summary>An open city in the city menu.</summary>
public sealed record CityOption(string Name, string Slug, bool Own);

/// <summary>Which city the visitor asked for: in the address, and the last one they chose on this device. A signed-in person has no last one.</summary>
public sealed record CityWish(string? Asked = null, string? Remembered = null, int? Report = null);

/// <summary>The answer to "Use my location": the open cities it may be, and nothing about the place itself.</summary>
public sealed record FoundCity(IReadOnlyList<CityOption> Cities, bool Sure, string? NotOpen);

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

/// <summary>About us. <see cref="Today"/>: how many cities are open and how many are prepared, counted now.</summary>
public sealed record AboutPage(string Today);

public interface IPublicPageService
{
    Task<AboutPage> GetAboutAsync();
    /// <summary>The city's open reports and its newest repairs. With a viewer, also which of them that resident sent or already said "Me too" to.</summary>
    Task<PublicMapPage> GetMapAsync(int? municipalityId, int? viewerId = null, MapQuery? query = null, CityWish? wish = null);
    Task<LandingPage> GetLandingAsync(int? municipalityId, int? viewerId = null, CityWish? wish = null);
    /// <summary>The open city of a place. The place is used for this answer only.</summary>
    Task<FoundCity> FindCityAsync(decimal lat, decimal lng, int accuracyMeters);
    /// <summary>A photo of a repair that everybody may see, or null. Asked for every time the photo is opened.</summary>
    Task<(Stream Content, string ContentType)?> OpenFixPhotoAsync(int photoId);
}

public sealed class PublicPageService(IPublicRepository pages, IMunicipalityRepository cities, IRepository<Category> categories, ICityMapService maps, ICityFinder finder, IPhotoStorage storage, TimeProvider clock) : IPublicPageService
{
    private const int NearLimit = 4;

    public async Task<PublicMapPage> GetMapAsync(int? municipalityId, int? viewerId = null, MapQuery? query = null, CityWish? wish = null)
    {
        query ??= new MapQuery();
        var now = clock.GetUtcNow().UtcDateTime;
        var since = now.AddDays(-MapRules.FixedDays);
        var city = await CityAsync(municipalityId, wish, since);
        if (city is null) return new PublicMapPage(null, [], new Paged<PublicReportRow>([], 0, 1, Paging.Rows), [], ViewerMarks.None, now);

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

    public async Task<AboutPage> GetAboutAsync()
    {
        var all = await cities.ListAsync();
        var open = all.Where(c => c.Status == Statuses.MunicipalityLive).ToList();
        var soon = all.Count - open.Count;
        var first = open.Count switch
        {
            0 => "No city is open yet.",
            1 => $"{CityName.Short(open[0].Name)} is the first city on RoadNa.",
            _ => $"{PublicText.Word(open.Count)} cities are open on RoadNa.",
        };
        var next = soon switch { 0 => "", 1 => " One more city is prepared.", _ => $" {PublicText.Word(soon)} more cities are prepared." };
        return new AboutPage(first + next);
    }

    private static readonly string[] Stages = [.. Statuses.OpenReportStages, Statuses.ReportStage.Closed];

    public async Task<LandingPage> GetLandingAsync(int? municipalityId, int? viewerId = null, CityWish? wish = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var local = AmmanTime.ToLocal(now);
        var city = await CityAsync(municipalityId, wish, now);
        var kinds = await KindsAsync(city?.Id);
        // The road on the page runs from the north of Jordan to the south.
        var centers = await maps.CentersAsync();
        var road = (await cities.ListAsync()).OrderByDescending(c => centers[c.Id].Lat).ThenBy(c => c.Id)
            .Select(c => new CityStop(CityName.Short(c.Name), c.Status == Statuses.MunicipalityLive)).ToList();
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

    public async Task<FoundCity> FindCityAsync(decimal lat, decimal lng, int accuracyMeters)
    {
        var place = await finder.FindAsync(lat, lng, accuracyMeters);
        var slugs = CitySlug.For(await cities.ListAsync());
        return new FoundCity([.. place.Cities.Select(c => new CityOption(CityName.Short(c.Name), slugs[c.Id], Own: false))], place.Sure, place.NotOpen);
    }

    // The city in the address, then the city of the report in the address, the person's own, the last one chosen on this device, and the first open one.
    // Only an open city can be chosen, so a wrong or closed name in the address simply counts as no name.
    private async Task<PublicCity?> CityAsync(int? ownId, CityWish? wish, DateTime closedSince)
    {
        var all = (await cities.ListAsync()).OrderBy(c => c.Id).ToList();
        var slugs = CitySlug.For(all);
        var open = all.Where(c => c.Status == Statuses.MunicipalityLive).ToList();
        Municipality? Named(string? slug) => string.IsNullOrWhiteSpace(slug) ? null : open.FirstOrDefault(c => slugs[c.Id].Equals(slug.Trim(), StringComparison.OrdinalIgnoreCase));

        var city = Named(wish?.Asked);
        if (city is null && wish?.Report is int report && await pages.FindReportCityAsync(report, closedSince) is int its) city = open.FirstOrDefault(c => c.Id == its);
        city ??= all.FirstOrDefault(c => c.Id == ownId) ?? Named(wish?.Remembered) ?? open.FirstOrDefault() ?? all.FirstOrDefault();
        if (city is null) return null;
        var menu = open.OrderByDescending(c => c.Id == ownId).ThenBy(c => CityName.Short(c.Name)).Select(c => new CityOption(CityName.Short(c.Name), slugs[c.Id], c.Id == ownId)).ToList();
        return new PublicCity(city.Id, city.Name, CityName.Short(city.Name), city.Code, await maps.CenterAsync(city.Id), slugs[city.Id], city.Id == ownId, menu);
    }
}
