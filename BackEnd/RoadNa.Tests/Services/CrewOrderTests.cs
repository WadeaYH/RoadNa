using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.LiveRecords;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;
using Order = RoadNa.Web.Infrastructure.Statuses.WorkOrderStatus;
using Urgency = RoadNa.Web.Infrastructure.Statuses.ReportPriority;

namespace RoadNa.Tests.Services;

/// <summary>The rule itself: which job a crew does next, and the few words that say why.</summary>
public sealed class CrewOrderTests
{
    /// <summary>Monday 11:00 in Jordan.</summary>
    private static readonly DateTime Now = new(2098, 3, 10, 8, 0, 0, DateTimeKind.Utc);
    private const decimal Here = 32.5500m, Near = 32.5550m, Far = 32.6000m;   // 0, about 560 and about 5,600 metres

    private static CrewJobPoint Job(int id, double hoursLeft, string status = Order.Assigned, string priority = Urgency.Medium, decimal lat = Far, bool paused = false) =>
        new(id, 1, status, priority, Now.AddHours(hoursLeft), lat, 35.85m, paused);

    private static string Say(IReadOnlyCollection<CrewJobPoint> jobs, CrewPlace? place = null) =>
        string.Join(" | ", CrewOrder.Sort(jobs, place, Now).Select(t => $"{t.Number}:{t.OrderId} {t.Words(Now)}".TrimEnd()));

    [Theory]
    [InlineData(CrewReason.Close, "Close to you", "Number 2 in their order, close to the crew")]
    [InlineData(CrewReason.Soon, "2 h left", "Number 2 in their order, 2 h left")]
    [InlineData(CrewReason.Paused, "Paused for an emergency", "Number 2 in their order, paused for an emergency")]
    [InlineData(CrewReason.Late, "Late", "Number 2 in their order")]
    [InlineData(CrewReason.Emergency, "Emergency", "Number 2 in their order")]
    [InlineData(null, null, "Number 2 in their order")]
    public void Staff_read_the_same_number_and_never_the_same_thing_twice(CrewReason? why, string? crew, string staff)
    {
        var turn = new CrewTurn(7, 1, 2, 3, why, Now.AddMinutes(125));

        Assert.Equal(crew, turn.Words(Now));
        Assert.Equal(staff, RoadNa.Web.Areas.Team.ViewModels.StaffTasksPage.Place(turn, Now));
    }

    [Fact]
    public void The_job_they_are_on_then_an_emergency_then_a_job_that_came_back_then_late_then_the_deadline() =>
        Assert.Equal("1:6 | 2:5 Emergency | 3:4 Sent back | 4:3 Late | 5:2 Late | 6:7 1 h left | 7:1",
            Say([Job(1, 30), Job(2, -1), Job(3, -5), Job(4, 40, Order.SentBack), Job(5, 50, priority: Urgency.Critical), Job(6, 60, Order.OnWay), Job(7, 1)]));

    [Fact]
    public void A_paused_job_stands_after_what_is_urgent_and_before_all_the_others()
    {
        Assert.Equal("1:4 Emergency | 2:5 Sent back | 3:3 Late | 4:2 2 h left | 5:6 Paused for an emergency | 6:1",
            Say([Job(1, 5), Job(2, 2.5), Job(3, -1), Job(4, 50, priority: Urgency.Critical), Job(5, 40, Order.SentBack), Job(6, 90, paused: true)]));
        // Late or short of time says more than paused, and a close job of today does not pass it.
        Assert.Equal("1:1 Late | 2:2 2 h left", Say([Job(1, -1, paused: true), Job(2, 2.5, paused: true)]));
        Assert.Equal("1:3 Paused for an emergency | 2:2 Close to you | 3:1", Say([Job(1, 5), Job(2, 8, lat: Near), Job(3, 90, paused: true)], new(Here, 35.85m)));
        Assert.Equal("1:2 Paused for an emergency | 2:1 Paused for an emergency", Say([Job(1, 60, paused: true), Job(2, 50, paused: true)]));
    }

    [Fact]
    public void A_job_with_one_hour_left_goes_first_even_when_it_was_given_last() =>
        Assert.Equal("1:9 1 h left | 2:1 | 3:2", Say([Job(1, 30), Job(2, 50), Job(9, 1)]));

