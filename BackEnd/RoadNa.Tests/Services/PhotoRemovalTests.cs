using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Volunteers;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>Who may take which photo away, until when, and which photos of a repair everybody may see.</summary>
public class PhotoRemovalTests : ServiceTest
{
    private const string Before = Statuses.WorkPhotoKind.Before, After = Statuses.WorkPhotoKind.After;
    private IWorkOrderService Work => Get<IWorkOrderService>();
    private async Task<int> AddAsync(int order, AppUser by, string kind)
    {
        Assert.True((await Work.AddPhotoAsync(order, by.Id, kind, Photos.Add())).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(1));
        return Fresh().WorkPhotos.Where(p => p.WorkOrderId == order).Max(p => p.Id);
    }
    private async Task<(World W, int Report, int Order)> OnSiteAsync()
    {
        var w = await SetUpWorldAsync();
        var (report, order) = await AssignedJobAsync(w);
        Assert.True((await Work.OnMyWayAsync(order, w.Leader.Id)).Succeeded);
        Assert.True((await Work.ArrivedAsync(order, w.Leader.Id)).Succeeded);
        return (w, report, order);
    }

    // ---- the crew ----

    [Fact]
    public async Task A_member_removes_their_own_photos_and_the_leader_every_photo()
    {
        var (w, _, order) = await OnSiteAsync();
        var mine = await AddAsync(order, w.Member, Before);
        var leaders = await AddAsync(order, w.Leader, Before);
        Assert.False((await Work.RemovePhotoAsync(order, leaders, w.Member.Id)).Succeeded);
        Assert.StartsWith("/uploads/", (await Work.RemovePhotoAsync(order, mine, w.Member.Id)).Value);
        Assert.True((await Work.RemovePhotoAsync(order, leaders, w.Leader.Id)).Succeeded);   // the last one too: the work has not started
        Assert.Equal("Take the before photo first.", (await Work.StartWorkAsync(order, w.Leader.Id)).Error);
        Assert.False((await Work.RemovePhotoAsync(order, leaders, w.Leader.Id)).Succeeded);
        Assert.False((await Work.RemovePhotoAsync(order, leaders, w.Supervisor.Id)).Succeeded);
    }

    [Fact]
    public async Task After_the_start_one_photo_from_before_the_work_stays()
    {
        var (w, _, order) = await OnSiteAsync();
        var first = await AddAsync(order, w.Leader, Before);
        var second = await AddAsync(order, w.Leader, Before);
        Assert.True((await Work.StartWorkAsync(order, w.Leader.Id)).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(5));
        var late = await AddAsync(order, w.Leader, Before);   // does not show the place before the work

        Assert.True((await Work.RemovePhotoAsync(order, first, w.Leader.Id)).Succeeded);
        Assert.Equal(CrewPhotoRules.ShowsBefore, (await Work.RemovePhotoAsync(order, second, w.Leader.Id)).Error);
        var page = (await Get<ITaskBoardService>().GetTaskAsync(order, w.Leader.Id, allCrews: false))!;
        Assert.Equal([CrewPhotoRules.ShowsBefore, null], page.Before.Select(p => p.Stays));
        Assert.True((await Work.RemovePhotoAsync(order, late, w.Leader.Id)).Succeeded);
    }

