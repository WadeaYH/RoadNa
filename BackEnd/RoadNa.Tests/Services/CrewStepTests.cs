using RoadNa.Web.Areas.Team.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The crew's phone: which button a person gets at each step, which job comes first, and the words around them.</summary>
public sealed class CrewStepTests
{
    private static CrewStep? Step(string status, bool leader, bool before = false, bool after = false, bool reworked = false) =>
        CrewStep.For(status, leader, before, after, reworked, "Omar", "Eng. Rana");

    [Theory]
    [InlineData(Statuses.WorkOrderStatus.Assigned, false, false, "on-my-way")]
    [InlineData(Statuses.WorkOrderStatus.OnWay, false, false, "arrived")]
    [InlineData(Statuses.WorkOrderStatus.Arrived, true, false, "start")]
    [InlineData(Statuses.WorkOrderStatus.SentBack, true, false, "start")]
    [InlineData(Statuses.WorkOrderStatus.InProgress, true, true, "submit")]
    public void Only_the_leader_gets_the_button_that_moves_the_job(string status, bool before, bool after, string action)
    {
        Assert.Equal(action, Step(status, leader: true, before, after)!.Do);
        Assert.Null(Step(status, leader: false, before, after)!.Do);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Without_a_before_photo_the_camera_takes_the_place_of_Start_work(bool leader)
    {
        var step = Step(Statuses.WorkOrderStatus.Arrived, leader)!;
        Assert.Equal((CrewStepKind.Photo, Statuses.WorkPhotoKind.Before, null), (step.Kind, step.PhotoKind, step.Do));
        Assert.Equal("Before photo needed first", step.Locked);
    }

    [Fact]
    public void Without_a_new_after_photo_nothing_can_be_sent()
    {
        var first = Step(Statuses.WorkOrderStatus.InProgress, leader: true, before: true)!;
        Assert.Equal((CrewStepKind.Photo, "Take the after photo", null), (first.Kind, first.Label, first.Do));
        var again = Step(Statuses.WorkOrderStatus.InProgress, leader: true, before: true, reworked: true)!;
        Assert.Equal(("Take a new after photo", "New after photo needed first"), (again.Label, again.Locked));
    }

    [Fact]
    public void A_member_tells_the_leader_and_a_closed_job_has_no_button()
    {
        var tell = Step(Statuses.WorkOrderStatus.InProgress, leader: false, before: true, after: true)!;
        Assert.Equal((CrewStepKind.Tell, "Tell Omar it is ready"), (tell.Kind, tell.Label));
        Assert.Null(Step(Statuses.WorkOrderStatus.Checking, leader: true, before: true, after: true));
        Assert.Null(Step(Statuses.WorkOrderStatus.Approved, leader: true, before: true, after: true));
    }

    private static TaskCard Card(int id, string status, string priority = Statuses.ReportPriority.Medium) =>
        new(new WorkOrder { Id = id, Status = status }, new Report { Priority = priority }, "", null, null, null, "Roads Crew 4") { DueAt = DateTime.UnixEpoch };
    // In the order the page gets them: the rule is in CrewOrder.
    private static TaskList List(params TaskCard[] todo)
    {
        var turns = new CrewTurns(CrewOrder.Sort(todo.Select(c => new CrewJobPoint(c.Order.Id, 1, c.Order.Status, c.Report.Priority, c.DueAt, 0, 0)).ToList(), null, DateTime.UnixEpoch).ToDictionary(t => t.OrderId));
        return new("Roads Crew 4", "", "", "", "Eng. Rana Al-Khatib", null, turns.InOrder(todo, c => c.Order.Id), [], []);
    }

    [Fact]
    public void The_job_the_crew_is_on_comes_first_and_an_emergency_is_next()
    {
        var list = List(Card(1, Statuses.WorkOrderStatus.SentBack), Card(2, Statuses.WorkOrderStatus.Assigned),
            Card(3, Statuses.WorkOrderStatus.InProgress), Card(4, Statuses.WorkOrderStatus.Assigned, Statuses.ReportPriority.Critical));

        Assert.Equal(3, list.Focus!.Order.Id);
        Assert.Equal([4, 1, 2], list.After.Select(c => c.Order.Id));
    }

    [Fact]
    public void Without_a_running_job_an_emergency_comes_before_a_sent_back_job()
    {
        var back = Card(1, Statuses.WorkOrderStatus.SentBack);
        Assert.Equal(4, List(back, Card(4, Statuses.WorkOrderStatus.Assigned, Statuses.ReportPriority.Critical)).Focus!.Order.Id);
        Assert.Equal(1, List(back, Card(2, Statuses.WorkOrderStatus.Assigned)).Focus!.Order.Id);
        Assert.Null(List().Focus);
    }

    [Theory]
    [InlineData(0, 0, "Nothing to do now")]
    [InlineData(0, 1, "1 job to do")]
    [InlineData(1, 0, "1 job done, none left")]
    [InlineData(2, 2, "2 jobs done, 2 to go")]
    public void The_headline_counts_the_day(int done, int todo, string expected)
    {
        var jobs = Enumerable.Range(1, todo).Select(i => Card(i, Statuses.WorkOrderStatus.Assigned)).ToArray();
        Assert.Equal(expected, new TodayPage(List(jobs) with { DoneToday = done }, null, DateTime.UtcNow, true, true).Headline);
    }

    [Theory]
    [InlineData(102, "1 h 42", "left")]
    [InlineData(120, "2 h", "left")]
    [InlineData(-20, "20 min", "late")]
    [InlineData(1500, "1 day", "left")]
    public void Time_left_is_short(int minutes, string amount, string word)
    {
        var now = new DateTime(2026, 12, 23, 9, 0, 0, DateTimeKind.Utc);
        Assert.Equal((amount, word), CrewText.TimeLeft(now.AddMinutes(minutes), now));
    }

    [Theory]
    [InlineData("Eng. Rana Al-Khatib", "Eng. Rana")]
    [InlineData("Omar Haddad", "Omar")]
    [InlineData(null, "The supervisor")]
    public void A_supervisor_is_called_by_title_and_first_name(string? name, string expected) => Assert.Equal(expected, CrewText.ShortName(name));
}