    [Fact]
    public void A_close_job_goes_first_on_the_same_day_only()
    {
        var place = new CrewPlace(Here, 35.85m);
        Assert.Equal("1:2 Close to you | 2:1", Say([Job(1, 5), Job(2, 8, lat: Near)], place));      // both today
        Assert.Equal("1:1 | 2:2", Say([Job(1, 5), Job(2, 30, lat: Near)], place));                  // the close one is due tomorrow
        Assert.Equal("1:1 | 2:2", Say([Job(1, 5), Job(2, 8, lat: Near)]));                          // nobody knows where they are
    }

    [Fact]
    public void A_close_job_never_goes_before_one_with_less_than_three_hours_left()
    {
        var place = new CrewPlace(Here, 35.85m);
        Assert.Equal("1:1 2 h left | 2:2", Say([Job(1, 2.9), Job(2, 8, lat: Near)], place));
        Assert.Equal("1:2 Close to you | 2:1", Say([Job(1, 3), Job(2, 8, lat: Near)], place));
    }

    [Fact]
    public void The_day_is_the_day_in_Jordan()
    {
        // 23:00 and 01:00 in Jordan are both 10 March in UTC (20:00 and 22:00), but two days for the crew.
        var place = new CrewPlace(Here, 35.85m);
        Assert.Equal("1:1 | 2:2", Say([Job(1, 12), Job(2, 14, lat: Near)], place));
    }

    [Fact]
    public void Close_is_measured_from_the_job_they_are_on_and_not_from_the_vehicle()
    {
        var atTheFarSide = new CrewPlace(Far, 35.85m);
        Assert.Equal("1:3 | 2:2 Close to you | 3:1", Say([Job(1, 5), Job(2, 8, lat: Near), Job(3, 20, Order.InProgress, lat: Here)], atTheFarSide));
    }

    [Fact]
    public void Close_is_said_only_when_it_changes_something()
    {
        var place = new CrewPlace(Here, 35.85m);
        Assert.Equal("1:1 | 2:2", Say([Job(1, 5, lat: Near), Job(2, 8, lat: Near)], place));        // both are close: the earlier deadline
        Assert.Equal("1:1 | 2:2", Say([Job(1, 5, lat: Near), Job(2, 8)], place));                   // it was first anyway
        Assert.Equal("1:2 Close to you | 2:3 Close to you | 3:1", Say([Job(1, 4), Job(2, 5, lat: Near), Job(3, 8, lat: Near)], place));
        Assert.Equal("1:2 Late | 2:1", Say([Job(1, 4), Job(2, -1, lat: Near)], place));             // late wins
        Assert.Equal("1:1", Say([Job(1, 5, lat: Near)], place));
    }

    [Theory]
    [InlineData(2.99, "2 h left")]
    [InlineData(1, "1 h left")]
    [InlineData(0.99, "59 min left")]
    [InlineData(0.001, "1 min left")]
    [InlineData(-0.001, "Late")]
    public void The_time_left_is_never_rounded_up(double hours, string words) => Assert.Equal($"1:1 {words}", Say([Job(1, hours)]));

    [Fact]
    public void The_place_is_the_one_of_the_last_change_so_the_list_does_not_jump_while_they_drive()
    {
        CrewJobPoint[] jobs = [Job(1, 5), Job(2, 8)];
        var changed = Now.AddMinutes(-90);
        Assert.Equal(changed, CrewOrder.WorkedOutAt(jobs, changed, Now));
        Assert.Equal(changed, CrewOrder.WorkedOutAt(jobs, changed, Now.AddMinutes(20)));            // time alone changes nothing
        Assert.Equal(jobs[0].DueAt.AddHours(-3), CrewOrder.WorkedOutAt(jobs, changed, Now.AddHours(2.5)));   // job 1 came under 3 hours
    }

    [Fact]
    public void The_vehicle_is_asked_only_when_it_can_change_something()
    {
        Assert.True(CrewOrder.NeedsVehicle([Job(1, 5), Job(2, 8)], Now));
        Assert.False(CrewOrder.NeedsVehicle([Job(1, 5), Job(2, 30)], Now));
        Assert.False(CrewOrder.NeedsVehicle([Job(1, 5), Job(2, 8), Job(3, 9, Order.Arrived)], Now));
    }
}

