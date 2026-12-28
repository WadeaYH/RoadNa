using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Data.Seed;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The ready notes by kind of work, the "Temporary fix" mark on Check work, and the open jobs by department.</summary>
public class CrewAnswerTests : ServiceTest
{
    [Fact]
    public void Every_category_has_four_answers_of_its_own_and_then_the_general_ones()
    {
        foreach (var (name, _) in CategorySeeder.Categories)
        {
            var answers = CrewAnswers.For(name);
            Assert.Equal(8, answers.Distinct().Count());
            Assert.Equal(CrewAnswers.General, answers.Skip(4));
            Assert.All(answers, a => Assert.InRange(a.Split(' ').Length, 2, 4));
            // A pressed answer is found in the note by its words, so none may stand inside another one.
            Assert.All(answers, a => Assert.Single(answers, b => b.Contains(a, StringComparison.OrdinalIgnoreCase)));
        }
        Assert.Equal(["Filled with asphalt", "Edge repaired", "Surface leveled", "Temporary fix"], CrewAnswers.For("Roads & Potholes").Take(4));
        Assert.DoesNotContain(CrewAnswers.Temporary, CrewAnswers.For("Rubbish & Debris"));
    }

    [Theory]
    [InlineData("Playgrounds")]
    [InlineData("")]
    public void An_unknown_category_has_only_the_general_answers(string category) => Assert.Equal(CrewAnswers.General, CrewAnswers.For(category));

    private async Task<CheckItem> CheckAsync(World w, string tab) => Assert.Single((await Get<ICheckBoardService>().GetAsync(w.Supervisor.Id, new CheckQuery(tab))).Items);

    /// <summary>One round of work, from Start to Send, with a note of the crew in it.</summary>
    private async Task RoundAsync(World w, int order, string? words)
    {
        var work = Get<IWorkOrderService>();
        Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.True((await work.StartWorkAsync(order, w.Leader.Id)).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(30));
        if (words is not null) Assert.True((await work.AddNoteAsync(order, w.Member.Id, words)).Succeeded);
        Assert.True((await work.AddPhotoAsync(order, w.Member.Id, Statuses.WorkPhotoKind.After, $"/uploads/after-{Clock.GetUtcNow().Ticks}.jpg")).Succeeded);
        Assert.True((await work.SubmitAsync(order, w.Leader.Id)).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(5));
    }

    [Theory]
    [InlineData("Cold asphalt for now, a temporary fix. We come back on Sunday.", null)]
    [InlineData(null, "Temporary fix.")]
    public async Task The_supervisor_sees_a_temporary_fix_only_for_the_round_it_was_written_in(string? first, string? second)
    {
        var w = await SetUpWorldAsync();
        var (_, order) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();
        Assert.True((await work.OnMyWayAsync(order, w.Leader.Id)).Succeeded);
        Assert.True((await work.ArrivedAsync(order, w.Leader.Id)).Succeeded);
        Assert.True((await work.AddPhotoAsync(order, w.Member.Id, Statuses.WorkPhotoKind.Before, "/uploads/before.jpg")).Succeeded);

        await RoundAsync(w, order, first);
        Assert.Equal(first is not null, (await CheckAsync(w, Statuses.WorkOrderStatus.Checking)).TemporaryFix);
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(order, w.Supervisor.Id, "Please fill it with hot asphalt.")).Succeeded);
        Assert.False((await CheckAsync(w, Statuses.WorkOrderStatus.SentBack)).TemporaryFix);

        await RoundAsync(w, order, second);
        Assert.Equal(second is not null, (await CheckAsync(w, Statuses.WorkOrderStatus.Checking)).TemporaryFix);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(order, w.Supervisor.Id)).Succeeded);
        Assert.Equal(second is not null, (await CheckAsync(w, Statuses.WorkOrderStatus.Approved)).TemporaryFix);
    }

    [Fact]
    public async Task A_department_counts_the_same_open_jobs_as_its_list_on_team_tasks()
    {
        var w = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        var parks = await AddDepartmentAsync(w.City);
        var parksCrew = await AddTeamAsync(parks, await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader), w.Supervisor, "Parks crew");
        foreach (var status in new[] { Statuses.WorkOrderStatus.Assigned, Statuses.WorkOrderStatus.InProgress, Statuses.WorkOrderStatus.SentBack, Statuses.WorkOrderStatus.Checking, Statuses.WorkOrderStatus.Approved, Statuses.WorkOrderStatus.Returned })
            await AddWorkOrderAsync(await AddReportAsync(w.City, w.Resident, w.Category), w.Team, w.Reviewer, status);
        await AddWorkOrderAsync(await AddReportAsync(w.City, w.Resident, w.Category), parksCrew, w.Reviewer, Statuses.WorkOrderStatus.Assigned);
        await AddWorkOrderAsync(await AddReportAsync(other.City, other.Resident, other.Category), other.Team, other.Reviewer, Statuses.WorkOrderStatus.Assigned);

        var mine = SignedIn(w.Manager);
        var load = (await mine.GetRequiredService<IOverviewRepository>().ListDepartmentLoadAsync()).ToDictionary(d => d.DepartmentId, d => d.OpenJobs);
        Assert.Equal((2, 3, 1), (load.Count, load[w.Department.Id], load[parks.Id]));

        var board = mine.GetRequiredService<ITaskBoardService>();
        foreach (var (department, jobs) in load) Assert.Equal(jobs, (await board.GetStaffTasksAsync(null, 1, 1, department)).Todo.Total);
        var roads = await board.GetStaffTasksAsync(null, 1, 1, w.Department.Id);
        Assert.Equal((w.Department.Name, 1, 1, 1), (roads.Only, roads.Checking.Total, roads.Done.Count, roads.Crews));

        // Another city's department is not found, so the list is not narrowed and shows only this city; one crew wins over a department.
        var strange = await board.GetStaffTasksAsync(null, 1, 1, other.Department.Id);
        Assert.Equal((null, 4), (strange.Only, strange.Todo.Total));
        Assert.Equal(parksCrew.Name, (await board.GetStaffTasksAsync(parksCrew.Id, 1, 1, w.Department.Id)).Only);
    }
}
