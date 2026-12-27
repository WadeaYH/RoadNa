using RoadNa.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>A report as anyone may see it: no reporter, no photos, no staff notes.</summary>
public sealed record PublicReportRow(
    int Id, string Reference, string Title, string Description, int CategoryId, string Category, string? Area, string? Address,
    decimal Lat, decimal Lng, string Stage, DateTime CreatedAt, DateTime? ClosedAt, int Votes, int Followers);

/// <summary>The filters of the public map: the report stages of one public status, one kind of problem, words that must all be found, and the order.</summary>
public sealed record MapFilter(IReadOnlyList<string>? Stages = null, string? Category = null, IReadOnlyList<string>? Words = null, bool MostWanted = false);

/// <summary>The reports a resident sent, and the ones they said "Me too" to.</summary>
public sealed record ViewerMarks(IReadOnlySet<int> Sent, IReadOnlySet<int> Voted)
{
    public static readonly ViewerMarks None = new(new HashSet<int>(), new HashSet<int>());
}

/// <summary>The city's figures for the landing page. A null figure means there is nothing to count yet.</summary>
public sealed record PublicFigures(int FixedThisYear, double? AverageFixDays, int? GoodRatingPercent, int Voters);

/// <summary>A resident's comment on a finished repair. The name is the first name only, or null when they keep it hidden.</summary>
public sealed record PublicQuote(string Comment, byte Stars, string? FirstName, string? Area);

/// <summary>An open question of the city, with its choices in order, and the choice this resident already made and when.</summary>
public sealed record PublicProposal(int Id, string Question, string? Details, DateTime ClosesAt, IReadOnlyList<PublicChoice> Choices, int? MyChoiceId, DateTime? MyVoteAt = null);

public sealed record PublicChoice(int Id, string Label);

/// <summary>The two photos of one finished repair that somebody ticked for the home page. The page shows only the kind of problem and the area,
/// and reaches the photos by number (/public/fix-photo/12): <see cref="BeforeFile"/> and <see cref="AfterFile"/> stay on the server.</summary>
public sealed record PublicFixPhotos(string Kind, string? Area, int BeforeId, int AfterId, string BeforeFile, string AfterFile);

/// <summary>
/// Read queries for the public screens (landing page and public map). Visitors who are not signed in have no city,
/// so every query names the city itself instead of relying on the city filter.
/// A signed-in resident may look at the public page of another open city. The city filter would hide it, so these reads look past the
/// filter (IgnoreQueryFilters), each one for the one city it names. They give back only what anyone may see, and nothing else does this.
/// </summary>
public interface IPublicRepository
{
    /// <summary>Reports the public may see: open ones, and fixed ones closed since a date, newest first. Rejected, merged and withdrawn reports never show.</summary>
    Task<List<PublicReportRow>> ListReportsAsync(int municipalityId, DateTime closedSince, int take, MapFilter? filter = null);
    /// <summary>How many of the same reports are still open.</summary>
    Task<int> CountOpenAsync(int municipalityId, DateTime closedSince, MapFilter filter);
    /// <summary>One page of the same reports, for the list beside the map.</summary>
    Task<Paged<PublicReportRow>> PageReportsAsync(int municipalityId, DateTime closedSince, MapFilter filter, int page, int size);
    /// <summary>The kinds of problem that have a report on the map, by name.</summary>
    Task<List<string>> ListMapKindsAsync(int municipalityId, DateTime closedSince);
    /// <summary>The open city a report on the public map belongs to, or null: a shared link opens the right city.</summary>
    Task<int?> FindReportCityAsync(int reportId, DateTime closedSince);
    Task<ViewerMarks> GetViewerMarksAsync(int municipalityId, int userId);
    Task<PublicFigures> GetFiguresAsync(int municipalityId, DateTime since);
    /// <summary>Comments from reporters who rated a repair 4 or 5 stars, newest first.</summary>
    Task<List<PublicQuote>> ListQuotesAsync(int municipalityId, int take);
    /// <summary>The open question that closes soonest, or null when the city asks nothing right now.</summary>
    Task<PublicProposal?> GetOpenProposalAsync(int municipalityId, DateTime now, int? viewerId);
    /// <summary>The city's repairs whose two photos are ticked for the home page, the newest repair first.</summary>
    Task<List<PublicFixPhotos>> ListFixPhotosAsync(int municipalityId, int take);
    /// <summary>The saved address of a photo everybody may see now, or null: not ticked, the report is open again, or the city is closed.</summary>
    Task<string?> FindPublicPhotoAsync(int photoId);
    /// <summary>The name of the department that fixes each category in a city, by category id.</summary>
    Task<Dictionary<int, string>> ListDepartmentsAsync(int municipalityId);
}

