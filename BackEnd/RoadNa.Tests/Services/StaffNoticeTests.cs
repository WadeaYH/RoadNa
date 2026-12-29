using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Email;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>What needs a staff member first, the message about a late job, and the emails a person turned on. No real email: a list takes its place.</summary>
public class StaffNoticeTests : ServiceTest
{
    private sealed class Outbox : IEmailService
    {
        public Task<bool> SendLetterAsync(string to, string replyTo, string subject, string body) => throw new NotSupportedException();
        public Task<bool> SendSecretAsync(string to, EmailMessage message) => throw new NotSupportedException();
        public List<(string To, string Subject, string Body)> Sent { get; } = [];
        public Task SendAsync(string to, EmailMessage message) { Sent.Add((to, message.Subject, message.Text)); return Task.CompletedTask; }
    }

    private readonly Outbox outbox = new();
    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddSingleton<IEmailService>(outbox);
        services.Configure<AppOptions>(o => o.PublicUrl = "https://roadna.example");
    }

    private IStaffEmailService Email => Get<IStaffEmailService>();
    private Task<int> LateAsync(World w) => Get<ILateJobService>().TellAsync(w.City.Id);
    private Task<int> SendAsync(World w) => Email.SendWaitingAsync(w.City.Id);
    private Task<List<Notification>> NotesAsync(AppUser person, string kind) => Fresh().Notifications.Where(n => n.UserId == person.Id && n.Kind == kind).ToListAsync();
    private Task OnAsync(AppUser person, string key, bool on = true) => TurnAsync(person, key, on, true);
    private async Task TurnAsync(AppUser person, string key, bool on, bool worked) => Assert.Equal(worked, (await Email.SetChoiceAsync(person.Id, key, on)).Succeeded);

    /// <summary>The next time the clock in Jordan shows this hour.</summary>
    private void ClockTo(int hour, int minute)
    {
        var now = AmmanTime.ToLocal(Clock.GetUtcNow().UtcDateTime);
        var next = now.Date.AddHours(hour).AddMinutes(minute);
        Clock.Advance((next <= now ? next.AddDays(1) : next) - now);
    }

    private async Task<Report> NewReportAsync(World w, decimal lat = 32.5568m, string title = "Deep pothole by the school") =>
        (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, "The hole is growing.", lat, 35.8469m, w.Category.Id))).Value;

    // ---------- A job is late ----------

    [Fact]
    public async Task The_supervisor_is_told_once_when_a_job_passes_its_deadline()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var (reportId, _) = await AssignedJobAsync(w);
        Assert.Equal(0, await LateAsync(w));

        Clock.Advance(TimeSpan.FromHours(49));
        Assert.Equal(1, await LateAsync(w));
        Assert.Equal(0, await LateAsync(w));

        var note = Assert.Single(await Fresh().Notifications.Where(n => n.Kind == NotificationKinds.JobLate).ToListAsync());
        Assert.Equal((w.Supervisor.Id, (int?)reportId, false), (note.UserId, note.ReportId, note.IsRead));
        Assert.Contains(w.Team.Name, note.Body);
    }

    [Fact]
    public async Task A_deadline_that_is_moved_and_passes_again_is_told_again()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var (_, orderId) = await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromHours(49));
        await LateAsync(w);
        Assert.True((await Get<IEscalationService>().GiveHourAsync(orderId, w.Supervisor.Id)).Succeeded);

        Clock.Advance(TimeSpan.FromMinutes(59));
        Assert.Equal(0, await LateAsync(w));
        Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(1, await LateAsync(w));
        Assert.Equal(2, (await NotesAsync(w.Supervisor, NotificationKinds.JobLate)).Count);
    }

    [Fact]
    public async Task A_finished_job_is_never_late_and_one_that_waits_for_the_check_says_so()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var (_, done) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, done);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(done, w.Supervisor.Id)).Succeeded);
        var (_, waits) = await AssignedJobAsync(w, 32.60m, "Broken kerb by the market");
        await SubmitJobAsync(w, waits);

        Clock.Advance(TimeSpan.FromHours(60));
        Assert.Equal(1, await LateAsync(w));
        Assert.Contains("waits for your check", Assert.Single(await NotesAsync(w.Supervisor, NotificationKinds.JobLate)).Body);
    }

    [Fact]
    public async Task Only_the_jobs_of_the_city_that_is_looked_at_are_told()
    {
        var here = await SetUpWorldAsync("SA");
        var there = await SetUpWorldAsync("SB");
        await AssignedJobAsync(here);
        await AssignedJobAsync(there);
        Clock.Advance(TimeSpan.FromHours(49));

        // As the background worker: nobody signed in, only the city.
        var city = SignedInTo(new AppUser { Role = "" }, here.City.Id);
        Assert.Equal(1, await city.GetRequiredService<ILateJobService>().TellAsync(here.City.Id));
        Assert.Single(await NotesAsync(here.Supervisor, NotificationKinds.JobLate));
        Assert.Empty(await NotesAsync(there.Supervisor, NotificationKinds.JobLate));
    }

    // ---------- What needs you first ----------

    private async Task<(List<string> First, int Asking)> PageAsync(AppUser person)
    {
        var page = await SignedIn(person).GetRequiredService<INotificationService>().StaffPageAsync(person.Id, 1);
        var first = page.Rows.Items.TakeWhile(n => page.Asking.Contains(n.Id)).Select(n => n.Kind).ToList();
        Assert.DoesNotContain(page.Rows.Items.Skip(first.Count), n => page.Asking.Contains(n.Id));   // nothing that asks stands below the rest
        return (first, page.Asking.Count);
    }

    [Fact]
    public async Task What_still_waits_comes_before_newer_news_and_leaves_when_it_is_done()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        Clock.Advance(TimeSpan.FromHours(1));
        Get<INotificationService>().Send(w.Supervisor.Id, null, NotificationKinds.CrewChanged, "Two people changed places.");
        await Get<RoadNa.Web.Repositories.IUnitOfWork>().SaveChangesAsync();
        await Get<INotificationService>().MarkAllReadAsync(w.Supervisor.Id);   // read or not, the work still waits

        Assert.Equal([NotificationKinds.WorkSubmitted], (await PageAsync(w.Supervisor)).First);

        Assert.True((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, "The edges are open.")).Succeeded);
        Assert.Empty((await PageAsync(w.Supervisor)).First);
        Assert.Equal(NotificationKinds.WorkSentBack, (await PageAsync(w.Leader)).First[0]);
    }

    [Fact]
    public async Task A_report_leads_once_for_the_reviewer_until_a_crew_has_it()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        Assert.Empty((await PageAsync(w.Reviewer)).First);

        Assert.True((await Get<IWorkOrderService>().TakeBackAsync(orderId, w.Supervisor.Id, "The truck is broken.")).Succeeded);
        var reviewer = await PageAsync(w.Reviewer);
        Assert.Equal([NotificationKinds.JobTakenBack], reviewer.First);   // the older "new report" about it stays below
        Assert.Equal(1, reviewer.Asking);
        Assert.Empty((await PageAsync(w.Leader)).First);                                  // the leader has nothing to do about it

        Assert.True((await Get<IReviewService>().AssignAsync(reportId, w.Reviewer.Id)).Succeeded);
        Assert.Empty((await PageAsync(w.Reviewer)).First);
        Assert.Equal([NotificationKinds.NewTask], (await PageAsync(w.Leader)).First);
    }

    [Fact]
    public async Task An_escalation_leads_until_the_decision_and_a_late_job_until_it_has_time_again()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var (_, orderId) = await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromHours(49));
        await LateAsync(w);
        await Get<IEscalationService>().RaiseAsync(orderId, w.Supervisor.Id, "The crew needs a bigger truck.");
        Assert.Equal([NotificationKinds.Escalated], (await PageAsync(w.Manager)).First);
        Assert.Equal([NotificationKinds.JobLate], (await PageAsync(w.Supervisor)).First);

        var escalation = await Fresh().Escalations.SingleAsync(e => e.WorkOrderId == orderId);
        Assert.True((await Get<IEscalationService>().DecideAsync(escalation.Id, w.Manager.Id, Statuses.EscalationDecisionChoice.Extend, "One more day.", Clock.GetUtcNow().UtcDateTime.AddDays(1))).Succeeded);
        Assert.Empty((await PageAsync(w.Manager)).First);
        Assert.Empty((await PageAsync(w.Supervisor)).First);
    }

    // ---------- Emails ----------

    [Fact]
    public async Task Every_email_is_off_until_the_person_turns_it_on_and_only_the_ones_of_their_role_are_there()
    {
        var w = await SetUpWorldAsync();
        var admin = await AddUserAsync(w.City, Statuses.AppUserRole.Admin);
        async Task<string> KeysAsync(AppUser person) => string.Join(" ", (await Email.ListChoicesAsync(person.Id)).Select(c => $"{c.Key}:{c.On}"));

        Assert.Equal("job-late:False decision:False", await KeysAsync(w.Supervisor));
        Assert.Equal("decision:False sent-back:False", await KeysAsync(w.Reviewer));
        Assert.Equal("decision:False", await KeysAsync(w.Manager));
        Assert.Equal("sent-back:False", await KeysAsync(w.Leader));
        foreach (var person in new[] { w.Member, w.Resident, admin }) Assert.Equal("", await KeysAsync(person));

        await TurnAsync(w.Manager, EmailChoices.JobLate, on: true, worked: false);
        await TurnAsync(w.Member, EmailChoices.SentBack, on: true, worked: false);
        await TurnAsync(w.Supervisor, "everything", on: true, worked: false);
        await OnAsync(w.Supervisor, EmailChoices.JobLate);
        Assert.Equal("job-late:True decision:False", await KeysAsync(w.Supervisor));
        await OnAsync(w.Supervisor, EmailChoices.JobLate, on: false);
        Assert.Equal("job-late:False decision:False", await KeysAsync(w.Supervisor));

        await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromHours(49));
        ClockTo(12, 0);
        await LateAsync(w);
        Assert.Equal(0, await SendAsync(w));
        Assert.Empty(outbox.Sent);
    }

    [Fact]
    public async Task A_late_job_is_one_email_to_its_supervisor_only()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Resident.Id).FullName = "Rana Resident");
        await OnAsync(w.Supervisor, EmailChoices.JobLate);
        var (reportId, _) = await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromHours(49));
        ClockTo(12, 0);
        await LateAsync(w);

        Assert.Equal(1, await SendAsync(w));
        Assert.Equal(0, await SendAsync(w));

        var mail = Assert.Single(outbox.Sent);
        Assert.Equal(w.Supervisor.Email, mail.To);
        Assert.Equal($"A job is late: {(await Fresh().Reports.SingleAsync(r => r.Id == reportId)).Reference}", mail.Subject);
        Assert.Contains("https://roadna.example/admin/notifications", mail.Body);
        Assert.DoesNotContain("Rana", mail.Body);
    }

    [Fact]
    public async Task Each_role_gets_the_emails_it_turned_on()
    {
        var w = await SetUpWorldAsync();
        await OnAsync(w.Reviewer, EmailChoices.Decision);
        await OnAsync(w.Leader, EmailChoices.SentBack);
        await OnAsync(w.Supervisor, EmailChoices.Decision);
        await OnAsync(w.Manager, EmailChoices.Decision);

        var (_, orderId) = await AssignedJobAsync(w);
        await SendAsync(w);
        Assert.Empty(outbox.Sent);                                  // the reviewer had given it out before the next look

        await NewReportAsync(w, 32.61m);
        await SendAsync(w);
        await SubmitJobAsync(w, orderId);
        await SendAsync(w);
        await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, "The edges are open.");
        await Get<IEscalationService>().RaiseAsync(orderId, w.Supervisor.Id, "It needs a bigger truck.");
        await SendAsync(w);

        Assert.Equal([w.Reviewer.Email, w.Supervisor.Email, w.Leader.Email, w.Manager.Email], outbox.Sent.Select(m => m.To));
        Assert.Contains("/team/notifications", outbox.Sent[2].Body);
    }

    [Fact]
    public async Task Old_read_and_finished_messages_are_not_emailed()
    {
        var w = await SetUpWorldAsync();
        await NewReportAsync(w);                                    // before the switch
        Clock.Advance(TimeSpan.FromMinutes(5));
        await OnAsync(w.Reviewer, EmailChoices.Decision);
        Assert.Equal(0, await SendAsync(w));

        await NewReportAsync(w, 32.61m);
        await Get<INotificationService>().MarkAllReadAsync(w.Reviewer.Id);   // seen on the website
        Assert.Equal(0, await SendAsync(w));

        await NewReportAsync(w, 32.66m);
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Reviewer.Id).IsActive = false);   // the account was closed
        Assert.Equal(0, await SendAsync(w));
        Assert.Empty(outbox.Sent);
    }

    [Fact]
    public async Task The_night_is_quiet_and_the_morning_sends_what_still_waits()
    {
        var w = await SetUpWorldAsync();
        await OnAsync(w.Reviewer, EmailChoices.Decision);
        ClockTo(22, 0);
        var first = await NewReportAsync(w);
        await NewReportAsync(w, 32.61m, "Broken kerb by the market");
        Assert.Equal(0, await SendAsync(w));
        await Get<IReviewService>().AssignAsync(first.Id, w.Reviewer.Id);    // done in the night

        ClockTo(6, 29);
        Assert.Equal(0, await SendAsync(w));
        ClockTo(6, 30);
        Assert.Equal(1, await SendAsync(w));
        Assert.Contains("Broken kerb", Assert.Single(outbox.Sent).Body);
    }

    [Fact]
    public async Task A_dangerous_job_is_emailed_at_night_too()
    {
        var w = await SetUpWorldAsync();
        await OnAsync(w.Reviewer, EmailChoices.Decision);
        ClockTo(23, 0);
        var report = await NewReportAsync(w);
        await NewReportAsync(w, 32.61m);
        await ChangeAsync(db => db.Reports.Single(r => r.Id == report.Id).Priority = Statuses.ReportPriority.Critical);

        Assert.Equal(1, await SendAsync(w));
        Assert.EndsWith(report.Reference, Assert.Single(outbox.Sent).Subject);
    }

    [Theory]
    [InlineData(20, 59, false)]
    [InlineData(21, 0, true)]
    [InlineData(0, 0, true)]
    [InlineData(6, 29, true)]
    [InlineData(6, 30, false)]
    [InlineData(12, 0, false)]
    public void Quiet_hours_are_nine_in_the_evening_to_half_past_six(int hour, int minute, bool quiet) =>
        Assert.Equal(quiet, EmailChoices.IsQuiet(AmmanTime.ToUtc(new DateTime(2026, 12, 25, hour, minute, 0))));

    [Fact]
    public async Task One_citys_round_never_emails_another_city()
    {
        var here = await SetUpWorldAsync("SA");
        var there = await SetUpWorldAsync("SB");
        await OnAsync(here.Reviewer, EmailChoices.Decision);
        await OnAsync(there.Reviewer, EmailChoices.Decision);
        await NewReportAsync(here);
        await NewReportAsync(there);

        var city = SignedInTo(new AppUser { Role = "" }, here.City.Id);
        Assert.Equal(1, await city.GetRequiredService<IStaffEmailService>().SendWaitingAsync(here.City.Id));
        Assert.Equal(here.Reviewer.Email, Assert.Single(outbox.Sent).To);
    }
}
