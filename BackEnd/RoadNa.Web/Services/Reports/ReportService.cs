using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.AiCards;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Reports;

/// <summary>
/// What the "new report" wizard sends. The resident does not pick the place: the phone's live GPS position
/// (with its accuracy and the moment it was read) and at least one photo prove the person is at the problem.
/// The category is optional: the analyzer suggests one from the words.
/// <c>ToldCityId</c> is the other city the resident was told the report goes to, or null when nothing was said (then it can only go to their own).
/// </summary>
public sealed record NewReport(
    string Title, string Description, decimal Lat, decimal Lng,
    int? CategoryId = null, string? Address = null,
    IReadOnlyCollection<string>? Flags = null, IReadOnlyCollection<string>? PhotoUrls = null,
    int? LocationAccuracyMeters = null, DateTime? LocationTakenAt = null, int? ToldCityId = null);

/// <summary>Which city takes a report from a place. <c>Elsewhere</c>: it is not the resident's own city, so they must be told before sending.</summary>
public sealed record ReportPlace(int CityId, string City, bool Elsewhere);

/// <summary>What a resident can do with their own reports (steps 1, 2 and 12 of the main flow, plus edit, withdraw, rate, reopen).</summary>
public interface IReportService
{
    Task<Result<Report>> CreateAsync(int reporterId, NewReport request);
    /// <summary>The city that takes a report from this place, or why nobody does.</summary>
    Task<Result<ReportPlace>> FindPlaceAsync(int reporterId, decimal lat, decimal lng, int accuracyMeters);
    Task<Result> EditAsync(int reportId, int reporterId, string title, string description);
    /// <summary>One more photo on a report nobody has looked at yet (up to five).</summary>
    Task<Result> AddPhotoAsync(int reportId, int reporterId, string url);
    /// <summary>Takes a photo off a report nobody has looked at yet. One always stays. The value is its old address.</summary>
    Task<Result<string?>> RemovePhotoAsync(int reportId, int photoId, int reporterId);
    Task<Result> WithdrawAsync(int reportId, int reporterId);
    Task<Result> RateAsync(int reportId, int reporterId, int stars, string? comment);
    Task<Result> ReopenAsync(int reportId, int reporterId, string reason);
    Task<List<Report>> ListMineAsync(int reporterId);
    Task<Paged<Report>> PageMineAsync(int reporterId, IReadOnlyCollection<string>? stages, string? words, bool oldestFirst, int page);
    Task<Dictionary<string, int>> CountMineAsync(int reporterId, string? words);
    /// <summary>The first photo the resident sent with a report, or null.</summary>
    Task<string?> FirstPhotoAsync(int reportId);

    /// <summary>The reason the city gave for each rejected report in the list.</summary>
    Task<IReadOnlyDictionary<int, string>> RejectReasonsAsync(IReadOnlyCollection<int> reportIds);
    /// <summary>Which of these reports already have their resident's rating.</summary>
    Task<IReadOnlySet<int>> RatedAsync(IReadOnlyCollection<int> reportIds);
    Task<Report?> GetAsync(int reportId);
    /// <summary>The types of problem a resident can choose from.</summary>
    Task<List<Category>> ListCategoriesAsync();
    /// <summary>Open reports of the same category close to a point: shown before sending, "is this the same problem?".</summary>
    Task<List<Report>> FindNearbyAsync(int categoryId, decimal lat, decimal lng);
}