/// <summary>One order everywhere: the crew's own list, the chat, the maps and the staff pages.</summary>
public class CrewOrderServiceTests : ServiceTest
{
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;

    private async Task<int> JobAsync(World w, string title, double hoursLeft, decimal lat)
    {
        var (_, order) = await AssignedJobAsync(w, lat, title);
        await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == order).DueAt = Now.AddHours(hoursLeft));
        return order;
    }

    private async Task<string> MineAsync(World w) =>
        string.Join(" | ", (await Get<ITaskBoardService>().GetTasksAsync(w.Member.Id, allCrews: false)).Todo.Select(c => $"{c.Turn!.Number} {c.Report.Title} {c.Turn.Words(Now)}".TrimEnd()));

    [Fact]
    public async Task Every_page_shows_the_same_order()
    {
        var w = await SetUpWorldAsync();
        var later = await JobAsync(w, "Later job", 30, 32.51m);
        var late = await JobAsync(w, "Late job", -2, 32.52m);
        var later2 = await JobAsync(w, "Very late job", -6, 32.53m);
        var urgent = await JobAsync(w, "Emergency job", 20, 32.54m);
        var soon = await JobAsync(w, "Given last", 1, 32.55m);
        await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == urgent).Report.Priority = Urgency.Critical);   // a crew with an emergency gets no more jobs
        int[] expected = [urgent, later2, late, soon, later];

        Assert.Equal("1 Emergency job Emergency | 2 Very late job Late | 3 Late job Late | 4 Given last 1 h left | 5 Later job", await MineAsync(w));

        var staff = await Get<ITaskBoardService>().GetStaffTasksAsync(w.Team.Id, 1, 1);
        Assert.Equal(expected, staff.Todo.Items.Select(c => c.Order.Id));
        Assert.Equal([1, 2, 3, 4, 5], staff.Todo.Items.Select(c => c.Turn!.Number));

        var sheet = (await Get<ICrewBoardService>().GetCrewAsync(w.Manager.Id, w.Team.Id, 1))!;
        Assert.Equal(expected, sheet.Jobs.Select(j => j.OrderId));
        Assert.Equal(urgent, sheet.Job!.OrderId);

        var map = Assert.Single((await Get<ILiveMapService>().GetAsync(w.Manager.Id, w.City.Id)).Crews, c => c.Id == w.Team.Id);
        var codes = expected.Select(id => Get<IWorkOrderRepository>().FindAsync(id).Result!.ReportId).Select(id => Get<IReportRepository>().FindAsync(id).Result!.Reference);
        Assert.Equal(codes, map.Plan);

        Assert.Equal("Emergency job", Assert.Single((await Get<ITrendService>().GetAsync()).Crews, c => c.TeamId == w.Team.Id).Title);
    }

    [Fact]
    public async Task Extra_time_moves_a_job_back_and_a_sent_back_job_goes_up()
    {
        var w = await SetUpWorldAsync();
        var first = await JobAsync(w, "First job", 5, 32.51m);
        await JobAsync(w, "Second job", 30, 32.52m);
        Assert.Equal("1 First job | 2 Second job", await MineAsync(w));

        Assert.True((await Get<IEscalationService>().ExtendDeadlineAsync(first, w.Supervisor.Id, Now.AddHours(60), Statuses.DeadlineExtensionReason.Materials)).Succeeded);
        Assert.Equal("1 Second job | 2 First job", await MineAsync(w));

        await SubmitJobAsync(w, first, hoursOnSite: 0.5);
        Assert.Equal("1 Second job", await MineAsync(w));
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(first, w.Supervisor.Id, "Edges still broken.")).Succeeded);
        Assert.Equal("1 First job Sent back | 2 Second job", await MineAsync(w));
    }

    [Fact]
    public async Task A_job_paused_for_an_emergency_waits_behind_what_is_urgent_and_before_the_rest()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.SlaTargets.Add(new() { MunicipalityId = w.City.Id, Priority = Urgency.Critical, FixHours = 8, RespondHours = 1 }));
        await JobAsync(w, "Later job", 30, 32.51m);
        await JobAsync(w, "Late job", -2, 32.52m);
        await JobAsync(w, "Soon job", 1, 32.53m);
        var stopped = await JobAsync(w, "Stopped job", 60, 32.54m);                              // the last deadline of all
        Assert.Equal("1 Late job Late | 2 Soon job 1 h left | 3 Later job | 4 Stopped job", await MineAsync(w));
        var work = Get<IWorkOrderService>();
        Assert.True((await work.OnMyWayAsync(stopped, w.Leader.Id)).Succeeded);

        var report = (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Traffic light fell", "It needs a crew.", 32.61m, 35.8469m, w.Category.Id))).Value.Id;
        var pulled = (await Get<IReviewService>().AssignAsync(report, w.Reviewer.Id, priority: Urgency.Critical)).Value;
        Assert.Equal(stopped, pulled.PausedOrder!.Id);
        Assert.Equal("1 Traffic light fell Emergency | 2 Late job Late | 3 Soon job 1 h left | 4 Stopped job Paused for an emergency | 5 Later job", await MineAsync(w));

        // It stays there while they drive to the emergency, and is an ordinary job again when they set out for it.
        Assert.True((await work.OnMyWayAsync(pulled.Order!.Id, w.Leader.Id)).Succeeded);
        Assert.Equal("1 Traffic light fell | 2 Late job Late | 3 Soon job 1 h left | 4 Stopped job Paused for an emergency | 5 Later job", await MineAsync(w));
        await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == pulled.Order.Id).Status = Order.Approved);
        Assert.True((await work.OnMyWayAsync(stopped, w.Leader.Id)).Succeeded);
        Assert.Equal("1 Stopped job | 2 Late job Late | 3 Soon job 1 h left | 4 Later job", await MineAsync(w));
    }

    [Fact]
    public async Task The_vehicle_counts_only_with_a_fresh_place_and_the_list_stays_still_while_it_drives()
    {
        var w = await SetUpWorldAsync();
        await JobAsync(w, "Far away", 6, 32.60m);
        await JobAsync(w, "Next door", 8, 32.51m);
        Assert.Equal("1 Far away | 2 Next door", await MineAsync(w));                              // no place known

        async Task DriveAsync(decimal lat, int minutesFromNow) => await ChangeAsync(db =>
        {
            var team = db.Teams.Single(t => t.Id == w.Team.Id);
            if (team.VehicleId is null) { team.Vehicle = new Vehicle { DepartmentId = team.DepartmentId, Plate = $"CO-{w.Team.Id}", Kind = Statuses.VehicleKind.Van }; db.SaveChanges(); }
            db.VehiclePositions.Add(new VehiclePosition { VehicleId = team.VehicleId!.Value, Lat = lat, Lng = 35.8469m, RecordedAt = Now.AddMinutes(minutesFromNow) });
        });
        await DriveAsync(32.51m, -40);
        Assert.Equal("1 Far away | 2 Next door", await MineAsync(w));                              // too old when the jobs were given
        await DriveAsync(32.51m, -2);
        Assert.Equal("1 Next door Close to you | 2 Far away", await MineAsync(w));

        Clock.Advance(TimeSpan.FromMinutes(30));
        await DriveAsync(32.60m, 0);                                                      // now beside the other job
        Assert.Equal("1 Next door Close to you | 2 Far away", await MineAsync(w));                 // and nothing jumps

        Clock.Advance(TimeSpan.FromMinutes(1));
        await JobAsync(w, "New one", 40, 32.55m);                                             // something happened: worked out again
        Assert.Equal("1 Far away | 2 Next door | 3 New one", await MineAsync(w));
    }

    [Fact]
    public async Task One_crews_order_says_nothing_about_another_crew_or_city()
    {
        var w = await SetUpWorldAsync();
        var mine = await JobAsync(w, "My job", 5, 32.51m);
        var other = await SetUpWorldAsync("TB");
        var theirs = await JobAsync(other, "Their job", 1, 32.52m);

        var turns = await new CrewOrderService(new CrewOrderRepository(AsCity(w.City.Id)), Clock).GetAsync();
        Assert.Equal(1, turns.Of(mine)!.Number);
        Assert.Null(turns.Of(theirs));
        Assert.Equal(1, (await Get<ICrewOrderService>().GetAsync([other.Team.Id])).Of(theirs)!.Number);
    }
}
