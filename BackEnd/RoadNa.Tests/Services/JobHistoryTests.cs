using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The full history on Check work says exactly what the job page says, and the call button has the leader's own number.</summary>
public class JobHistoryTests : ServiceTest
{
    [Fact]
    public async Task Check_work_and_the_job_page_tell_the_same_story_newest_first()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.AppUsers.Single(u => u.Id == w.Leader.Id).PhoneNumber = "+962790000000");
        var (_, order) = await AssignedJobAsync(w);
        var due = Clock.GetUtcNow().UtcDateTime.AddDays(5);
        Assert.True((await Get<IEscalationService>().ExtendDeadlineAsync(order, w.Supervisor.Id, due, Statuses.DeadlineExtensionReason.Materials, "The asphalt comes on Monday")).Succeeded);
        await SubmitJobAsync(w, order);
        await ChangeAsync(db => db.WorkNotes.Add(new WorkNote { WorkOrderId = order, AuthorId = w.Member.Id, Body = "Rolled it twice.", CreatedAt = Clock.GetUtcNow().UtcDateTime }));
        Clock.Advance(TimeSpan.FromHours(1));
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(order, w.Supervisor.Id, "The left edge is loose.", null)).Succeeded);

        var services = SignedIn(w.Supervisor);
        var item = Assert.Single((await services.GetRequiredService<ICheckBoardService>().GetAsync(w.Supervisor.Id, new CheckQuery(Statuses.WorkOrderStatus.SentBack))).Items);
        var sheet = (await services.GetRequiredService<IJobPageService>().GetAsync(order, w.Supervisor.Id, w.Supervisor.Role))!;
        var page = new JobPage(sheet, w.Supervisor.Role, w.Supervisor.Id, Clock.GetUtcNow().UtcDateTime);

        Assert.Equal(page.Past, item.Past);
        Assert.Equal(item.Past.OrderByDescending(l => l.At).Select(l => l.At), item.Past.Select(l => l.At));
        Assert.Equal((w.Supervisor.FullName, "Sent back for rework: The left edge is loose."), (item.Past[0].By, item.Past[0].Text));
        Assert.Contains(item.Past, l => l.Text.StartsWith("New deadline: ") && l.Text.EndsWith("Reason: Waiting for materials. The asphalt comes on Monday.") && l.By == w.Supervisor.FullName);
        Assert.Contains(item.Past, l => l.Text == "“Rolled it twice.”" && l.By == w.Member.FullName);
        Assert.Equal((w.Leader.FullName, "+962790000000"), (item.LeaderName, item.LeaderPhone));
    }

    [Theory]
    [InlineData("materials", null, "Waiting for materials.")]
    [InlineData("other", "1 more hour", "1 more hour.")]
    [InlineData("other", " ", "Another reason.")]
    [InlineData("weather", "Rain until noon!", "Weather on site. Rain until noon!")]
    public void The_reason_of_a_new_deadline_is_said_in_words(string reason, string? note, string text) =>
        Assert.Equal(text, DeadlineReasons.Text(reason, note));
}