public sealed class ReportService(
    IReportRepository reports,
    IWorkOrderRepository workOrders,
    IRepository<AppUser> users,
    IRepository<Category> categories,
    IVisitorReportRepository visitors,
    INotificationRepository notes,
    ICityFinder finder,
    IMunicipalityRepository cities,
    IRepository<ReportEvent> reportEvents,
    IRepository<ReportFlag> flagRows,
    IRepository<ReportPhoto> photoRows,
    IRepository<Rating> ratings,
    IRepository<ReopenRequest> reopenRequests,
    IReportAnalyzer analyzer,
    IReportCardService cards,
    IReportCardQueue cardQueue,
    ISlaService sla,
    IHistory history,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IReportService
{
    public const int MaxPhotos = 5;
    private const int MaxAccuracyMeters = 100;      // a GPS fix worse than this is a guess, not a place
    private static readonly TimeSpan MaxLocationAge = TimeSpan.FromMinutes(3);
    public const int ReopenDays = 30;
    private const int MaxNumberTries = 3;
    private const string ReferenceIndex = "UQ_report_reference";

    public async Task<IReadOnlyDictionary<int, string>> RejectReasonsAsync(IReadOnlyCollection<int> reportIds)
    {
        if (reportIds.Count == 0) return new Dictionary<int, string>();
        var rows = await reportEvents.ListAsync(e => reportIds.Contains(e.ReportId) && e.EventType == Statuses.ReportEventEventType.Rejected);
        return rows.Where(e => !string.IsNullOrWhiteSpace(e.Note)).GroupBy(e => e.ReportId).ToDictionary(g => g.Key, g => g.MaxBy(e => e.Id)!.Note!);
    }

    public async Task<IReadOnlySet<int>> RatedAsync(IReadOnlyCollection<int> reportIds) =>
        reportIds.Count == 0 ? new HashSet<int>() : (await ratings.ListAsync(r => reportIds.Contains(r.ReportId))).Select(r => r.ReportId).ToHashSet();

    public async Task<Result<Report>> CreateAsync(int reporterId, NewReport request)
    {
        if ((await users.FindAsync(reporterId))?.MunicipalityId is not int homeId) return Result<Report>.Fail(NoCity);

        var title = request.Title.Trim();
        var description = request.Description.Trim();
        var flags = (request.Flags ?? []).Distinct().ToList();
        var photos = (request.PhotoUrls ?? []).ToList();

        if (title.Length < 5 || title.Length > 160) return Result<Report>.Fail("The title must be 5 to 160 characters.");
        if (description.Length == 0 || description.Length > 2000) return Result<Report>.Fail("Describe the problem in up to 2000 characters.");
        if (!InJordan(request.Lat, request.Lng)) return Result<Report>.Fail(NotInJordan);
        if (flags.Except(Statuses.ReportFlagFlag.All).Any()) return Result<Report>.Fail("One of the ticked warnings is not known.");
        if (photos.Count == 0) return Result<Report>.Fail("Take a photo of the problem.");
        if (photos.Count > MaxPhotos) return Result<Report>.Fail($"You can add up to {MaxPhotos} photos.");

        // The place is the phone's live position, read a moment ago and accurate enough: a report is sent from the problem itself.
        var now = clock.GetUtcNow().UtcDateTime;
        if (request.LocationAccuracyMeters is null || request.LocationTakenAt is null) return Result<Report>.Fail("Turn on location so we can see where you are.");
        if (request.LocationAccuracyMeters > MaxAccuracyMeters) return Result<Report>.Fail("Your location is not accurate enough yet. Go outside or wait a few seconds, then try again.");
        if ((now - request.LocationTakenAt.Value).Duration() > MaxLocationAge) return Result<Report>.Fail("Your location is out of date. Refresh it and send again.");
        var found = await CityOfPlaceAsync(homeId, request.Lat, request.Lng, request.LocationAccuracyMeters.Value);
        if (!found.Succeeded) return Result<Report>.Fail(found.Error);
        var place = found.Value;
        // Nobody finds out afterwards that their report went to another city than the one they were told.
        if (place.CityId != (request.ToldCityId ?? homeId)) return Result<Report>.Fail($"This place is in {place.City}. Your report goes to that city. Send it again if that is right.");
        var cityId = place.CityId;

        var allCategories = await categories.ListAsync();
        var analysis = await analyzer.AnalyzeAsync(title, description, flags, allCategories);
        var categoryId = request.CategoryId ?? analysis.CategoryId;
        if (categoryId is null || allCategories.All(c => c.Id != categoryId)) return Result<Report>.Fail("Pick what kind of problem it is.");

        var area = await finder.NearestAreaAsync(cityId, request.Lat, request.Lng);

        var report = new Report
        {
            MunicipalityId = cityId, ReporterId = reporterId, CategoryId = categoryId.Value, AreaId = area?.Id,
            Title = title, Description = description, Address = request.Address?.Trim() ?? (area is null ? null : $"Near {area.Name}"), Lat = request.Lat, Lng = request.Lng,
            Priority = analysis.Priority, AiPriority = analysis.Priority, AiSummary = analysis.Summary,
            Stage = Statuses.ReportStage.Review, Source = Statuses.ReportSource.Resident, CreatedAt = now,
        };
        reports.Add(report);
        flagRows.AddRange(flags.Select(f => new ReportFlag { Report = report, Flag = f }));
        photoRows.AddRange(photos.Select(url => new ReportPhoto { Report = report, Url = url, CreatedAt = now }));
        cards.Start(report);
        history.RecordReport(report, reporterId, Statuses.ReportEventEventType.Received);
        await SaveWithFreeReferenceAsync(report, AmmanTime.Today(now).Year);

        // The messages quote the number, so they are written once the number is final.
        notifications.Send(reporterId, report, NotificationKinds.Received, $"We received your report {report.Reference}. It will be reviewed soon.");
        foreach (var reviewerId in await visitors.ListReviewerIdsAsync(cityId))
            notifications.Send(reviewerId, report, NotificationKinds.NewReport, $"New report {report.Reference} to review: {title}");

        await unitOfWork.SaveChangesAsync();
        cardQueue.Wake();
        return Result<Report>.Ok(report);
    }

    /// <summary>
    /// Takes the next free number and saves. Two residents sending at the same moment can read the same "next" number;
    /// the database refuses the second, so that one takes the number after it and tries again (owner's rule, 2026-12-16).
    /// </summary>
    private async Task SaveWithFreeReferenceAsync(Report report, int year)
    {
        for (var attempt = 1; ; attempt++)
        {
            report.Reference = await reports.NextReferenceAsync(year);
            try
            {
                await unitOfWork.SaveChangesAsync();
                return;
            }
            catch (DuplicateKeyException clash) when (clash.IsOn(ReferenceIndex) && attempt < MaxNumberTries)
            {
                // nothing was written; the loop reads the newest number again
            }
        }
    }

    public async Task<Result> EditAsync(int reportId, int reporterId, string title, string description)
    {
        var report = await reports.FindAsync(reportId);
        if (report is null || report.ReporterId != reporterId) return Result.Fail("Report not found.");
        if (report.Stage != Statuses.ReportStage.Review) return Result.Fail("A report can only be changed before the municipality reviews it.");

        title = title.Trim();
        description = description.Trim();
        if (title.Length < 5 || title.Length > 160) return Result.Fail("The title must be 5 to 160 characters.");
        if (description.Length == 0 || description.Length > 2000) return Result.Fail("Describe the problem in up to 2000 characters.");

        if (report.Title != title || report.Description != description) await cards.ChangedAsync(report);
        report.Title = title;
        report.Description = description;
        history.RecordReport(report, reporterId, Statuses.ReportEventEventType.Edited);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public Task<Result> AddPhotoAsync(int reportId, int reporterId, string url) => WithPhotosAsync(reportId, async () =>
    {
        var (problem, taken) = await MayChangePhotosAsync(reportId, reporterId);
        if (problem is not null) return Result.Fail(problem);
        if (taken.Count >= MaxPhotos) return Result.Fail($"A report has up to {MaxPhotos} photos. Remove one first.");
        photoRows.Add(new ReportPhoto { ReportId = reportId, Url = url, CreatedAt = clock.GetUtcNow().UtcDateTime });
        await cards.ChangedAsync((await reports.FindAsync(reportId))!);
        await TellAboutPhotoAsync(reportId);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }, Result.Fail);

    // The first photo after a reviewer's question answers it; more photos after that one send no more messages.
    private async Task TellAboutPhotoAsync(int reportId)
    {
        if ((await notes.ListPhotoAsksAsync([reportId])).GetValueOrDefault(reportId) is not { AddedAt: null }) return;
        var report = (await reports.FindAsync(reportId))!;
        foreach (var reviewerId in await visitors.ListReviewerIdsAsync(report.MunicipalityId))
            notifications.Send(reviewerId, report, NotificationKinds.PhotoAdded, $"A new photo for {report.Reference}: {report.Title}");
    }

    public Task<Result<string?>> RemovePhotoAsync(int reportId, int photoId, int reporterId) => WithPhotosAsync(reportId, async () =>
    {
        var (problem, taken) = await MayChangePhotosAsync(reportId, reporterId);
        if (problem is not null) return Result<string?>.Fail(problem);
        if (taken.FirstOrDefault(p => p.Id == photoId) is not { } photo) return Result<string?>.Fail("This photo was already removed.");
        if (taken.Count == 1) return Result<string?>.Fail("A report needs a photo. Add the new one first, then remove this one.");
        photoRows.Remove(photo);
        await cards.ChangedAsync((await reports.FindAsync(reportId))!);
        await unitOfWork.SaveChangesAsync();
        return Result<string?>.Ok(photo.Url);
    }, Result<string?>.Fail);

    // The reviewer's decision takes the same lock (ReviewService), so it always fits the photos they saw.
    private async Task<T> WithPhotosAsync<T>(int reportId, Func<Task<T>> work, Func<string, T> refuse)
    {
        try { return await unitOfWork.LockedAsync(ReportPhotos.Lock(reportId), work); }
        catch (BusyException) { return refuse("A reviewer has your report open right now. Try again in a moment."); }
    }

    private async Task<(string? Problem, List<ReportPhoto> Photos)> MayChangePhotosAsync(int reportId, int reporterId)
    {
        var report = await reports.FindAsync(reportId);
        if (report is null || report.ReporterId != reporterId) return ("Report not found.", []);
        if (report.Stage != Statuses.ReportStage.Review) return (ReportPhotos.Decided, []);
        return (null, await photoRows.ListAsync(p => p.ReportId == reportId));
    }

    public async Task<Result> WithdrawAsync(int reportId, int reporterId)
    {
        var report = await reports.FindAsync(reportId);
        if (report is null || report.ReporterId != reporterId) return Result.Fail("Report not found.");
        if (report.Stage != Statuses.ReportStage.Review) return Result.Fail("A report can only be withdrawn before the municipality reviews it.");

        report.Stage = Statuses.ReportStage.Withdrawn;
        history.RecordReport(report, reporterId, Statuses.ReportEventEventType.Withdrawn);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> RateAsync(int reportId, int reporterId, int stars, string? comment)
    {
        var report = await reports.FindAsync(reportId);
        if (report is null || report.ReporterId != reporterId) return Result.Fail("Report not found.");
        if (report.Stage != Statuses.ReportStage.Closed) return Result.Fail("You can rate a repair once the report is fixed.");
        if (stars is < 1 or > 5) return Result.Fail("Choose 1 to 5 stars.");
        if (await ratings.AnyAsync(r => r.ReportId == reportId)) return Result.Fail("You already rated this repair.");

        ratings.Add(new Rating { ReportId = reportId, Stars = (byte)stars, Comment = comment?.Trim(), CreatedAt = clock.GetUtcNow().UtcDateTime });
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> ReopenAsync(int reportId, int reporterId, string reason)
    {
        var report = await reports.FindAsync(reportId);
        if (report is null || report.ReporterId != reporterId) return Result.Fail("Report not found.");
        if (report.Stage != Statuses.ReportStage.Closed) return Result.Fail("Only a fixed report can be reopened.");
        reason = reason.Trim();
        if (reason.Length is < 5 or > 300) return Result.Fail("Tell us what is still wrong (5 to 300 characters).");

        // A repair that "did not hold" is reopened soon after it was fixed; later problems are new reports.
        var closedAt = (await reportEvents.ListAsync(e => e.ReportId == reportId && e.EventType == Statuses.ReportEventEventType.Closed)).Max(e => (DateTime?)e.CreatedAt);
        if (closedAt is not null && clock.GetUtcNow().UtcDateTime - closedAt.Value > TimeSpan.FromDays(ReopenDays))
            return Result.Fail($"A report can only be reopened within {ReopenDays} days of being fixed. Please send a new report.");

        var last = (await workOrders.ListAsync(w => w.ReportId == reportId && w.Status == Statuses.WorkOrderStatus.Approved)).MaxBy(w => w.Id);
        if (last is null) return Result.Fail("There is no finished repair to reopen.");
        var team = await visitors.GetCrewAsync(last.TeamId);
        if (team is null) return Result.Fail("The crew of the repair no longer exists.");

        // A new order for the same crew, already in "checking": the supervisor looks at the site and decides.
        var order = new WorkOrder
        {
            Code = await workOrders.NextCodeAsync(AmmanTime.Today(clock.GetUtcNow().UtcDateTime).Year),
            ReportId = reportId, TeamId = last.TeamId, AssignedById = last.AssignedById, ReworkOfId = last.Id,
            Status = Statuses.WorkOrderStatus.Checking, QueuePosition = 1,
            DueAt = await sla.RespondDueAsync(report.MunicipalityId, report.Priority),
        };
        workOrders.Add(order);
        reopenRequests.Add(new ReopenRequest { ReportId = reportId, RequestedById = reporterId, Reason = reason, WorkOrder = order });
        report.Stage = Statuses.ReportStage.Checking;
        history.RecordReport(report, reporterId, Statuses.ReportEventEventType.Reopened, reason);
        history.RecordWork(order, reporterId, Statuses.WorkOrderEventStep.Submitted, $"Reopened by the resident: {reason}");

        // A closed crew's supervisor still checks. When that person can no longer do it, a reviewer gives the report to a crew instead.
        if (team is { Closed: true, SupervisorWorks: false })
        {
            order.Status = Statuses.WorkOrderStatus.Returned;
            report.Stage = Statuses.ReportStage.Waiting;
            foreach (var reviewerId in await visitors.ListReviewerIdsAsync(report.MunicipalityId))
                notifications.Send(reviewerId, report, NotificationKinds.Reopened, $"{report.Reference} was reopened and {team.Name} is closed: {reason}", "in Review and assign");
        }
        else notifications.Send(team.SupervisorId, report, NotificationKinds.Reopened, $"{report.Reference} was reopened by the resident: {reason}", "in Check work");

        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    private const string NoCity = "Only people who belong to a city can send a report.";
    private const string NotInJordan = "The place must be inside Jordan.";
    private static bool InJordan(decimal lat, decimal lng) => lat is >= 29.0m and <= 33.5m && lng is >= 34.8m and <= 39.4m;

    public async Task<Result<ReportPlace>> FindPlaceAsync(int reporterId, decimal lat, decimal lng, int accuracyMeters)
    {
        if ((await users.FindAsync(reporterId))?.MunicipalityId is not int homeId) return Result<ReportPlace>.Fail(NoCity);
        return InJordan(lat, lng) ? await CityOfPlaceAsync(homeId, lat, lng, accuracyMeters) : Result<ReportPlace>.Fail(NotInJordan);
    }

    // The own city always comes first: a phone is never exact, so someone who may be inside its border is inside.
    // Any other city must be open and really contain the place.
    private async Task<Result<ReportPlace>> CityOfPlaceAsync(int homeId, decimal lat, decimal lng, int accuracyMeters)
    {
        var home = await cities.FindAsync(homeId);
        var name = CityName.Greater(home!.Name);
        var open = home.Status == Statuses.MunicipalityLive;
        if (open && (home.Boundary is null || CityBorder.MayContain(home.Boundary, lat, lng, accuracyMeters))) return Result<ReportPlace>.Ok(new(homeId, name, Elsewhere: false));

        var other = (await cities.ListAsync(c => c.Status == Statuses.MunicipalityLive && c.Id != homeId && c.Boundary != null))
            .OrderBy(c => c.Id).FirstOrDefault(c => CityBorder.Contains(c.Boundary!, lat, lng));
        if (other is not null) return Result<ReportPlace>.Ok(new(other.Id, CityName.Greater(other.Name), Elsewhere: true));
        return Result<ReportPlace>.Fail(open ? $"This place is outside {name}. RoadNa is not open there yet." : $"RoadNa is not open in {name} yet.");
    }

    public Task<List<Report>> ListMineAsync(int reporterId) => reports.ListForReporterAsync(reporterId);
    public Task<Paged<Report>> PageMineAsync(int reporterId, IReadOnlyCollection<string>? stages, string? words, bool oldestFirst, int page) =>
        reports.PageForReporterAsync(reporterId, stages, words, oldestFirst, page, Paging.Cards);
    public Task<Dictionary<string, int>> CountMineAsync(int reporterId, string? words) => reports.CountForReporterAsync(reporterId, words);

    public async Task<string?> FirstPhotoAsync(int reportId) => (await photoRows.ListAsync(p => p.ReportId == reportId)).MinBy(p => p.Id)?.Url;

    public Task<Report?> GetAsync(int reportId) => reports.GetWithDetailsAsync(reportId);

    public async Task<List<Category>> ListCategoriesAsync() => (await categories.ListAsync()).OrderBy(c => c.Name).ToList();

    public Task<List<Report>> FindNearbyAsync(int categoryId, decimal lat, decimal lng) => reports.FindNearbyOpenAsync(categoryId, lat, lng, 100);
}
