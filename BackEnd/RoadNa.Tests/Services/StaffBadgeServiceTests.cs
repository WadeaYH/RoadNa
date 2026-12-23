using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The staff sidebar shows live counts, and the bell names the one count that is the signed-in role's next work.</summary>
public class StaffBadgeServiceTests : ServiceTest
{
    private sealed class SignedIn(int userId, string role) : ICurrentUser
    {
        public bool IsSignedIn => true;
        public int? UserId => userId;
        public string? Role => role;
        public int? MunicipalityId => null;
    }

    private IStaffBadgeService BadgesFor(int userId, string role) =>
        new StaffBadgeService(Get<IReportRepository>(), Get<IFigureRepository>(), Get<IOverviewRepository>(), Get<IStaffWorkRepository>(), Get<INotificationService>(), new SignedIn(userId, role), Clock);

    [Fact]
    public async Task A_manager_sees_the_escalation_waiting_for_them_on_the_bell_and_the_dashboard_badge()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        Assert.True((await Get<IEscalationService>().RaiseAsync(orderId, w.Supervisor.Id, "The crew is stuck on another job and this one floods the road.")).Succeeded);

        var badges = await BadgesFor(w.Manager.Id, Statuses.AppUserRole.Manager).GetAsync();

        Assert.Equal(1, badges.Escalations);
        Assert.Equal(1, badges.BellCount);
        Assert.Equal("1 escalation waiting for you", badges.BellText);
        Assert.Equal("/admin/dashboard", badges.BellHref);
    }

    [Fact]
    public async Task The_menu_and_the_top_bar_share_one_read_of_the_counts()
    {
        var w = await SetUpWorldAsync();
        var badges = BadgesFor(w.Manager.Id, Statuses.AppUserRole.Manager);

        Assert.Same(await badges.GetAsync(), await badges.GetAsync());
    }

    [Fact]
    public async Task A_job_past_its_deadline_counts_as_late_and_the_reviewer_bell_points_at_their_queue()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromHours(49));

        var reviewer = await BadgesFor(w.Reviewer.Id, Statuses.AppUserRole.Reviewer).GetAsync();

        Assert.True(reviewer.Late >= 1);
        Assert.Equal(0, reviewer.Escalations);                 // only a manager has escalations waiting
        Assert.Equal("/admin/review-assign", reviewer.BellHref);
        Assert.EndsWith("to review", reviewer.BellText);
    }

    [Fact]
    public async Task A_reviewer_sees_their_queue_and_what_they_reviewed_today()
    {
        var w = await SetUpWorldAsync();
        var reports = Get<IReportService>();
        var waiting = (await reports.CreateAsync(w.Resident.Id, Spot("Deep pothole by the bakery", "The hole is growing every day.", 32.55m, 35.85m, w.Category.Id))).Value;
        await ChangeAsync(db => db.Reports.Single(r => r.Id == waiting.Id).Priority = Statuses.ReportPriority.Critical);
        await AssignedJobAsync(w);                            // a second report, assigned by the reviewer
        Clock.Advance(TimeSpan.FromHours(3));

        var card = (await BadgesFor(w.Reviewer.Id, Statuses.AppUserRole.Reviewer).GetAsync()).Work;

        Assert.NotNull(card);
        Assert.Equal("Your queue", card.Title);
        Assert.Equal(1, card.Lines.Single(l => l.Text == "to review").Count);
        var urgent = card.Lines.Single(l => l.Text == "critical or high");
        Assert.Equal(1, urgent.Count);
        Assert.True(urgent.Alert);
        Assert.Equal(["You reviewed 1 report today.", "The oldest report has waited 3 hours."], card.Today);
    }

    [Fact]
    public async Task A_supervisor_sees_their_checks_and_a_manager_has_no_card()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);

        var before = (await BadgesFor(w.Supervisor.Id, Statuses.AppUserRole.Supervisor).GetAsync()).Work!;
        Assert.Equal(1, before.Lines.Single(l => l.Text == "waiting for your check").Count);
        Assert.Equal(["You checked 0 jobs today."], before.Today);

        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        var after = (await BadgesFor(w.Supervisor.Id, Statuses.AppUserRole.Supervisor).GetAsync()).Work!;
        Assert.Equal(0, after.Lines.Single(l => l.Text == "waiting for your check").Count);
        Assert.Equal(["You checked 1 job today."], after.Today);

        Assert.Null((await BadgesFor(w.Manager.Id, Statuses.AppUserRole.Manager).GetAsync()).Work);
    }

    [Fact]
    public void Waiting_time_reads_plainly()
    {
        Assert.Equal("under a minute", StaffBadgeService.Waited(TimeSpan.FromSeconds(20)));
        Assert.Equal("12 min", StaffBadgeService.Waited(TimeSpan.FromMinutes(12)));
        Assert.Equal("1 hour", StaffBadgeService.Waited(TimeSpan.FromMinutes(75)));
        Assert.Equal("2 days", StaffBadgeService.Waited(TimeSpan.FromHours(50)));
    }
}
