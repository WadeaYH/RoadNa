using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Reports;

/// <summary>The city a public page is about: the visitor's own city when signed in, otherwise the first live city.</summary>
public sealed record PublicCity(int Id, string Name, string ShortName);

/// <summary>The public map: the city's open reports and recent fixes, and the categories they use.</summary>
public sealed record PublicMapPage(PublicCity? City, IReadOnlyList<PublicReportRow> Reports, IReadOnlyList<string> Categories, DateTime Now);

/// <summary>The live parts of the landing page. Lists may be empty: the page then shows a plain note instead of examples.</summary>
public sealed record LandingPage(
    PublicCity? City, PublicFigures Figures, int Year, IReadOnlyList<PublicReportRow> Recent, IReadOnlyList<PublicReportRow> Fixed,
    IReadOnlyList<PublicQuote> Quotes, PublicProposal? Proposal, PublicFixPhotos? Photos, IReadOnlyList<string> Categories, DateTime Now);

public interface IPublicPageService
{
    /// <summary><paramref name="municipalityId"/> is the signed-in person's city, or null for a visitor and the super admin.</summary>
    Task<PublicMapPage> GetMapAsync(int? municipalityId);
    Task<LandingPage> GetLandingAsync(int? municipalityId);
}

public sealed class PublicPageService(IPublicRepository pages, IMunicipalityRepository cities, IRepository<Category> categories, TimeProvider clock) : IPublicPageService
{
    /// <summary>Fixed reports stay on the public map this long, so neighbours see the repair, then they move to the archive.</summary>
    public const int FixedDaysOnMap = 30;
    private const int MapLimit = 300;

    public async Task<PublicMapPage> GetMapAsync(int? municipalityId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var city = await CityAsync(municipalityId);
        if (city is null) return new PublicMapPage(null, [], [], now);
        var reports = await pages.ListReportsAsync(city.Id, now.AddDays(-FixedDaysOnMap), MapLimit);
        return new PublicMapPage(city, reports, reports.Select(r => r.Category).Distinct().Order().ToList(), now);
    }

    public async Task<LandingPage> GetLandingAsync(int? municipalityId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var local = AmmanTime.ToLocal(now);
        var city = await CityAsync(municipalityId);
        var kinds = (await categories.ListAsync()).Select(c => c.Name).Order().ToList();
        if (city is null) return new LandingPage(null, new PublicFigures(0, null, null, 0), local.Year, [], [], [], null, null, kinds, now);

        // "This year" starts on 1 January in Jordan, not in UTC.
        var yearStart = AmmanTime.ToUtc(new DateTime(local.Year, 1, 1));
        var reports = await pages.ListReportsAsync(city.Id, now.AddDays(-FixedDaysOnMap), MapLimit);
        return new LandingPage(
            city,
            await pages.GetFiguresAsync(city.Id, yearStart),
            local.Year,
            Recent: reports.Take(3).ToList(),
            Fixed: reports.Where(r => r.ClosedAt is not null).OrderByDescending(r => r.ClosedAt).Take(6).ToList(),
            Quotes: await pages.ListQuotesAsync(city.Id, 3),
            Proposal: await pages.GetOpenProposalAsync(city.Id, now),
            Photos: await pages.GetLatestFixPhotosAsync(city.Id),
            Categories: kinds,
            now);
    }

    private async Task<PublicCity?> CityAsync(int? municipalityId)
    {
        var all = await cities.ListAsync();
        var city = all.FirstOrDefault(c => c.Id == municipalityId)
            ?? all.Where(c => c.Status == Statuses.MunicipalityLive).OrderBy(c => c.Id).FirstOrDefault()
            ?? all.OrderBy(c => c.Id).FirstOrDefault();
        return city is null ? null : new PublicCity(city.Id, city.Name, ShortName(city));
    }

    // "Greater Irbid Municipality" is "Irbid" in a sentence.
    private static string ShortName(Municipality city) =>
        city.Name.Replace("Greater ", "").Replace(" Municipality", "").Trim();
}