public sealed class PublicRepository(ApplicationDbContext db) : IPublicRepository
{
    private static readonly string[] Shown = [.. Statuses.OpenReportStages, Statuses.ReportStage.Closed];

    public async Task<List<PublicReportRow>> ListReportsAsync(int municipalityId, DateTime closedSince, int take, MapFilter? filter = null) =>
        (await Rows(municipalityId, closedSince, filter, openFirst: true).Take(take).ToListAsync()).Select(Row).ToList();

    public async Task<Paged<PublicReportRow>> PageReportsAsync(int municipalityId, DateTime closedSince, MapFilter filter, int page, int size)
    {
        var found = await Rows(municipalityId, closedSince, filter).ToPagedAsync(page, size);
        return found.With(found.Items.Select(Row).ToList());
    }

    public Task<int> CountOpenAsync(int municipalityId, DateTime closedSince, MapFilter filter) =>
        OnMap(municipalityId, closedSince, filter).CountAsync(r => r.Stage != Statuses.ReportStage.Closed);

    public Task<List<string>> ListMapKindsAsync(int municipalityId, DateTime closedSince) =>
        OnMap(municipalityId, closedSince, null).Select(r => r.Category.Name).Distinct().OrderBy(name => name).ToListAsync();

    public Task<int?> FindReportCityAsync(int reportId, DateTime closedSince) =>
        OnMap(closedSince).Where(r => r.Id == reportId && db.Municipalities.Any(m => m.Id == r.MunicipalityId && m.Status == Statuses.MunicipalityLive))
            .Select(r => (int?)r.MunicipalityId).FirstOrDefaultAsync();

    // The open reports and the ones fixed since a day.
    private IQueryable<Report> OnMap(DateTime closedSince) =>
        db.Reports.IgnoreQueryFilters().Where(r => Shown.Contains(r.Stage)
            && (r.Stage != Statuses.ReportStage.Closed || db.ReportClosed.Any(c => c.ReportId == r.Id && c.ClosedAt >= closedSince)));

    private IQueryable<Report> OnMap(int municipalityId, DateTime closedSince, MapFilter? filter)
    {
        var reports = OnMap(closedSince).Where(r => r.MunicipalityId == municipalityId);
        if (filter?.Stages is { } stages) reports = reports.Where(r => stages.Contains(r.Stage));
        if (filter?.Category is { } kind) reports = reports.Where(r => r.Category.Name == kind);
        if (filter?.Words is { } words)
            reports = reports.WhereFound(string.Join(' ', words), null,
                part => r => NameSearch.Folded(r.Title).Contains(part) || NameSearch.Folded(r.Address).Contains(part)
                    || NameSearch.Folded(r.Area!.Name).Contains(part) || NameSearch.Folded(r.Category.Name).Contains(part), most: 6);
        return reports;
    }

    private sealed record Found(int Id, string Reference, string Title, string Description, int CategoryId, string Category, string? Area, string? Address,
        decimal Lat, decimal Lng, string Stage, DateTime CreatedAt, DateTime? ClosedAt, int Votes, int Followers);

    private static PublicReportRow Row(Found x) => new(x.Id, x.Reference, x.Title, x.Description, x.CategoryId, x.Category, x.Area, x.Address,
        x.Lat, x.Lng, x.Stage, x.CreatedAt, x.ClosedAt, x.Votes, x.Followers);

