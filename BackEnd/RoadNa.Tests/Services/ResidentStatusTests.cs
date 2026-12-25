using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>What a resident is told: one word for each stage, one timeline row for each word, and no note from inside the city.</summary>
public sealed class ResidentStatusTests
{
    private static readonly DateTime Sent = new(2098, 3, 10, 8, 0, 0, DateTimeKind.Utc);
    private int nextId = 1;

    private ReportEvent Event(string type, int hour, string? note = null) => new() { Id = nextId++, EventType = type, CreatedAt = Sent.AddHours(hour), Note = note };
    private static Report At(string stage) => new() { Stage = stage, CreatedAt = Sent };
    private static string[] Labels(IEnumerable<StatusStep> steps) => steps.Select(s => s.Status.Label).ToArray();

    [Theory]
    [InlineData(Statuses.ReportStage.Review, "Received")]
    [InlineData(Statuses.ReportStage.Waiting, "Received")]
    [InlineData(Statuses.ReportStage.Assigned, "In progress")]
    [InlineData(Statuses.ReportStage.InProgress, "In progress")]
    [InlineData(Statuses.ReportStage.Checking, "In progress")]
    [InlineData(Statuses.ReportStage.Closed, "Fixed")]
    [InlineData(Statuses.ReportStage.Rejected, "Rejected")]
    [InlineData(Statuses.ReportStage.Merged, "Joined another report")]
    [InlineData(Statuses.ReportStage.Withdrawn, "Withdrawn")]
    [InlineData("a stage added later", "Received")]
    public void Every_stage_has_one_word_for_the_resident(string stage, string label) => Assert.Equal(label, ReportStatus.Of(stage).Label);

    [Fact]
    public void The_timeline_has_one_row_for_each_status_and_no_staff_note()
    {
        ReportEvent[] history =
        [
            Event(Statuses.ReportEventEventType.Received, 0), Event(Statuses.ReportEventEventType.Reviewed, 1, "Priority set to high by Rana."),
            Event(Statuses.ReportEventEventType.Assigned, 2, "Given to Roads Crew 4."), Event(Statuses.ReportEventEventType.InProgress, 3, "Roads Crew 4 started."),
            Event(Statuses.ReportEventEventType.Checking, 5, "Omar sent it for check."), Event(Statuses.ReportEventEventType.Closed, 6, "Approved by Rana."),
        ];
        var steps = ResidentTimeline.Build(At(Statuses.ReportStage.Closed), history);
        Assert.Equal(["Received", "In progress", "Fixed"], Labels(steps));
        Assert.Equal([Sent, Sent.AddHours(2), Sent.AddHours(6)], steps.Select(s => s.At!.Value));
        Assert.All(steps, s => Assert.Null(s.Reason));
        Assert.Equal("Given to Roads Crew 4.", history[2].Note);   // the saved history is not touched
    }

    [Fact]
    public void Only_a_rejection_shows_its_reason()
    {
        var steps = ResidentTimeline.Build(At(Statuses.ReportStage.Rejected), [Event(Statuses.ReportEventEventType.Reviewed, 1, "Looks private."), Event(Statuses.ReportEventEventType.Rejected, 2, "This is a private road.")]);
        Assert.Equal(["Received", "Rejected"], Labels(steps));
        Assert.Equal((null, "This is a private road."), (steps[0].Reason, steps[1].Reason));
    }

    [Fact]
    public void A_reopened_report_goes_back_to_In_progress()
    {
        var steps = ResidentTimeline.Build(At(Statuses.ReportStage.Checking),
            [Event(Statuses.ReportEventEventType.Assigned, 1), Event(Statuses.ReportEventEventType.Closed, 4), Event(Statuses.ReportEventEventType.Reopened, 30, "It sank again.")]);
        Assert.Equal(["Received", "In progress"], Labels(steps));
        Assert.True(steps[1].Again);
        Assert.Null(steps[1].Reason);
    }

    [Fact]
    public void The_last_row_says_the_same_as_the_chip_when_history_is_missing()
    {
        var steps = ResidentTimeline.Build(At(Statuses.ReportStage.Closed), []);
        Assert.Equal(["Received", "Fixed"], Labels(steps));
        Assert.Null(steps[1].At);
        // the city took a report back from the crew: "In progress" is not true any more
        Assert.Equal(["Received"], Labels(ResidentTimeline.Build(At(Statuses.ReportStage.Waiting), [Event(Statuses.ReportEventEventType.Assigned, 1)])));
    }

    [Theory]
    [InlineData(NotificationKinds.Received, "The city has your report")]
    [InlineData(NotificationKinds.InProgress, "A crew is working on it")]
    [InlineData(NotificationKinds.Fixed, "The problem is fixed")]
    public void Messages_use_the_same_words_as_the_report(string kind, string title) =>
        Assert.Equal(title, NoteRow.From(new Notification { Kind = kind, Body = "" }).Title);

    [Fact]
    public void A_longer_repair_has_a_clock_and_a_message_leads_to_its_page()
    {
        var report = new Report { Category = new Category { Name = "Water & Drains" } };
        var late = NoteRow.From(new Notification { Kind = NotificationKinds.DeadlineMoved, Body = "The repair of RN-2026-0005 needs more time.", ReportId = 5, Report = report });
        Assert.Equal(("i-report-drain", "i-mark-late", "/resident/report-details/5"), (late.Icon, late.Mark?.Icon, late.Link));
        Assert.Equal("/resident/community", NoteRow.From(new Notification { Kind = NotificationKinds.ProposalDecided, Body = "" }).Link);
    }

