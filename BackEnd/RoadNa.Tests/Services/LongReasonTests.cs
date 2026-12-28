using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>A long reason stops after a whole word, says where the rest is, and the rest really stands there.</summary>
public class LongReasonTests : ServiceTest
{
    // Words with a number: a word that was cut in the middle would not be in the list.
    private static string Words(int length)
    {
        var text = "";
        for (var i = 100; text.Length < length; i++) text += $"word{i} ";
        return text[..(text.LastIndexOf(' ', length - 1))];
    }

    private async Task<string> BodyAsync(int userId, string kind) =>
        (await Fresh().Notifications.Where(n => n.UserId == userId && n.Kind == kind).OrderByDescending(n => n.Id).FirstAsync()).Body;

    private static void StopsWell(string body, string reason, string where)
    {
        Assert.True(body.Length <= 300, $"{body.Length}");
        Assert.EndsWith($"... Read all of it {where}.", body);
        Assert.Contains(body[..^$"... Read all of it {where}.".Length].Split(' ')[^1], reason.Split(' '));
    }

    [Theory]
    [InlineData(299)]
    [InlineData(300)]
    public void A_text_that_fits_stays_as_it_is(int length) => Assert.Equal(new string('a', length), NoteText.Fit(new string('a', length), "on the job page"));

    [Fact]
    public void One_endless_word_is_cut_but_never_through_a_sign()
    {
        var body = NoteText.Fit(string.Concat(Enumerable.Repeat("😀", 300)), "on the job page");
        Assert.True(body.Length <= 300);
        Assert.False(char.IsHighSurrogate(body[body.IndexOf("...", StringComparison.Ordinal) - 1]));
    }

    [Fact]
    public async Task The_answer_to_a_vote()
    {
        var w = await SetUpWorldAsync();
        var votes = Get<IProposalService>();
        var proposal = (await votes.PublishAsync(w.Manager.Id, new NewProposal("Should we close the street on Fridays?", null, Clock.GetUtcNow().UtcDateTime.AddDays(1), ["Yes", "No"]))).Value;
        var option = (await Fresh().ProposalOptions.FirstAsync(o => o.ProposalId == proposal.Id)).Id;
        Assert.True((await votes.VoteAsync(proposal.Id, w.Resident.Id, option)).Succeeded);
        Clock.Advance(TimeSpan.FromDays(2));

        var message = Words(600);
        Assert.True((await votes.DecideAsync(proposal.Id, w.Manager.Id, Statuses.ProposalDecisionChoice.All[0], message)).Succeeded);

        StopsWell(await BodyAsync(w.Resident.Id, NotificationKinds.ProposalDecided), message, "on the votes page");
        Assert.Equal(message, (await votes.GetDecisionAsync(proposal.Id))!.Message);
    }