    // openFirst: when there are more pins than a map draws, the open ones are kept and the oldest fixed ones drop out.
    private IQueryable<Found> Rows(int municipalityId, DateTime closedSince, MapFilter? filter, bool openFirst = false)
    {
        var reports = OnMap(municipalityId, closedSince, filter);
        var ordered = openFirst
            ? reports.OrderBy(r => r.Stage == Statuses.ReportStage.Closed ? 1 : 0).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            : filter?.MostWanted == true
            ? reports.OrderByDescending(r => db.ReportVotes.Count(v => v.ReportId == r.Id)).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            : reports.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id);
        return ordered.Select(r => new Found(r.Id, r.Reference, r.Title, r.Description, r.CategoryId, r.Category.Name, r.Area!.Name, r.Address,
            r.Lat, r.Lng, r.Stage, r.CreatedAt, db.ReportClosed.Where(c => c.ReportId == r.Id).Select(c => (DateTime?)c.ClosedAt).FirstOrDefault(),
            db.ReportVotes.Count(v => v.ReportId == r.Id), db.ReportFollows.Count(f => f.ReportId == r.Id)));
    }

    public async Task<ViewerMarks> GetViewerMarksAsync(int municipalityId, int userId) => new(
        await db.Reports.Where(r => r.MunicipalityId == municipalityId && r.ReporterId == userId).Select(r => r.Id).ToHashSetAsync(),
        await db.ReportVotes.Where(v => v.UserId == userId).Select(v => v.ReportId).ToHashSetAsync());

    public async Task<PublicFigures> GetFiguresAsync(int municipalityId, DateTime since)
    {
        var fixes = await (from r in db.Reports.IgnoreQueryFilters()
                           where r.MunicipalityId == municipalityId && r.Stage == Statuses.ReportStage.Closed
                           join c in db.ReportClosed on r.Id equals c.ReportId
                           where c.ClosedAt >= since
                           select new { r.CreatedAt, c.ClosedAt }).ToListAsync();
        var stars = await (from x in db.Ratings.IgnoreQueryFilters()
                           join r in db.Reports on x.ReportId equals r.Id
                           where r.MunicipalityId == municipalityId && x.CreatedAt >= since
                           select (int)x.Stars).ToListAsync();
        // A neighbour who upvoted a report or voted on a question of this city, counted once.
        var reportVoters = from v in db.ReportVotes.IgnoreQueryFilters() join r in db.Reports on v.ReportId equals r.Id where r.MunicipalityId == municipalityId select v.UserId;
        var proposalVoters = from v in db.ProposalVotes.IgnoreQueryFilters() join p in db.Proposals on v.ProposalId equals p.Id where p.MunicipalityId == municipalityId select v.UserId;
        var voters = await reportVoters.Union(proposalVoters).CountAsync();

        // A repair cannot take less than no time: a report closed before it was created is left out of the average.
        var days = fixes.Where(f => f.ClosedAt >= f.CreatedAt).Select(f => (f.ClosedAt - f.CreatedAt).TotalDays).ToList();
        return new PublicFigures(
            FixedThisYear: fixes.Count,
            AverageFixDays: days.Count == 0 ? null : days.Average(),
            GoodRatingPercent: stars.Count == 0 ? null : (int)Math.Round(100.0 * stars.Count(s => s >= 4) / stars.Count),
            Voters: voters);
    }

    public async Task<List<PublicQuote>> ListQuotesAsync(int municipalityId, int take)
    {
        var rows = await (from x in db.Ratings.IgnoreQueryFilters()
                          join r in db.Reports on x.ReportId equals r.Id
                          where r.MunicipalityId == municipalityId && x.Stars >= 4 && x.Comment != null && x.Comment != ""
                          join u in db.AppUsers on r.ReporterId equals u.Id into people
                          from u in people.DefaultIfEmpty()
                          join s in db.UserSettings on r.ReporterId equals s.UserId into settings
                          from s in settings.DefaultIfEmpty()
                          join a in db.Areas on r.AreaId equals a.Id into areas
                          from a in areas.DefaultIfEmpty()
                          orderby x.CreatedAt descending
                          // A resident of another city: the words stay, without a name. These reads look past the filter, so it is said here.
                          select new { x.Comment, x.Stars, FullName = u.MunicipalityId == municipalityId ? (string?)u.FullName : null, Show = s == null || s.ShowFirstName, Area = a.Name })
                         .Take(take).ToListAsync();
        return rows.Select(x => new PublicQuote(x.Comment!.Trim(), x.Stars, x.Show && x.FullName is { } name ? FirstName(name) : null, x.Area)).ToList();
    }

    public async Task<PublicProposal?> GetOpenProposalAsync(int municipalityId, DateTime now, int? viewerId)
    {
        var proposal = await db.Proposals.IgnoreQueryFilters()
            .Where(p => p.MunicipalityId == municipalityId && p.ClosesAt > now && !db.ProposalDecisions.Any(d => d.ProposalId == p.Id)
                        && !db.ProposalEnds.Any(e => e.ProposalId == p.Id && e.Kind == Statuses.ProposalEndKind.Cancelled))
            .OrderBy(p => p.ClosesAt).FirstOrDefaultAsync();
        if (proposal is null) return null;
        var choices = await db.ProposalOptions.Where(o => o.ProposalId == proposal.Id).OrderBy(o => o.SortOrder).ThenBy(o => o.Id).Select(o => new PublicChoice(o.Id, o.Label)).ToListAsync();
        var mine = await db.ProposalVotes.Where(v => v.ProposalId == proposal.Id && v.UserId == viewerId).Select(v => new { v.OptionId, At = v.ChangedAt ?? v.VotedAt }).FirstOrDefaultAsync();
        return new PublicProposal(proposal.Id, proposal.Question, proposal.Details, proposal.ClosesAt, choices, mine?.OptionId, mine?.At);
    }

    // The one rule for a photo everybody may see: ticked, its report is closed, and its city is open.
    private IQueryable<WorkPhoto> PublicPhotos =>
        from p in db.WorkPhotos.IgnoreQueryFilters()
        join w in db.WorkOrders on p.WorkOrderId equals w.Id
        join r in db.Reports on w.ReportId equals r.Id
        join m in db.Municipalities on r.MunicipalityId equals m.Id
        where p.PublicAt != null && r.Stage == Statuses.ReportStage.Closed && m.Status == Statuses.MunicipalityLive
        select p;

    public Task<string?> FindPublicPhotoAsync(int photoId) => PublicPhotos.Where(p => p.Id == photoId).Select(p => (string?)p.Url).FirstOrDefaultAsync();

    public async Task<List<PublicFixPhotos>> ListFixPhotosAsync(int municipalityId, int take)
    {
        var rows = await (from before in PublicPhotos
                          join after in PublicPhotos on before.WorkOrderId equals after.WorkOrderId
                          where before.Kind == Statuses.WorkPhotoKind.Before && after.Kind == Statuses.WorkPhotoKind.After
                          join w in db.WorkOrders on before.WorkOrderId equals w.Id
                          join r in db.Reports on w.ReportId equals r.Id
                          where r.MunicipalityId == municipalityId
                          join k in db.Categories on r.CategoryId equals k.Id
                          join c in db.ReportClosed on r.Id equals c.ReportId
                          join a in db.Areas on r.AreaId equals a.Id into areas
                          from a in areas.DefaultIfEmpty()
                          orderby c.ClosedAt descending, r.Id descending
                          select new { Kind = k.Name, Area = a.Name, BeforeId = before.Id, AfterId = after.Id, Before = before.Url, After = after.Url }).Take(take).ToListAsync();
        return rows.Select(x => new PublicFixPhotos(x.Kind, x.Area, x.BeforeId, x.AfterId, x.Before, x.After)).ToList();
    }

    public Task<Dictionary<int, string>> ListDepartmentsAsync(int municipalityId) =>
        db.DepartmentCategories.IgnoreQueryFilters().Where(x => x.MunicipalityId == municipalityId)
            .Select(x => new { x.CategoryId, x.Department.Name }).ToDictionaryAsync(x => x.CategoryId, x => x.Name);

    private static string? FirstName(string full) => full.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
}