    [Fact]
    public void Home_shows_the_newest_report_a_crew_is_on_and_never_a_closed_one()
    {
        static ReportRow Row(int id, string stage) => new(id, "", "", "", null, stage, Sent);
        Assert.Equal(3, HomePage.PickLead([Row(1, Statuses.ReportStage.Closed), Row(2, Statuses.ReportStage.Review), Row(3, Statuses.ReportStage.Assigned)])!.Id);
        Assert.Equal(2, HomePage.PickLead([Row(1, Statuses.ReportStage.Rejected), Row(2, Statuses.ReportStage.Waiting)])!.Id);
        Assert.Null(HomePage.PickLead([Row(1, Statuses.ReportStage.Closed), Row(2, Statuses.ReportStage.Withdrawn)]));
    }

    [Fact]
    public void Times_are_written_in_Jordan_time()
    {
        var now = new DateTime(2098, 3, 10, 22, 30, 0, DateTimeKind.Utc);   // already 1:30 am on 11 March in Jordan
        Assert.Equal("Just now", AmmanTime.Since(now.AddSeconds(-40), now));
        Assert.Equal("25 min ago", AmmanTime.Since(now.AddMinutes(-25), now));
        Assert.Equal("12:15 am", AmmanTime.Since(now.AddMinutes(-75), now));
        Assert.Equal("Yesterday", AmmanTime.Since(now.AddHours(-3), now));
        Assert.Equal("Yesterday, 10:30 pm", AmmanTime.When(now.AddHours(-3), now));
        Assert.Equal("9 March, 1:30 am", AmmanTime.When(now.AddDays(-2), now));
    }
}

/// <summary>The same rules through the real services and the database.</summary>
public sealed class ResidentReportPageTests : ServiceTest
{
    private async Task<ReportDetails> PageAsync(int reportId, World w) => (await Get<IReportDetailsService>().GetAsync(reportId, w.Resident.Id))!;

    [Fact]
    public async Task The_after_photo_is_shown_only_when_the_city_approved_the_repair()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        Assert.Null((await PageAsync(reportId, w)).FixPhotoUrl);   // still being checked

        await ApproveAsync(w, orderId);
        var page = await PageAsync(reportId, w);
        Assert.Equal("/uploads/after.jpg", page.FixPhotoUrl);
        Assert.Equal(["Received", "In progress", "Fixed"], page.Timeline.Select(s => s.Status.Label));
    }

    [Fact]
    public async Task Without_an_after_photo_the_page_has_none_to_show()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        await ApproveAsync(w, orderId);
        await ChangeAsync(db => db.WorkPhotos.RemoveRange(db.WorkPhotos.Where(p => p.WorkOrderId == orderId && p.Kind == Statuses.WorkPhotoKind.After)));
        Assert.Null((await PageAsync(reportId, w)).FixPhotoUrl);
    }

    [Fact]
    public async Task A_crew_name_is_in_the_history_for_staff_but_not_on_the_residents_page()
    {
        var w = await SetUpWorldAsync();
        var (reportId, _) = await AssignedJobAsync(w);
        var team = (await Fresh().Teams.FindAsync(w.Team.Id))!.Name;
        Assert.Contains(Fresh().ReportEvents.Where(e => e.ReportId == reportId).ToList(), e => e.Note?.Contains(team) == true);
        Assert.All((await PageAsync(reportId, w)).Timeline, s => Assert.Null(s.Reason));
    }

    [Fact]
    public async Task The_list_gives_the_reason_of_a_rejected_report()
    {
        var w = await SetUpWorldAsync();
        var reports = Get<IReportService>();
        var report = (await reports.CreateAsync(w.Resident.Id, Spot("Old sofa beside the bins", "It has been here for a week.", 32.55m, 35.85m, w.Category.Id))).Value;
        Assert.True((await Get<IReviewService>().RejectAsync(report.Id, w.Reviewer.Id, "The city does not collect furniture here.")).Succeeded);
        var row = Assert.Single(await ReportRow.ListAsync(reports, w.Resident.Id, w.City.Id));
        Assert.Equal(("Rejected", "The city does not collect furniture here."), (row.Status.Label, row.Line));
    }

    [Fact]
    public async Task The_list_asks_for_stars_only_until_the_resident_has_rated()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        var reports = Get<IReportService>();
        Assert.False(Assert.Single(await ReportRow.ListAsync(reports, w.Resident.Id, w.City.Id)).CanRate);   // not fixed yet
        await SubmitJobAsync(w, orderId);
        await ApproveAsync(w, orderId);
        Assert.True(Assert.Single(await ReportRow.ListAsync(Get<IReportService>(), w.Resident.Id, w.City.Id)).CanRate);
        await ChangeAsync(db => db.Ratings.Add(new Rating { ReportId = reportId, Stars = 4 }));
        Assert.False(Assert.Single(await ReportRow.ListAsync(Get<IReportService>(), w.Resident.Id, w.City.Id)).CanRate);
    }

    private async Task ApproveAsync(World w, int orderId) =>
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
}