    [Fact]
    public async Task Sent_back_escalated_and_decided()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        var reason = Words(500);
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, reason)).Succeeded);
        StopsWell(await BodyAsync(w.Leader.Id, NotificationKinds.WorkSentBack), reason, "on the job page");
        Assert.Equal(reason, (await Get<ITaskBoardService>().GetTaskAsync(orderId, w.Leader.Id, false))!.LastSendBack!.Reason);

        var why = Words(500);
        Assert.True((await Get<IEscalationService>().RaiseAsync(orderId, w.Supervisor.Id, why)).Succeeded);
        StopsWell(await BodyAsync(w.Manager.Id, NotificationKinds.Escalated), why, "on the dashboard");
        var open = Assert.Single(await Get<IEscalationService>().ListOpenAsync(w.Manager.Id));
        Assert.Equal(why, open.Reason);

        var answer = Words(600);
        Assert.True((await Get<IEscalationService>().DecideAsync(open.Id, w.Manager.Id, Statuses.EscalationDecisionChoice.CallHelp, answer)).Succeeded);
        StopsWell(await BodyAsync(w.Supervisor.Id, NotificationKinds.EscalationDecided), answer, "on the job page");
        var pages = Get<IJobPageService>();
        var sheet = (await pages.GetAsync(orderId, w.Supervisor.Id, Statuses.AppUserRole.Supervisor))!;
        Assert.Contains(new JobPage(sheet, Statuses.AppUserRole.Supervisor, w.Supervisor.Id, Clock.GetUtcNow().UtcDateTime).Past, l => l.Text == $"Decided on the escalation: {answer}" && l.By == w.Manager.FullName);
        // It was written to the supervisor: a reviewer and the crew do not get it.
        Assert.Empty((await pages.GetAsync(orderId, w.Reviewer.Id, Statuses.AppUserRole.Reviewer))!.Decisions!);
        Assert.DoesNotContain((await Get<ITaskBoardService>().GetTaskAsync(orderId, w.Leader.Id, false))!.History, l => l.Text.Contains("escalation"));
    }

    [Fact]
    public async Task The_second_send_back_with_a_long_reason_still_reaches_the_manager()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, "Not good yet.")).Succeeded);
        await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == orderId).Status = Statuses.WorkOrderStatus.Checking);
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, Words(500))).Succeeded);

        var open = Assert.Single(await Get<IEscalationService>().ListOpenAsync(w.Manager.Id));
        Assert.True(open.Reason.Length <= 500);
        Assert.StartsWith("Sent back 2 times. Last reason: word100", open.Reason);
        Assert.EndsWith("... Read all of it on the job page.", open.Reason);
    }

    [Fact]
    public async Task Taken_back_and_not_accepted()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        var reason = Words(300);
        Assert.True((await Get<IWorkOrderService>().TakeBackAsync(orderId, w.Supervisor.Id, reason)).Succeeded);
        StopsWell(await BodyAsync(w.Leader.Id, NotificationKinds.JobTakenBack), reason, "on the job page");
        StopsWell(await BodyAsync(w.Reviewer.Id, NotificationKinds.JobTakenBack), reason, "in Review and assign");
        Assert.Contains(reason, (await ReturnedNoteAsync(reportId)));

        Assert.True((await Get<IReviewService>().RejectAsync(reportId, w.Reviewer.Id, reason)).Succeeded);
        StopsWell(await BodyAsync(w.Resident.Id, NotificationKinds.Rejected), reason, "on the report page");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reopened_with_and_without_a_crew(bool supervisorWorks)
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        await ChangeAsync(db =>
        {
            db.Teams.Single(t => t.Id == w.Team.Id).ClosedAt = Clock.GetUtcNow().UtcDateTime;
            db.Users.Single(u => u.Id == w.Supervisor.Id).IsActive = supervisorWorks;
        });
        var reason = Words(300);
        Assert.True((await Get<IReportService>().ReopenAsync(reportId, w.Resident.Id, reason)).Succeeded);
        if (!supervisorWorks)
        {
            StopsWell(await BodyAsync(w.Reviewer.Id, NotificationKinds.Reopened), reason, "in Review and assign");
            Assert.EndsWith(reason, await ReturnedNoteAsync(reportId));
            return;
        }

        StopsWell(await BodyAsync(w.Supervisor.Id, NotificationKinds.Reopened), reason, "in Check work");
        Assert.EndsWith(reason, Assert.Single((await Get<ICheckBoardService>().GetAsync(w.Supervisor.Id)).Items).ReopenedNote);

        // The crew is closed, so the check gives the work to another crew, with all of the reason.
        var again = (await Fresh().WorkOrders.SingleAsync(o => o.ReportId == reportId && o.ReworkOfId == orderId)).Id;
        var todo = Words(500);
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(again, w.Supervisor.Id, todo)).Succeeded);
        StopsWell(await BodyAsync(w.Reviewer.Id, NotificationKinds.JobReturned), todo, "in Review and assign");
        Assert.EndsWith(todo, await ReturnedNoteAsync(reportId));
    }

    private async Task<string> ReturnedNoteAsync(int reportId) =>
        (await Get<IReviewBoardService>().GetAsync(new ReviewQuery("returned"))).Items.Single(i => i.Report.Id == reportId).ReturnedNote!;
}
