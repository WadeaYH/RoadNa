using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Tests.Services;

/// <summary>The words and the time bar of the Deadlines page. No database.</summary>
public class DeadlineTextTests
{
    private static readonly DateTime Now = new(2098, 3, 10, 9, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(0.2, "1 min")]
    [InlineData(57, "57 min")]
    [InlineData(120, "2 h")]
    [InlineData(-318, "5 h 18 min")]
    [InlineData(25 * 60, "1 day 1 h")]
    [InlineData(48 * 60, "2 days")]
    [InlineData(12 * 24 * 60 + 300, "12 days")]
    public void A_length_of_time_reads_like_a_person_would_say_it(double minutes, string expected) =>
        Assert.Equal(expected, DurationText.Of(TimeSpan.FromMinutes(minutes)));

    [Theory]
    [InlineData(-3, "breach", "3 h late", 25)]
    [InlineData(1, "risk", "1 h left", 8.3)]
    [InlineData(6, "ok", "6 h left", 50)]
    [InlineData(30, "ok", "1 day 6 h left", 100)]    // the bar is full from 12 hours
    public void A_job_shows_its_level_the_time_left_and_the_bar(double hours, string level, string text, double bar)
    {
        var line = SlaLine.From(Job(Now.AddHours(hours)), Now);

        Assert.Equal((level, text), (line.Level, line.LeftText));
        Assert.Equal(bar, line.Bar, 0.1);
        Assert.Equal("In progress", line.StatusLabel);
    }

    [Theory]
    [InlineData(7, false, true, true)]     // a supervisor, their own crew
    [InlineData(7, true, true, false)]     // already with the manager: the page shows the "Escalated" tag instead
    [InlineData(8, false, false, false)]   // another supervisor's crew
    [InlineData(null, false, true, false)] // a manager moves any deadline and never escalates
    public void Only_the_crews_own_supervisor_gets_the_buttons(int? viewer, bool escalated, bool moreTime, bool escalate)
    {
        var line = SlaLine.From(Job(Now.AddHours(3), supervisorId: 7, escalated), Now);
        var page = new SlaPage(new Paged<SlaLine>([line], 1, 1, Paging.Rows), new OrderCounts(1, 0, 0), [], null, viewer, CanEditTargets: viewer is null);

        Assert.Equal((moreTime, escalate), (page.CanGiveTime(line), page.CanEscalate(line)));
    }

    private static OrderRow Job(DateTime due, int supervisorId = 7, bool escalated = false) =>
        new(1, "WO-1", 1, "RN-1", "Deep pothole", Statuses.ReportPriority.High, Statuses.WorkOrderStatus.InProgress, "Roads", "Roads Crew 1", null, "Omar", Now.AddHours(-20), due, 0, "Roads & Potholes", supervisorId, escalated);
}
