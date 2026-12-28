using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The week plan of the crews. The clock of these tests starts on Monday 10 March 2098, 11 am in Jordan.</summary>
public class ShiftTests : ServiceTest
{
    private const string Day = Statuses.ShiftKind.Day, Evening = Statuses.ShiftKind.Evening, OnCall = Statuses.ShiftKind.OnCall, Off = Statuses.ShiftKind.Off;
    private static readonly DateOnly Monday = new(2098, 3, 10), Sunday = new(2098, 3, 9);

    private IShiftService Shifts => Get<IShiftService>();

    private async Task PutAsync(World w, DateOnly day, string? kind, string? seen = null)
    {
        var saved = await Shifts.SaveAsync(w.Manager.Id, w.Team.Id, day, kind, seen);
        Assert.True(saved.Succeeded, saved.Error);
    }

    /// <summary>A day that was planned some time ago: past days cannot be planned through the service.</summary>
    private Task PastAsync(World w, DateOnly day, string kind, Team? team = null, DateTime? start = null, DateTime? end = null) => ChangeAsync(db =>
    {
        var (from, to) = ShiftTimes.On(day, ShiftTimes.Find(kind)!);
        db.TeamShifts.Add(new TeamShift { TeamId = (team ?? w.Team).Id, Day = day, Kind = kind, StartsAt = start ?? from, EndsAt = end ?? to, ChangedById = w.Manager.Id, ChangedAt = Clock.GetUtcNow().UtcDateTime });
    });

    private async Task<ShiftWeek> WeekAsync(AppUser who, DateOnly? day = null) => (await Shifts.GetWeekAsync(who.Id, day))!;

    [Fact]
    public async Task A_day_is_saved_with_its_own_times_and_who_chose_it()
    {
        var w = await SetUpWorldAsync();
        await PutAsync(w, Monday, Day);
        await PutAsync(w, Monday.AddDays(1), Evening);
        await PutAsync(w, Monday.AddDays(2), OnCall);
        await PutAsync(w, Monday.AddDays(3), Off);

        var rows = await Fresh().TeamShifts.Where(s => s.TeamId == w.Team.Id).OrderBy(s => s.Day).ToListAsync();
        Assert.Equal([Day, Evening, OnCall, Off], rows.Select(r => r.Kind));
        Assert.Equal((new DateTime(2098, 3, 10, 4, 0, 0), new DateTime(2098, 3, 10, 12, 0, 0)), (rows[0].StartsAt!.Value, rows[0].EndsAt!.Value));     // 7 am to 3 pm in Jordan
        Assert.Equal((new DateTime(2098, 3, 11, 12, 0, 0), new DateTime(2098, 3, 11, 20, 0, 0)), (rows[1].StartsAt!.Value, rows[1].EndsAt!.Value));   // 3 to 11 pm
        Assert.All(rows.Skip(2), r => Assert.True(r.StartsAt is null && r.EndsAt is null));
        Assert.All(rows, r => Assert.Equal(((int?)w.Manager.Id, (DateTime?)Clock.GetUtcNow().UtcDateTime), (r.ChangedById, r.ChangedAt)));
    }

    [Fact]
    public async Task Not_planned_is_no_row_and_off_is_a_row()
    {
        var w = await SetUpWorldAsync();
        await PutAsync(w, Monday, Off);

        var days = Assert.Single((await WeekAsync(w.Manager)).Crews).Days;
        Assert.Equal(Off, days[1].Plan!.Kind);
        Assert.Null(days[2].Plan);
        Assert.Equal(("Off", "off", "Not planned", "none"), (ShiftsPage.Words(days[1]).Name, ShiftsPage.Look(days[1]), ShiftsPage.Words(days[2]).Name, ShiftsPage.Look(days[2])));

        await PutAsync(w, Monday, "", seen: Off);   // clear this day
        Assert.False(await Fresh().TeamShifts.AnyAsync(s => s.TeamId == w.Team.Id));
    }

