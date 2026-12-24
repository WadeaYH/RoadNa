using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>Making, changing and closing crews, and moving people between them.</summary>
public class CrewAdminServiceTests : ServiceTest
{
    private ICrewAdminService Crews => Get<ICrewAdminService>();

    /// <summary>The world's crew made whole: the leader has a member row too, and there are two members besides the leader.</summary>
    private async Task<(World World, AppUser Second)> SetUpCrewAsync(string city = "TA")
    {
        var w = await SetUpWorldAsync(city);
        var second = await AddUserAsync(w.City, Statuses.AppUserRole.TeamMember);
        await ChangeAsync(db =>
        {
            db.TeamMembers.Add(new TeamMember { TeamId = w.Team.Id, UserId = w.Leader.Id });
            db.TeamMembers.Add(new TeamMember { TeamId = w.Team.Id, UserId = second.Id });
        });
        return (w, second);
    }

    private async Task<(AppUser Leader, List<AppUser> Members)> FreePeopleAsync(World w, int members = 2)
    {
        var leader = await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader);
        var people = new List<AppUser>();
        for (var i = 0; i < members; i++) people.Add(await AddUserAsync(w.City, Statuses.AppUserRole.TeamMember));
        return (leader, people);
    }

    private NewCrew Form(World w, AppUser leader, IEnumerable<AppUser> members, string name = "Roads Crew 9", AppUser? supervisor = null) =>
        new(name, w.Department.Id, leader.Id, members.Select(m => m.Id).ToList(), (supervisor ?? w.Supervisor).Id, null);

    private async Task<int> MakeCrewAsync(World w, int members = 2, string name = "Roads Crew 9", AppUser? supervisor = null)
    {
        var (leader, people) = await FreePeopleAsync(w, members);
        var made = await Crews.CreateAsync(w.Manager.Id, Form(w, leader, people, name, supervisor));
        Assert.True(made.Succeeded, made.Error);
        return made.Value;
    }

    private async Task<int> VersionAsync(int teamId) => (await Get<ICrewAdminRepository>().VersionsAsync([teamId]))[teamId];

    private async Task<List<int>> PeopleOfAsync(int teamId) =>
        await Fresh().TeamMembers.Where(m => m.TeamId == teamId).Select(m => m.UserId).ToListAsync();

    private async Task<PersonMove> MoveAsync(int userId, int? from, int? to) =>
        new(userId, to, null, from is int f ? await VersionAsync(f) : 0, to is int t ? await VersionAsync(t) : 0);

    private async Task<PersonMove> SwapAsync(int userId, int? mine, int otherId, int? theirs) =>
        new(userId, null, otherId, mine is int m ? await VersionAsync(m) : 0, theirs is int t ? await VersionAsync(t) : 0);

    [Fact]
    public async Task A_new_crew_needs_a_leader_two_members_and_a_supervisor_of_the_city()
    {
        var (w, _) = await SetUpCrewAsync();
        var (leader, members) = await FreePeopleAsync(w);

        Assert.False((await Crews.CreateAsync(w.Manager.Id, Form(w, leader, members.Take(1)))).Succeeded);   // one member only
        Assert.False((await Crews.CreateAsync(w.Manager.Id, Form(w, w.Leader, members))).Succeeded);         // the leader has a crew
        Assert.False((await Crews.CreateAsync(w.Manager.Id, Form(w, members[0], members))).Succeeded);       // a member cannot lead
        Assert.False((await Crews.CreateAsync(w.Manager.Id, Form(w, leader, members, supervisor: w.Reviewer))).Succeeded);
        Assert.False((await Crews.CreateAsync(w.Manager.Id, Form(w, leader, members, w.Team.Name))).Succeeded);
        Assert.False((await Crews.CreateAsync(w.Supervisor.Id, Form(w, leader, members))).Succeeded);
        Assert.False((await Crews.CreateAsync(w.Reviewer.Id, Form(w, leader, members))).Succeeded);

        var made = await Crews.CreateAsync(w.Manager.Id, Form(w, leader, members));

        Assert.True(made.Succeeded, made.Error);
        Assert.Equal(members.Select(m => m.Id).Append(leader.Id).Order(), (await PeopleOfAsync(made.Value)).Order());
        var db = Fresh();
        Assert.All(await db.StaffMembers.Where(s => s.UserId == leader.Id || s.UserId == members[0].Id).ToListAsync(), s => Assert.Equal(w.Department.Id, s.DepartmentId));
        var history = await db.CrewHistory.Where(h => h.TeamId == made.Value).ToListAsync();
        Assert.Equal(4, history.Count);                                                                      // made, and three people joined
        Assert.All(history, h => Assert.Equal((w.City.Id, w.Manager.Id), (h.MunicipalityId, h.ChangedById)));
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.UserId == leader.Id));
        Assert.Equal(0, await db.Notifications.CountAsync(n => n.UserId == w.Manager.Id));                   // not told about their own change
    }

    [Fact]
    public async Task A_move_keeps_two_members_and_is_written_in_the_history_of_both_crews()
    {
        var (w, second) = await SetUpCrewAsync();
        var other = await MakeCrewAsync(w);

        var refused = await Crews.MoveAsync(w.Manager.Id, await MoveAsync(second.Id, w.Team.Id, other));
        Assert.Equal($"{w.Team.Name} would have fewer than 2 members. Add another member to {w.Team.Name} first.", refused.Error);

        var third = await AddUserAsync(w.City, Statuses.AppUserRole.TeamMember);
        Assert.True((await Crews.MoveAsync(w.Manager.Id, await MoveAsync(third.Id, null, w.Team.Id))).Succeeded);
        var moved = await Crews.MoveAsync(w.Manager.Id, await MoveAsync(second.Id, w.Team.Id, other));

        Assert.True(moved.Succeeded, moved.Error);
        Assert.Contains(second.Id, await PeopleOfAsync(other));
        Assert.DoesNotContain(second.Id, await PeopleOfAsync(w.Team.Id));
        var lines = await Fresh().CrewHistory.Where(h => h.UserId == second.Id).Select(h => new { h.TeamId, h.What }).ToListAsync();
        Assert.Contains(lines, l => l.TeamId == w.Team.Id && l.What == Statuses.CrewChange.MemberLeft);
        Assert.Contains(lines, l => l.TeamId == other && l.What == Statuses.CrewChange.MemberJoined);
    }

    [Fact]
    public async Task A_short_crew_cannot_get_smaller_but_two_people_can_swap()
    {
        var w = await SetUpWorldAsync();   // the world's crew has one member: it is short
        await ChangeAsync(db => db.TeamMembers.Add(new TeamMember { TeamId = w.Team.Id, UserId = w.Leader.Id }));
        var other = await MakeCrewAsync(w);
        var theirs = (await Fresh().TeamMembers.Where(m => m.TeamId == other && m.User.Role == Statuses.AppUserRole.TeamMember).Select(m => m.UserId).FirstAsync());

        var refused = await Crews.MoveAsync(w.Manager.Id, await MoveAsync(w.Member.Id, w.Team.Id, null));
        Assert.StartsWith($"{w.Team.Name} is already short", refused.Error);

        var swapped = await Crews.MoveAsync(w.Manager.Id, await SwapAsync(w.Member.Id, w.Team.Id, theirs, other));

        Assert.True(swapped.Succeeded, swapped.Error);
        Assert.Contains(theirs, await PeopleOfAsync(w.Team.Id));
        Assert.Contains(w.Member.Id, await PeopleOfAsync(other));
    }

    [Fact]
    public async Task A_member_can_swap_with_someone_in_no_crew_and_leaders_swap_only_with_leaders()
    {
        var (w, second) = await SetUpCrewAsync();
        var other = await MakeCrewAsync(w);
        var otherLeader = (await Fresh().Teams.SingleAsync(t => t.Id == other)).LeaderId;
        var (freeLeader, free) = await FreePeopleAsync(w, 1);

        Assert.False((await Crews.MoveAsync(w.Manager.Id, await SwapAsync(w.Leader.Id, w.Team.Id, second.Id, w.Team.Id))).Succeeded);
        Assert.False((await Crews.MoveAsync(w.Manager.Id, await SwapAsync(second.Id, w.Team.Id, otherLeader, other))).Succeeded);
        Assert.False((await Crews.MoveAsync(w.Manager.Id, await MoveAsync(w.Leader.Id, w.Team.Id, null))).Succeeded);   // a leader is not taken out

        var outside = await Crews.MoveAsync(w.Manager.Id, await SwapAsync(second.Id, w.Team.Id, free[0].Id, null));
        Assert.True(outside.Succeeded, outside.Error);
        Assert.Contains(free[0].Id, await PeopleOfAsync(w.Team.Id));
        Assert.DoesNotContain(second.Id, await PeopleOfAsync(w.Team.Id));

        var leaders = await Crews.MoveAsync(w.Manager.Id, await SwapAsync(w.Leader.Id, w.Team.Id, freeLeader.Id, null));
        Assert.True(leaders.Succeeded, leaders.Error);
        Assert.Equal(freeLeader.Id, (await Fresh().Teams.SingleAsync(t => t.Id == w.Team.Id)).LeaderId);
        Assert.Contains(freeLeader.Id, await PeopleOfAsync(w.Team.Id));
        Assert.DoesNotContain(w.Leader.Id, await PeopleOfAsync(w.Team.Id));
    }

    [Fact]
    public async Task The_manager_changes_name_leader_and_supervisor()
    {
        var (w, _) = await SetUpCrewAsync();
        var supervisor = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        var (leader, _) = await FreePeopleAsync(w, 0);

        var edited = await Crews.EditAsync(w.Manager.Id, w.Team.Id, await VersionAsync(w.Team.Id), "Night crew", leader.Id, supervisor.Id);

        Assert.True(edited.Succeeded, edited.Error);
        var team = await Fresh().Teams.SingleAsync(t => t.Id == w.Team.Id);
        Assert.Equal(("Night crew", leader.Id, supervisor.Id), (team.Name, team.LeaderId, team.SupervisorId));
        var people = await PeopleOfAsync(w.Team.Id);
        Assert.Contains(leader.Id, people);
        Assert.DoesNotContain(w.Leader.Id, people);
        Assert.Equal(3, await Fresh().CrewHistory.CountAsync(h => h.TeamId == w.Team.Id));
    }

    [Fact]
    public async Task A_supervisor_moves_members_only_between_the_crews_they_check()
    {
        var (w, second) = await SetUpCrewAsync();
        var third = await AddUserAsync(w.City, Statuses.AppUserRole.TeamMember);
        await ChangeAsync(db => db.TeamMembers.Add(new TeamMember { TeamId = w.Team.Id, UserId = third.Id }));
        var mine = await MakeCrewAsync(w, name: "Mine too");
        var stranger = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        var theirs = await MakeCrewAsync(w, name: "Another check", supervisor: stranger);

        Assert.False((await Crews.MoveAsync(w.Supervisor.Id, await MoveAsync(second.Id, w.Team.Id, theirs))).Succeeded);
        Assert.False((await Crews.MoveAsync(w.Supervisor.Id, await MoveAsync(second.Id, w.Team.Id, null))).Succeeded);
        Assert.False((await Crews.EditAsync(w.Supervisor.Id, w.Team.Id, await VersionAsync(w.Team.Id), "Renamed", w.Leader.Id, w.Supervisor.Id)).Succeeded);
        Assert.False((await Crews.CloseAsync(w.Supervisor.Id, w.Team.Id, await VersionAsync(w.Team.Id))).Succeeded);
        var moved = await Crews.MoveAsync(w.Supervisor.Id, await MoveAsync(second.Id, w.Team.Id, mine));

        Assert.True(moved.Succeeded, moved.Error);
        var board = await Get<ICrewBoardService>().GetListAsync(w.Supervisor.Id, false, 1);
        Assert.Equal(2, board!.Crews.Count);                                                 // only their own
        Assert.Null(await Get<ICrewBoardService>().GetCrewAsync(w.Supervisor.Id, theirs, 1));
        Assert.Null(await Get<ICrewBoardService>().GetNewAsync(w.Supervisor.Id));
        Assert.Null(await Get<ICrewBoardService>().GetListAsync(w.Reviewer.Id, false, 1));
    }

    [Fact]
    public async Task Another_city_and_another_department_are_refused()
    {
        var (w, second) = await SetUpCrewAsync();
        var (abroad, _) = await SetUpCrewAsync("TB");
        var parks = await AddDepartmentAsync(w.City);
        var gardener = await AddUserAsync(w.City, Statuses.AppUserRole.TeamMember);
        await ChangeAsync(db => db.StaffMembers.Add(new StaffMember { UserId = gardener.Id, DepartmentId = parks.Id }));

        Assert.Equal("Person not found.", (await Crews.MoveAsync(abroad.Manager.Id, await MoveAsync(second.Id, w.Team.Id, null))).Error);
        Assert.Equal("Crew not found.", (await Crews.MoveAsync(w.Manager.Id, await MoveAsync(second.Id, w.Team.Id, abroad.Team.Id))).Error);
        Assert.Equal("Crew not found.", (await Crews.CloseAsync(abroad.Manager.Id, w.Team.Id, await VersionAsync(w.Team.Id))).Error);
        Assert.Contains("another department", (await Crews.MoveAsync(w.Manager.Id, await MoveAsync(gardener.Id, null, w.Team.Id))).Error);
        Assert.Null(await Get<ICrewBoardService>().GetCrewAsync(abroad.Manager.Id, w.Team.Id, 1));
    }

    [Fact]
    public async Task The_second_person_to_save_gets_a_message_and_nothing_is_changed()
    {
        var (w, _) = await SetUpCrewAsync();
        var seen = await VersionAsync(w.Team.Id);
        Assert.True((await Crews.EditAsync(w.Manager.Id, w.Team.Id, seen, "First name", w.Leader.Id, w.Supervisor.Id)).Succeeded);

        var late = await Crews.EditAsync(w.Manager.Id, w.Team.Id, seen, "Second name", w.Leader.Id, w.Supervisor.Id);

        Assert.Equal(CrewChanges.Stale, late.Error);
        Assert.Equal("First name", (await Fresh().Teams.SingleAsync(t => t.Id == w.Team.Id)).Name);
        Assert.Equal(CrewChanges.Stale, (await Crews.CloseAsync(w.Manager.Id, w.Team.Id, seen)).Error);
    }

    [Fact]
    public async Task A_crew_on_a_job_cannot_be_closed()
    {
        var (w, _) = await SetUpCrewAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        Assert.True((await Get<IWorkOrderService>().OnMyWayAsync(orderId, w.Leader.Id)).Succeeded);

        var closed = await Crews.CloseAsync(w.Manager.Id, w.Team.Id, await VersionAsync(w.Team.Id));

        Assert.False(closed.Succeeded);
        Assert.Contains((await Fresh().WorkOrders.SingleAsync(o => o.Id == orderId)).Code, closed.Error);
        Assert.Null((await Fresh().Teams.SingleAsync(t => t.Id == w.Team.Id)).ClosedAt);
    }

    [Fact]
    public async Task Closing_frees_people_and_returns_jobs_not_started_and_the_name_stays_with_the_old_crew()
    {
        var (w, second) = await SetUpCrewAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);

        var closed = await Crews.CloseAsync(w.Manager.Id, w.Team.Id, await VersionAsync(w.Team.Id));

        Assert.True(closed.Succeeded, closed.Error);
        var db = Fresh();
        var team = await db.Teams.SingleAsync(t => t.Id == w.Team.Id);
        Assert.Equal((w.Manager.Id, w.Leader.Id, w.Supervisor.Id), (team.ClosedById!.Value, team.LeaderId, team.SupervisorId));
        Assert.NotNull(team.ClosedAt);
        Assert.Empty(await PeopleOfAsync(w.Team.Id));
        Assert.Equal(Statuses.WorkOrderStatus.Returned, (await db.WorkOrders.SingleAsync(o => o.Id == orderId)).Status);
        Assert.Equal(Statuses.ReportStage.Waiting, (await db.Reports.SingleAsync(r => r.Id == reportId)).Stage);
        Assert.Null(await Get<ITeamRepository>().FindForMemberAsync(second.Id));
        Assert.Empty(await Get<ITeamRepository>().ListForDepartmentAsync(w.Department.Id));
        Assert.Equal("This crew is closed.", (await Crews.CloseAsync(w.Manager.Id, w.Team.Id, await VersionAsync(w.Team.Id))).Error);

        var (leader, members) = await FreePeopleAsync(w);
        Assert.StartsWith("A closed crew had this name.", (await Crews.CreateAsync(w.Manager.Id, Form(w, leader, members, team.Name))).Error);
        var board = Get<ICrewBoardService>();
        Assert.Empty((await board.GetListAsync(w.Manager.Id, false, 1))!.Crews);
        Assert.Equal(team.Name, Assert.Single((await board.GetListAsync(w.Manager.Id, true, 1))!.Crews).Crew.Name);
    }

    [Fact]
    public async Task The_leader_of_a_closed_crew_belongs_only_to_the_new_crew()
    {
        var (w, second) = await SetUpCrewAsync();
        Assert.True((await Crews.CloseAsync(w.Manager.Id, w.Team.Id, await VersionAsync(w.Team.Id))).Succeeded);

        var made = await Crews.CreateAsync(w.Manager.Id, Form(w, w.Leader, [w.Member, second]));

        Assert.True(made.Succeeded, made.Error);
        Assert.Equal(made.Value, (await Get<ITeamRepository>().FindForMemberAsync(w.Leader.Id))!.Id);
    }

    [Fact]
    public async Task A_report_reopened_after_the_crew_closed_goes_to_the_waiting_list_when_work_is_needed()
    {
        var (w, _) = await SetUpCrewAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        Assert.True((await Crews.CloseAsync(w.Manager.Id, w.Team.Id, await VersionAsync(w.Team.Id))).Succeeded);

        var reopened = await Get<IReportService>().ReopenAsync(reportId, w.Resident.Id, "The hole is back again.");
        Assert.True(reopened.Succeeded, reopened.Error);
        // Reopening makes a new order for the same crew, already waiting for the supervisor.
        var again = (await Fresh().WorkOrders.SingleAsync(o => o.ReportId == reportId && o.ReworkOfId == orderId)).Id;
        var sent = await Get<IWorkCheckService>().SendBackAsync(again, w.Supervisor.Id, "It has to be done again.");

        Assert.True(sent.Succeeded, sent.Error);
        Assert.Equal(Statuses.WorkOrderStatus.Returned, (await Fresh().WorkOrders.SingleAsync(o => o.Id == again)).Status);
        Assert.Equal(Statuses.ReportStage.Waiting, (await Fresh().Reports.SingleAsync(r => r.Id == reportId)).Stage);
    }

    [Fact]
    public async Task A_reopened_report_of_a_closed_crew_skips_a_supervisor_who_has_left()
    {
        var (w, _) = await SetUpCrewAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        Assert.True((await Crews.CloseAsync(w.Manager.Id, w.Team.Id, await VersionAsync(w.Team.Id))).Succeeded);
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Supervisor.Id).IsActive = false);

        var reopened = await Get<IReportService>().ReopenAsync(reportId, w.Resident.Id, "The hole is back again.");

        Assert.True(reopened.Succeeded, reopened.Error);
        Assert.Equal(Statuses.ReportStage.Waiting, (await Fresh().Reports.SingleAsync(r => r.Id == reportId)).Stage);
        Assert.Equal(1, await Fresh().Notifications.CountAsync(n => n.UserId == w.Reviewer.Id && n.ReportId == reportId && n.Body.Contains("closed")));
    }

    [Fact]
    public async Task A_crew_with_an_emergency_it_has_not_set_out_for_is_not_on_the_way()
    {
        var (w, _) = await SetUpCrewAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        await ChangeAsync(db => db.Reports.Single(r => r.Id == reportId).Priority = Statuses.ReportPriority.Critical);
        async Task<CrewState> StateAsync() => Assert.Single((await Get<ICrewBoardService>().GetListAsync(w.Manager.Id, false, 1))!.Crews).State;

        Assert.Equal(CrewState.Emergency, await StateAsync());
        Assert.True((await Get<IWorkOrderService>().OnMyWayAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.Equal(CrewState.OnTheWay, await StateAsync());
    }
}