    [Fact]
    public async Task What_was_sent_for_checking_stays_also_after_it_was_sent_back()
    {
        var (w, _, order) = await OnSiteAsync();
        await AddAsync(order, w.Leader, Before);
        Assert.True((await Work.StartWorkAsync(order, w.Leader.Id)).Succeeded);
        var wrong = await AddAsync(order, w.Leader, After);
        var sent = await AddAsync(order, w.Leader, After);
        Assert.True((await Work.RemovePhotoAsync(order, wrong, w.Leader.Id)).Succeeded);
        Assert.True((await Work.SubmitAsync(order, w.Leader.Id)).Succeeded);
        Assert.Contains("already sent", (await Work.RemovePhotoAsync(order, sent, w.Leader.Id)).Error);

        Assert.True((await Get<IWorkCheckService>().SendBackAsync(order, w.Supervisor.Id, "The edge is loose")).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(CrewPhotoRules.AlreadySeen, (await Work.RemovePhotoAsync(order, sent, w.Leader.Id)).Error);
        Assert.True((await Work.StartWorkAsync(order, w.Leader.Id)).Succeeded);
        var next = await AddAsync(order, w.Leader, After);
        Assert.True((await Work.RemovePhotoAsync(order, next, w.Leader.Id)).Succeeded);
        Assert.Contains("new", (await Work.SubmitAsync(order, w.Leader.Id)).Error);          // sending still needs a new after photo
    }

    // ---- the resident ----

    private async Task<(World W, int Report)> ReportAsync(int photos = 1)
    {
        var w = await SetUpWorldAsync();
        var report = (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Deep pothole", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id,
            photoUrls: Enumerable.Range(0, photos).Select(_ => Photos.Add()).ToList()))).Value;
        Clock.Advance(TimeSpan.FromMinutes(10));
        return (w, report.Id);
    }
    private List<int> PhotoIds(int report) => Fresh().ReportPhotos.Where(p => p.ReportId == report).OrderBy(p => p.Id).Select(p => p.Id).ToList();

    [Fact]
    public async Task A_resident_replaces_the_only_photo_by_adding_first()
    {
        var (w, report) = await ReportAsync();
        var reports = Get<IReportService>();
        var old = PhotoIds(report).Single();
        Assert.Contains("Add the new one first", (await reports.RemovePhotoAsync(report, old, w.Resident.Id)).Error);
        Assert.True((await reports.AddPhotoAsync(report, w.Resident.Id, Photos.Add())).Succeeded);
        Assert.True((await reports.RemovePhotoAsync(report, old, w.Resident.Id)).Succeeded);

        var item = Assert.Single((await Get<IReviewBoardService>().GetAsync()).Items, i => i.Report.Id == report);
        Assert.NotNull(Assert.Single(item.Photos!).AddedAt);                                    // the reviewer reads "Added later"
        for (var i = 0; i < 4; i++) Assert.True((await reports.AddPhotoAsync(report, w.Resident.Id, Photos.Add())).Succeeded);
        Assert.False((await reports.AddPhotoAsync(report, w.Resident.Id, Photos.Add())).Succeeded);
        Assert.False((await reports.AddPhotoAsync(report, (await AddUserAsync(w.City)).Id, Photos.Add())).Succeeded);
    }

    [Fact]
    public async Task After_the_decision_the_photos_stay()
    {
        var (w, report) = await ReportAsync(2);
        Assert.True((await Get<IReviewService>().AssignAsync(report, w.Reviewer.Id, seenPhotos: ReportPhotos.Seen(PhotoIds(report)))).Succeeded);
        Assert.Equal(ReportPhotos.Decided, (await Get<IReportService>().RemovePhotoAsync(report, PhotoIds(report)[0], w.Resident.Id)).Error);
        Assert.Equal(ReportPhotos.Decided, (await Get<IReportService>().AddPhotoAsync(report, w.Resident.Id, Photos.Add())).Error);
    }

    [Fact]
    public async Task A_decision_made_on_old_photos_is_not_saved()
    {
        var (w, report) = await ReportAsync(2);
        var seen = ReportPhotos.Seen(PhotoIds(report));
        Assert.True((await Get<IReportService>().RemovePhotoAsync(report, PhotoIds(report)[0], w.Resident.Id)).Succeeded);
        var review = Get<IReviewService>();
        Assert.Equal(ReportPhotos.Changed, (await review.AssignAsync(report, w.Reviewer.Id, seenPhotos: seen)).Error);
        Assert.Equal(ReportPhotos.Changed, (await review.RejectAsync(report, w.Reviewer.Id, "Spam or advertising", seen)).Error);
        Assert.Equal(ReportPhotos.Changed, (await review.MergeAsync(report, report + 1, w.Reviewer.Id, seen)).Error);
        Assert.Equal(Statuses.ReportStage.Review, Fresh().Reports.Single(r => r.Id == report).Stage);
        Assert.True((await review.RejectAsync(report, w.Reviewer.Id, "Spam or advertising", ReportPhotos.Seen(PhotoIds(report)))).Succeeded);
    }

    // ---- messages, votes and ads ----

    [Fact]
    public async Task Only_the_sender_takes_a_photo_out_of_a_message_and_the_message_stays()
    {
        var w = await SetUpWorldAsync();
        var (_, order) = await AssignedJobAsync(w);
        var talk = Get<IJobMessageService>();
        Assert.True((await talk.SendAsync(order, w.Member.Id, "", Photos.Add())).Succeeded);
        var id = Fresh().JobMessages.Single(m => m.WorkOrderId == order).Id;
        Assert.False((await talk.RemovePhotoAsync(order, id, w.Leader.Id)).Succeeded);
        Assert.True((await talk.RemovePhotoAsync(order, id, w.Member.Id)).Succeeded);
        var line = Assert.Single((await talk.GetAsync(order, w.Leader.Id))!.Lines);
        Assert.Equal((null, "", Clock.GetUtcNow().UtcDateTime), (line.PhotoUrl, line.Body, line.PhotoRemovedAt!.Value));
        Assert.False((await talk.RemovePhotoAsync(order, id, w.Member.Id)).Succeeded);
    }

    [Fact]
    public async Task The_manager_changes_the_picture_of_an_open_vote_and_an_open_ad()
    {
        var w = await SetUpWorldAsync();
        var now = Clock.GetUtcNow().UtcDateTime;
        var votes = Get<IProposalService>();
        var ads = Get<IVolunteerAdService>();
        var (first, second) = (Photos.Add(), Photos.Add());
        var vote = (await votes.PublishAsync(w.Manager.Id, new NewProposal("Where should the bench go?", null, now.AddDays(2), ["Park", "Market"], PhotoUrl: first))).Value.Id;
        var ad = (await ads.PostAsync(w.Manager.Id, new NewAd("work", "Paint the school wall", "School", now.AddDays(2), 5, PhotoUrl: first))).Value.Id;

        Assert.False((await votes.SetPictureAsync(vote, w.Reviewer.Id, null)).Succeeded);
        Assert.False((await ads.SetPictureAsync(ad, w.Supervisor.Id, null)).Succeeded);
        Assert.Equal(first, (await votes.SetPictureAsync(vote, w.Manager.Id, second)).Value);
        Assert.Equal(first, (await ads.SetPictureAsync(ad, w.Manager.Id, null)).Value);
        Assert.Null(Fresh().VolunteerAds.Single(a => a.Id == ad).PhotoUrl);
        Assert.Equal((second, "Where should the bench go?"), Fresh().Proposals.Where(p => p.Id == vote).Select(p => new ValueTuple<string?, string>(p.PhotoUrl, p.Question)).Single());

        Clock.Advance(TimeSpan.FromDays(3));
        Assert.False((await votes.SetPictureAsync(vote, w.Manager.Id, null)).Succeeded);
        Assert.False((await ads.SetPictureAsync(ad, w.Manager.Id, second)).Succeeded);
    }

    [Fact]
    public async Task A_removed_file_goes_to_the_removed_folder_and_a_refused_one_stays()
    {
        var (kept, gone) = (Photos.Add(), Photos.Add());
        IPhotoStorage storage = Photos;
        storage.PutAway(RoadNa.Web.Services.Common.Result<string?>.Fail("no"));
        storage.PutAway(RoadNa.Web.Services.Common.Result<string?>.Ok(gone));
        Assert.Contains(kept, Photos.Files);
        Assert.Equal([gone], Photos.Removed);
        Assert.Null(storage.Open(gone["/uploads/".Length..]));
        await Task.CompletedTask;
    }

    // ---- the home page ----

    private async Task<(int Report, int Order, HomePhotos Pair)> ReadyToCheckAsync(World w, decimal lat = 32.5568m)
    {
        var (report, order) = await AssignedJobAsync(w, lat);
        await SubmitJobAsync(w, order);
        await ChangeAsync(db => { foreach (var p in db.WorkPhotos.Where(p => p.WorkOrderId == order)) p.Url = Photos.Add(); });
        var ids = Fresh().WorkPhotos.Where(p => p.WorkOrderId == order).ToDictionary(p => p.Kind, p => p.Id);
        return (report, order, new HomePhotos(ids[Before], ids[After]));
    }

    [Fact]
    public async Task Without_a_tick_no_photo_is_public()
    {
        var w = await SetUpWorldAsync();
        var (_, order, pair) = await ReadyToCheckAsync(w);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(order, w.Supervisor.Id)).Succeeded);
        var pages = Get<IPublicPageService>();
        Assert.Null((await pages.GetLandingAsync(w.City.Id)).Photos);
        Assert.Null(await pages.OpenFixPhotoAsync(pair.BeforeId));
    }

    [Fact]
    public async Task Ticked_photos_are_public_until_they_are_turned_off_or_the_report_is_open_again()
    {
        var w = await SetUpWorldAsync();
        var checks = Get<IWorkCheckService>();
        var pages = Get<IPublicPageService>();
        var (_, older, olderPair) = await ReadyToCheckAsync(w);
        Assert.False((await checks.SetHomePhotosAsync(older, w.Supervisor.Id, olderPair)).Succeeded);                                       // not approved yet
        Assert.False((await checks.ApproveAsync(older, w.Supervisor.Id, home: new HomePhotos(olderPair.AfterId, olderPair.BeforeId))).Succeeded);   // it needs one of each
        Assert.True((await checks.ApproveAsync(older, w.Supervisor.Id, home: olderPair)).Succeeded);
        Clock.Advance(TimeSpan.FromHours(1));
        var (report, newer, pair) = await ReadyToCheckAsync(w, 32.6m);
        Assert.Null(await pages.OpenFixPhotoAsync(pair.AfterId));
        Assert.True((await checks.ApproveAsync(newer, w.Supervisor.Id, home: pair)).Succeeded);

        var shown = (await pages.GetLandingAsync(w.City.Id)).Photos!;
        Assert.Equal((pair.BeforeId, pair.AfterId, w.Category.Name), (shown.BeforeId, shown.AfterId, shown.Kind));
        Assert.NotNull(await pages.OpenFixPhotoAsync(pair.BeforeId));
        Assert.Null(await pages.OpenFixPhotoAsync(pair.AfterId + 1000));

        // Turned off: gone at once, and the home page takes the next one.
        Assert.False((await checks.SetHomePhotosAsync(newer, w.Reviewer.Id, null)).Succeeded);
        Assert.True((await checks.SetHomePhotosAsync(newer, w.Manager.Id, null)).Succeeded);
        Assert.Null(await pages.OpenFixPhotoAsync(pair.BeforeId));
        Assert.Equal(olderPair.BeforeId, (await pages.GetLandingAsync(w.City.Id)).Photos!.BeforeId);

        // Open again: gone too, and a new approval without a tick does not bring it back.
        Assert.True((await checks.SetHomePhotosAsync(newer, w.Manager.Id, pair)).Succeeded);
        Assert.True((await Get<IReportService>().ReopenAsync(report, w.Resident.Id, "The hole is back again")).Succeeded);
        Assert.Null(await pages.OpenFixPhotoAsync(pair.AfterId));
        var again = Fresh().WorkOrders.Where(o => o.ReportId == report).Max(o => o.Id);   // the supervisor's second look, already in "checking"
        Assert.True((await checks.ApproveAsync(again, w.Supervisor.Id)).Succeeded);
        Assert.Equal(Statuses.ReportStage.Closed, Fresh().Reports.Single(r => r.Id == report).Stage);
        Assert.Null(await pages.OpenFixPhotoAsync(pair.AfterId));
    }

    [Fact]
    public async Task A_closed_city_and_a_missing_file_show_nothing()
    {
        var w = await SetUpWorldAsync();
        var (_, order, pair) = await ReadyToCheckAsync(w);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(order, w.Supervisor.Id, home: pair)).Succeeded);
        var pages = Get<IPublicPageService>();
        await ChangeAsync(db => db.Municipalities.Single(m => m.Id == w.City.Id).Status = Statuses.MunicipalitySetup);
        Assert.Null(await pages.OpenFixPhotoAsync(pair.BeforeId));
        Assert.Null((await pages.GetLandingAsync(w.City.Id)).Photos);
        await ChangeAsync(db => db.Municipalities.Single(m => m.Id == w.City.Id).Status = Statuses.MunicipalityLive);
        Assert.NotNull((await pages.GetLandingAsync(w.City.Id)).Photos);
        Photos.Files.Clear();
        Assert.Null((await pages.GetLandingAsync(w.City.Id)).Photos);
    }
}