    [Fact]
    public async Task The_second_of_two_managers_is_told_and_nothing_is_overwritten()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Manager.Id).FullName = "Rana Al-Khatib");
        var second = await AddUserAsync(w.City, Statuses.AppUserRole.Manager);
        await PutAsync(w, Monday, Evening);                                                       // both pages showed "not planned"

        var late = await Shifts.SaveAsync(second.Id, w.Team.Id, Monday, Day, seen: "");
        Assert.True(!late.Succeeded && late.Stale);
        Assert.Contains("Rana Al-Khatib changed this day to Evening", late.Error);
        Assert.Contains("Nothing was saved", late.Error);
        Assert.Equal(Evening, (await Fresh().TeamShifts.SingleAsync(s => s.TeamId == w.Team.Id)).Kind);

        Assert.True((await Shifts.SaveAsync(second.Id, w.Team.Id, Monday, Day, seen: Evening)).Succeeded);   // now they saw it
        var cleared = await Shifts.SaveAsync(w.Manager.Id, w.Team.Id, Monday, "", seen: Evening);
        Assert.True(cleared.Stale);
        await PutAsync(w, Monday, "", seen: Day);
        Assert.Contains("cleared this day", (await Shifts.SaveAsync(second.Id, w.Team.Id, Monday, Off, seen: Day)).Error);
    }

    [Fact]
    public async Task The_database_refuses_a_second_plan_for_a_crew_and_a_day_and_a_shift_without_times()
    {
        var w = await SetUpWorldAsync();
        await PastAsync(w, Monday, Day);
        async Task<string> Refused(string kind, DateTime? at, DateOnly day)
        {
            await using var db = As();
            db.TeamShifts.Add(new TeamShift { TeamId = w.Team.Id, Day = day, Kind = kind, StartsAt = at, EndsAt = at?.AddHours(8), ChangedById = w.Manager.Id, ChangedAt = DateTime.UtcNow });
            return ((SqlException)(await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync())).InnerException!).Message;
        }
        Assert.Contains("UX_team_shift_day", await Refused(Off, null, Monday));
        Assert.Contains("CK_team_shift_times", await Refused(Day, null, Monday.AddDays(1)));
        Assert.Contains("CK_team_shift_times", await Refused(Off, DateTime.UtcNow, Monday.AddDays(1)));
        Assert.Contains("CK_team_shift_kind", await Refused("night", null, Monday.AddDays(1)));
    }

    [Fact]
    public async Task Past_days_can_be_read_but_not_changed()
    {
        var w = await SetUpWorldAsync();
        await PastAsync(w, Sunday, Day);

        foreach (var kind in new[] { Off, "" }) Assert.Contains("Past days", (await Shifts.SaveAsync(w.Manager.Id, w.Team.Id, Sunday, kind, Day)).Error);
        var days = Assert.Single((await WeekAsync(w.Manager)).Crews).Days;
        Assert.Equal(Day, days[0].Plan!.Kind);
        Assert.Equal([false, true, true, true, true, true, true], days.Select(d => d.CanChange));   // today can still be changed
        Assert.Contains("weeks ahead", (await Shifts.SaveAsync(w.Manager.Id, w.Team.Id, Sunday.AddDays(7 * 9), Day, "")).Error);
        await PutAsync(w, Sunday.AddDays(7 * 8 + 6), Day);                                            // the last Saturday
    }

    [Fact]
    public async Task The_week_is_sunday_to_saturday_in_jordan_time()
    {
        var w = await SetUpWorldAsync();
        Assert.Equal((Sunday, Monday), ((await WeekAsync(w.Manager)).Start, (await WeekAsync(w.Manager)).Today));
        Assert.Equal(Sunday, (await WeekAsync(w.Manager, Sunday.AddDays(6))).Start);
        Assert.Equal(Sunday.AddDays(7), (await WeekAsync(w.Manager, Sunday.AddDays(7))).Start);

        Clock.Advance(new DateTime(2098, 3, 15, 20, 59, 0) - Clock.GetUtcNow().UtcDateTime);          // Saturday 11:59 pm in Jordan
        Assert.Equal(Sunday, (await WeekAsync(w.Manager)).Start);
        Clock.Advance(TimeSpan.FromMinutes(1));                                                       // midnight there, still Saturday in UTC
        Assert.Equal(Sunday.AddDays(7), (await WeekAsync(w.Manager)).Start);
    }

    [Fact]
    public async Task A_strange_week_in_the_address_stays_within_the_limits()
    {
        var w = await SetUpWorldAsync();
        Assert.Equal(Sunday.AddDays(-7 * ShiftService.WeeksBack), (await WeekAsync(w.Manager, DateOnly.MinValue)).Start);
        Assert.Equal(Sunday.AddDays(7 * ShiftService.WeeksAhead), (await WeekAsync(w.Manager, DateOnly.MaxValue)).Start);
        foreach (var day in new[] { DateOnly.MinValue, DateOnly.MaxValue }) Assert.False((await Shifts.CopyLastWeekAsync(w.Manager.Id, day)).Succeeded);
        foreach (var day in new[] { DateOnly.MinValue, DateOnly.MaxValue }) Assert.False((await Shifts.SaveAsync(w.Manager.Id, w.Team.Id, day, Day, "")).Succeeded);
    }

    [Fact]
    public async Task Copy_last_week_fills_only_days_that_are_not_planned_yet()
    {
        var w = await SetUpWorldAsync();
        for (var i = -7; i < -1; i++) await PastAsync(w, Sunday.AddDays(i), i == -4 ? Evening : Day);   // Sunday to Friday; Saturday was not planned
        await PutAsync(w, Monday.AddDays(1), Off);                                                      // "off" is a plan, so it stays

        Assert.Equal(4, (await WeekAsync(w.Manager)).CanCopy);
        var copied = await Shifts.CopyLastWeekAsync(w.Manager.Id, Sunday);

        Assert.Equal((true, 4), (copied.Succeeded, copied.Days));
        var days = Assert.Single((await WeekAsync(w.Manager)).Crews).Days;
        Assert.Equal([null, Day, Off, Evening, Day, Day, null], days.Select(d => d.Plan?.Kind));        // the past Sunday stays empty, and so does Saturday
        Assert.Equal(new DateTime(2098, 3, 12, 12, 0, 0), days[3].Plan!.StartsAt);
        var again = await Shifts.CopyLastWeekAsync(w.Manager.Id, Sunday);
        Assert.True(!again.Succeeded && again.Error.Contains("nothing to copy"));
        Assert.Contains("Past days", (await Shifts.CopyLastWeekAsync(w.Manager.Id, Sunday.AddDays(-1))).Error);
    }

    [Fact]
    public async Task A_copied_day_gets_the_times_of_now_and_an_old_day_keeps_its_own()
    {
        var w = await SetUpWorldAsync();
        var before = Monday.AddDays(-7);
        await PastAsync(w, before, Day, start: new DateTime(2098, 3, 3, 5, 0, 0), end: new DateTime(2098, 3, 3, 14, 30, 0));   // as if a shift was 8 am to 5:30 pm then
        Assert.True((await Shifts.CopyLastWeekAsync(w.Manager.Id, Monday)).Succeeded);

        var old = Assert.Single((await WeekAsync(w.Manager, before)).Crews);
        Assert.Equal(("8 am to 5:30 pm", 9.5), (ShiftsPage.Words(old.Days[1]).Times, old.Hours));
        Assert.Equal("7 am to 3 pm", ShiftsPage.Words(Assert.Single((await WeekAsync(w.Manager)).Crews).Days[1]).Times);
    }

    [Fact]
    public async Task Planned_hours_are_a_simple_sum_without_on_call()
    {
        var w = await SetUpWorldAsync();
        await PastAsync(w, Sunday, Day);
        await PutAsync(w, Monday, Evening);
        await PutAsync(w, Monday.AddDays(1), OnCall);
        await PutAsync(w, Monday.AddDays(2), Off);
        var crew = Assert.Single((await WeekAsync(w.Manager)).Crews);
        Assert.Equal((16, 1, "16 h"), (crew.Hours, crew.OnCall, ShiftsPage.Hours(crew)));
    }

    [Fact]
    public async Task Who_may_change_it_and_who_only_reads_their_own_crews()
    {
        var w = await SetUpWorldAsync();
        var otherSupervisor = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        var other = await AddTeamAsync(w.Department, await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader), otherSupervisor);
        await PutAsync(w, Monday, Day);

        Assert.Equal(2, (await WeekAsync(w.Manager)).Crews.Count);
        var own = await WeekAsync(w.Supervisor);
        Assert.Equal(w.Team.Id, Assert.Single(own.Crews).Id);
        Assert.True(!own.Everything && own.CanCopy == 0 && own.Crews[0].Days.All(d => !d.CanChange));
        Assert.Equal(other.Id, Assert.Single((await WeekAsync(otherSupervisor)).Crews).Id);

        foreach (var person in new[] { w.Supervisor, w.Reviewer, w.Leader, w.Member, w.Resident })
        {
            Assert.False((await Shifts.SaveAsync(person.Id, w.Team.Id, Monday, Off, Day)).Succeeded);
            Assert.False((await Shifts.CopyLastWeekAsync(person.Id, Sunday)).Succeeded);
        }
        foreach (var person in new[] { w.Reviewer, w.Leader, w.Member, w.Resident }) Assert.Null(await Shifts.GetWeekAsync(person.Id, null));
        Assert.Equal(Day, (await Fresh().TeamShifts.SingleAsync(s => s.TeamId == w.Team.Id)).Kind);
    }

    [Fact]
    public async Task Each_city_has_its_own_plan_and_the_super_admin_works_in_one()
    {
        var w = await SetUpWorldAsync();
        var far = await SetUpWorldAsync("TB");
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        await PutAsync(far, Monday, Evening);

        Assert.False((await Shifts.SaveAsync(w.Manager.Id, far.Team.Id, Monday, Day, Evening)).Succeeded);
        Assert.Equal(w.Team.Id, Assert.Single((await WeekAsync(w.Manager)).Crews).Id);
        Assert.Empty(await SignedIn(w.Manager).GetRequiredService<IRepository<TeamShift>>().ListAsync(_ => true));   // the filter of the city

        var there = SignedInTo(admin, w.City.Id).GetRequiredService<IShiftService>();
        Assert.True((await there.SaveAsync(admin.Id, w.Team.Id, Monday, Day, "")).Succeeded);
        Assert.Equal(w.Team.Id, Assert.Single((await there.GetWeekAsync(admin.Id, null))!.Crews).Id);
        // The super admin is in no city, so the manager reads the plan without their name.
        var mine = SignedIn(w.Manager).GetRequiredService<IShiftService>();
        var day = Assert.Single((await mine.GetWeekAsync(w.Manager.Id, null))!.Crews).Days[1];
        Assert.Equal((Day, null), (day.Plan!.Kind, day.Plan.ChangedBy));
        Assert.Contains("Someone else changed this day to Day", (await mine.SaveAsync(w.Manager.Id, w.Team.Id, Monday, Off, "")).Error);
        Assert.Null(await Shifts.GetWeekAsync(admin.Id, null));   // no city chosen
    }

    [Fact]
    public async Task A_closed_crew_stays_in_its_old_weeks_and_is_not_in_new_ones()
    {
        var w = await SetUpWorldAsync();
        await PastAsync(w, Sunday, Day);
        await PutAsync(w, Monday, Evening);
        await PutAsync(w, Monday.AddDays(2), Day);
        await PutAsync(w, Monday.AddDays(7), Day);
        await ChangeAsync(db => { var team = db.Teams.Single(t => t.Id == w.Team.Id); team.ClosedAt = Clock.GetUtcNow().UtcDateTime; team.ClosedById = w.Manager.Id; });

        var crew = Assert.Single((await WeekAsync(w.Manager)).Crews);
        Assert.True(crew.Closed && crew.Days.All(d => !d.CanChange));
        Assert.Equal([Day, Evening, null, null, null, null, null], crew.Days.Select(d => d.Plan?.Kind));   // nothing after the day it closed
        Assert.Equal((16, "Closed"), (crew.Hours, ShiftsPage.Words(crew.Days[3]).Name));
        Assert.Empty((await WeekAsync(w.Manager, Monday.AddDays(7))).Crews);
        Assert.Empty((await WeekAsync(w.Manager, Monday.AddDays(-7))).Crews);                                // no plan there
        Assert.True((await Shifts.SaveAsync(w.Manager.Id, w.Team.Id, Monday, Off, Evening)).Stale);
        Assert.False((await Shifts.CopyLastWeekAsync(w.Manager.Id, Monday.AddDays(7))).Succeeded);
    }

    /// <summary>Everything here is undone with the test's transaction.</summary>
    [Fact]
    public async Task The_migration_keeps_an_old_day_shift_and_stops_at_any_other_old_row()
    {
        var w = await SetUpWorldAsync();
        await PastAsync(w, Monday, Off);
        await using var db = As();
        var sql = db.GetService<IMigrationsSqlGenerator>();
        async Task RunAsync(IReadOnlyList<MigrationOperation> steps) { foreach (var command in sql.Generate(steps)) await db.Database.ExecuteSqlRawAsync(command.CommandText); }
        Task<int> RowsAsync() => db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM [team_shift]").SingleAsync();
        var plan = new RoadNa.Web.Migrations.ShiftPlan { ActiveProvider = db.Database.ProviderName! };

        await RunAsync(plan.DownOperations);
        Assert.Equal(0, await RowsAsync());
        await RunAsync(plan.UpOperations);                                                        // empty: it works
        Assert.False(await db.TeamShifts.AnyAsync());
        await RunAsync(plan.DownOperations);
        Task OldRowAsync(DateTime from, DateTime to) => db.Database.ExecuteSqlAsync($"INSERT INTO [team_shift] ([team_id], [starts_at], [ends_at]) VALUES ({w.Team.Id}, {from}, {to})");
        DateTime At(int day, int hour) => new(2026, 12, day, hour, 0, 0);

        // An old row with the times of the day shift is kept as a Day plan; who made it is not known.
        await OldRowAsync(At(23, 4), At(23, 12));
        await RunAsync(plan.UpOperations);
        var kept = await db.TeamShifts.AsNoTracking().SingleAsync();
        Assert.Equal((w.Team.Id, new DateOnly(2026, 12, 23), Day, (DateTime?)At(23, 4), (DateTime?)At(23, 12)), (kept.TeamId, kept.Day, kept.Kind, kept.StartsAt, kept.EndsAt));
        Assert.Equal(((int?)null, (DateTime?)null), (kept.ChangedById, kept.ChangedAt));

        // Anything else stops before the first change: other times, or two for one day.
        foreach (var (from, to) in new[] { (At(1, 5), At(1, 13)), (At(1, 4), At(1, 11)), (At(24, 4), At(24, 12)) })
        {
            await RunAsync(plan.DownOperations);
            await OldRowAsync(At(24, 4), At(24, 12));
            await OldRowAsync(from, to);
            var stopped = await Assert.ThrowsAsync<SqlException>(() => RunAsync(plan.UpOperations.Take(1).ToList()));
            Assert.Contains("2 rows, 1 crews", stopped.Message);
            Assert.Contains("nothing was changed", stopped.Message);
            Assert.Equal(2, await RowsAsync());
            await db.Database.ExecuteSqlRawAsync("DELETE FROM [team_shift]");
            await RunAsync(plan.UpOperations);
        }
    }

    [Fact]
    public async Task A_crew_that_is_off_can_still_be_sent()
    {
        var w = await SetUpWorldAsync();
        await PutAsync(w, Monday, Off);
        var (_, order) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, order);
        Assert.Equal(w.Team.Id, (await Fresh().WorkOrders.SingleAsync(o => o.Id == order)).TeamId);
    }

    [Theory]
    [InlineData("2026-12-20", "2026-12-28", "20 to 26 December")]
    [InlineData("2026-12-27", "2026-12-28", "27 December to 2 January")]
    [InlineData("2027-01-03", "2026-12-28", "3 to 9 January 2027")]
    public void The_week_says_its_days(string start, string today, string title) =>
        Assert.Equal(title, new ShiftsPage(new ShiftWeek(DateOnly.Parse(start), DateOnly.Parse(today), default, default, true, [], 0)).Title);

    [Fact]
    public void A_choice_says_its_times_once()
    {
        var page = new ShiftsPage(new ShiftWeek(Sunday, Monday, default, default, true, [], 0));
        Assert.Equal(["7 am to 3 pm", "3 to 11 pm", null, null], ShiftTimes.All.Select(page.TimesOf));
        Assert.Equal((1, "/admin/shifts"), (page.FirstShown, (page with { Week = page.Week with { Start = Sunday.AddDays(7), Last = Sunday.AddDays(7), First = Sunday } }).Before));
    }
}
