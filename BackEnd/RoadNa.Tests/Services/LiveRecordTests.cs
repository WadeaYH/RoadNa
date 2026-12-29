using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Briefings;
using RoadNa.Web.Services.LiveRecords;
using RoadNa.Web.Services.Work;
using States = RoadNa.Web.Infrastructure.Statuses.AiChatMessageState;
using Roles = RoadNa.Web.Infrastructure.Statuses.AppUserRole;

namespace RoadNa.Tests.Services;

/// <summary>The live answers of RoadNa AI: the model only names a list, the website decides who may have it and what stands in it.</summary>
public class LiveRecordTests : ServiceTest
{
    protected override void AddMoreServices(IServiceCollection services) => new BriefingModule().Register(services, new ConfigurationBuilder().Build());

    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    /// <summary>Like the worker: the city is set, and the asker comes from the saved question.</summary>
    private Task<LiveRecords?> Read(AppUser who, int cityId, string list, string? report = null) =>
        SignedInTo(who, cityId).GetRequiredService<ILiveRecordService>().ReadAsync(list, report, new LiveAsker(who.Id, who.Role, cityId));

    private async Task<string> Text(AppUser who, World w, string list, string? report = null) => (await Read(who, w.City.Id, list, report))!.Text;

    // The job starts now on the clock of the test; the table's own default is the real time, many years earlier.
    private Task DueInAsync(int orderId, double hours) => ChangeAsync(db => { var o = db.WorkOrders.Single(x => x.Id == orderId); (o.CreatedAt, o.DueAt) = (Now.AddHours(-48), Now.AddHours(hours)); });
    private async Task<string> ReferenceAsync(int reportId) => (await Fresh().Reports.SingleAsync(r => r.Id == reportId)).Reference;

    [Fact]
    public void Every_role_gets_its_own_lists_and_a_resident_none()
    {
        string[] Of(string role) => LiveLists.For(role).Select(l => l.Key).Order().ToArray();
        Assert.Equal(new[] { LiveLists.Today, LiveLists.ToReview, LiveLists.Waiting, LiveLists.Crews, LiveLists.Report }.Order(), Of(Roles.Reviewer));
        Assert.Equal(new[] { LiveLists.Today, LiveLists.Late, LiveLists.Close, LiveLists.ToCheck, LiveLists.Crews, LiveLists.Shifts, LiveLists.Report }.Order(), Of(Roles.Supervisor));
        Assert.Equal(new[] { LiveLists.MyTasks, LiveLists.MyShift }.Order(), Of(Roles.TeamLeader));
        Assert.Equal(Of(Roles.TeamLeader), Of(Roles.TeamMember));
        Assert.Equal(LiveLists.All.Select(l => l.Key).Except([LiveLists.MyTasks, LiveLists.MyShift]).Order(), Of(Roles.Manager));
        Assert.Equal(Of(Roles.Manager), Of(Roles.Admin));
        Assert.Empty(Of(Roles.Resident));
        Assert.Equal(LiveLists.All.Count, LiveLists.All.Select(l => l.Key).Distinct().Count());
    }

    [Fact]
    public async Task Every_list_can_be_read_by_its_roles_and_by_nobody_else()
    {
        var w = await SetUpWorldAsync();
        var admin = await AddUserAsync(null, Roles.Admin);
        await DueInAsync((await AssignedJobAsync(w)).OrderId, 40);
        foreach (var who in new[] { w.Resident, w.Reviewer, w.Supervisor, w.Manager, admin, w.Leader, w.Member })
            foreach (var list in LiveLists.All)
            {
                var records = await Read(who, w.City.Id, list.Key, "RN-2098-0001");
                Assert.True(LiveLists.For(who.Role).Contains(list) == records is not null, $"{who.Role} and {list.Key}");
                if (records is not null) Assert.InRange(records.Text.Length, 1, 2000);   // it must fit in one saved source
            }
        Assert.Null(await Read(w.Manager, w.City.Id, "salaries"));
    }

    [Fact]
    public async Task Late_jobs_are_counted_and_named_and_a_job_on_time_is_not_there()
    {
        var w = await SetUpWorldAsync();
        var late = await AssignedJobAsync(w);
        var fine = await AssignedJobAsync(w, 32.5768m, "Broken kerb");
        await DueInAsync(late.OrderId, -30);
        await DueInAsync(fine.OrderId, 40);

        var records = (await Read(w.Manager, w.City.Id, LiveLists.Late))!;
        Assert.Equal(1, records.Count);
        Assert.StartsWith("1 job is late in the city.", records.Text);
        Assert.Contains($"{await ReferenceAsync(late.ReportId)} \"Deep pothole on Al-Nuzha street\"", records.Text);
        Assert.Contains("1 day 6 h late", records.Text);
        Assert.DoesNotContain("Broken kerb", records.Text);
        Assert.Contains("Jobs past their deadline: 1", await Text(w.Manager, w, LiveLists.Today));
    }

    [Fact]
    public async Task A_supervisor_reads_the_crews_they_check_and_only_the_number_of_the_others()
    {
        var w = await SetUpWorldAsync();
        var job = await AssignedJobAsync(w);
        await DueInAsync(job.OrderId, -3);
        var other = await AddUserAsync(w.City, Roles.Supervisor);

        Assert.StartsWith("1 job is late with your crews.", await Text(w.Supervisor, w, LiveLists.Late));
        var theirs = (await Read(other, w.City.Id, LiveLists.Late))!;
        Assert.Equal((0, "No job is late with your crews. In the whole city: 1."), (theirs.Count!.Value, theirs.Text));
        Assert.Equal("You check no crew yet.", await Text(other, w, LiveLists.Crews));
        Assert.Equal("There is no crew to show.", await Text(other, w, LiveLists.Shifts));

        await SubmitJobAsync(w, job.OrderId);
        Assert.StartsWith("1 finished job waits for your check.", await Text(w.Supervisor, w, LiveLists.ToCheck));
        Assert.Equal("No finished work waits for a check.", await Text(other, w, LiveLists.ToCheck));
    }

    [Fact]
    public async Task Another_city_is_never_in_a_list()
    {
        var w = await SetUpWorldAsync();
        var second = await SetUpWorldAsync("TB");
        var job = await AssignedJobAsync(w);
        await DueInAsync(job.OrderId, -3);
        var number = await ReferenceAsync(job.ReportId);

        Assert.Equal(0, (await Read(second.Manager, second.City.Id, LiveLists.Late))!.Count);
        Assert.Equal("There is no report with this number in your city.", await Text(second.Manager, second, LiveLists.Report, number));
        Assert.Contains(number, await Text(w.Manager, w, LiveLists.Report, number));

        // The super admin gets the chosen city, not both.
        var admin = await AddUserAsync(null, Roles.Admin);
        Assert.Equal(1, (await Read(admin, w.City.Id, LiveLists.Late))!.Count);
        Assert.Equal(0, (await Read(admin, second.City.Id, LiveLists.Late))!.Count);

        // A manager who names another city, and a question whose city is not the one the tables are filtered by: nothing at all.
        Assert.Null(await Read(w.Manager, second.City.Id, LiveLists.Late));
        var asker = new LiveAsker(w.Manager.Id, w.Manager.Role, w.City.Id);
        Assert.Null(await SignedInTo(admin, second.City.Id).GetRequiredService<ILiveRecordService>().ReadAsync(LiveLists.Late, null, asker));
        Assert.Null(await Get<ILiveRecordService>().ReadAsync(LiveLists.Late, null, asker));
    }

    [Fact]
    public async Task A_role_or_an_account_that_changed_since_the_question_gets_nothing()
    {
        var w = await SetUpWorldAsync();
        var asker = new LiveAsker(w.Manager.Id, Roles.Manager, w.City.Id);
        async Task<bool> Reads() => await SignedInTo(w.Manager, w.City.Id).GetRequiredService<ILiveRecordService>().ReadAsync(LiveLists.Budget, null, asker) is not null;
        Assert.True(await Reads());
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Manager.Id).Role = Roles.Reviewer);
        Assert.False(await Reads());
        await ChangeAsync(db => { var u = db.Users.Single(x => x.Id == w.Manager.Id); u.Role = Roles.Manager; u.IsActive = false; });
        Assert.False(await Reads());
    }

    [Fact]
    public async Task A_crew_reads_its_own_jobs_and_its_own_shift()
    {
        var w = await SetUpWorldAsync();
        var job = await AssignedJobAsync(w);
        await DueInAsync(job.OrderId, -3);
        var department = await AddDepartmentAsync(w.City);
        var otherLeader = await AddUserAsync(w.City, Roles.TeamLeader);
        await AddTeamAsync(department, otherLeader, w.Supervisor);
        var alone = await AddUserAsync(w.City, Roles.TeamMember);
        Assert.True((await SignedIn(w.Manager).GetRequiredService<IShiftService>().SaveAsync(w.Manager.Id, w.Team.Id, AmmanTime.Today(Now), Statuses.ShiftKind.Evening, "")).Succeeded);

        foreach (var person in new[] { w.Leader, w.Member })
        {
            var mine = await Text(person, w, LiveLists.MyTasks);
            Assert.Contains("1 job to do, 1 late", mine);
            Assert.DoesNotContain("not late", mine);
            Assert.Contains(await ReferenceAsync(job.ReportId), mine);
            Assert.Contains("today evening (3 to 11 pm), tomorrow not planned", await Text(person, w, LiveLists.MyShift));
        }
        await DueInAsync(job.OrderId, 3);
        Assert.Contains("not late, due today", await Text(w.Leader, w, LiveLists.MyTasks));
        var theirs = await Text(otherLeader, w, LiveLists.MyTasks);
        Assert.Contains("0 jobs to do, 0 late", theirs);
        Assert.DoesNotContain("pothole", theirs);
        Assert.DoesNotContain("evening", await Text(otherLeader, w, LiveLists.MyShift));
        Assert.StartsWith("You are in no crew yet", await Text(alone, w, LiveLists.MyTasks));
        Assert.StartsWith("You are in no crew yet", await Text(alone, w, LiveLists.MyShift));
    }

    [Fact]
    public async Task One_report_is_found_by_its_number_and_never_names_the_resident()
    {
        var w = await SetUpWorldAsync();
        var job = await AssignedJobAsync(w);
        var number = await ReferenceAsync(job.ReportId);
        var text = await Text(w.Reviewer, w, LiveLists.Report, number);
        Assert.StartsWith($"Report {number} \"Deep pothole on Al-Nuzha street\"", text);
        Assert.Contains("given to a crew, not started", text);
        Assert.Contains(w.Team.Name, text);
        Assert.Contains(number, await Text(w.Reviewer, w, LiveLists.Report, $"report {number[^4..]}"));
        Assert.StartsWith("Write the number", await Text(w.Reviewer, w, LiveLists.Report, "the big hole"));
        Assert.StartsWith("Write the number", await Text(w.Reviewer, w, LiveLists.Report, null));
    }

    [Fact]
    public async Task A_long_list_counts_all_and_says_how_many_are_not_shown()
    {
        var w = await SetUpWorldAsync();
        for (var i = 0; i < 13; i++)
            Assert.True((await Get<RoadNa.Web.Services.Reports.IReportService>().CreateAsync(w.Resident.Id, Spot($"Hole number {i} with a rather long title so that the rows of this list are wide", "Deep.", 32.50m + i * 0.01m, 35.8469m, w.Category.Id))).Succeeded);
        var records = (await Read(w.Reviewer, w.City.Id, LiveLists.ToReview))!;
        Assert.Equal(13, records.Count);
        Assert.StartsWith("13 reports wait for a review.", records.Text);
        var shown = records.Text.Split("\n- ").Length - 1;
        Assert.EndsWith($"Not shown here: {13 - shown} more.", records.Text);
        Assert.InRange(records.Text.Length, 200, LiveRecordService.MaxLength + 60);
    }

    // ---------- In the chat ----------

    private async Task<ChatEntry> AskAsync(World w, AppUser who, string question = "How many jobs are late now?")
    {
        var chats = SignedInTo(who, w.City.Id).GetRequiredService<IChatService>();
        var asked = await chats.AskAsync(who.Id, null, question);
        Assert.True(asked.Succeeded, asked.Error);
        await chats.AnswerAsync(asked.Value.MessageId, default);
        Clock.Advance(TimeSpan.FromSeconds(5));
        return (await chats.OpenAsync(who.Id, asked.Value.ChatId))!.Messages.Single();
    }

    private async Task<World> OneLateJobAsync()
    {
        var w = await SetUpWorldAsync();
        await DueInAsync((await AssignedJobAsync(w)).OrderId, -30);
        Ai.Use = new AiChatUse(LiveLists.Late, null, "How many jobs are late now?");
        return w;
    }

    [Fact]
    public async Task The_answer_is_the_models_sentence_with_the_records_and_the_time_as_its_source()
    {
        var w = await OneLateJobAsync();
        Ai.Written = _ => "1 job is late now, by 1 day 6 h.";
        var done = await AskAsync(w, w.Manager);

        Assert.Equal((States.Done, "1 job is late now, by 1 day 6 h."), (done.State, done.Answer));
        Assert.Equal(new ChatSourceName(1, "Live records: late jobs, Monday 10 March 2098, 11:00 am", Live: true), done.Sources.Single());
        Assert.StartsWith("Now it is Monday, 10 March 2098, 11:00 am.\n1 job is late in the city.", Ai.LastRecords);
        Assert.Empty(Ai.LastChat!.Lists);

        var chats = SignedIn(w.Manager).GetRequiredService<IChatService>();
        Assert.StartsWith("1 job is late in the city.", (await chats.ReadSourceAsync(w.Manager.Id, done.Id, 1)).Value.Text);
        Assert.Equal(ChatService.Gone, (await SignedIn(w.Supervisor).GetRequiredService<IChatService>().ReadSourceAsync(w.Supervisor.Id, done.Id, 1)).Error);
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Manager.Id).Role = Roles.Reviewer);
        Assert.Contains("no longer open these records", (await SignedIn(w.Manager).GetRequiredService<IChatService>().ReadSourceAsync(w.Manager.Id, done.Id, 1)).Error);
    }

    [Theory]
    [InlineData("4 jobs are late now.")]
    [InlineData("Four jobs are late now.")]
    [InlineData("هناك ٤ أعمال متأخرة.")]
    [InlineData("There are no late jobs.")]
    [InlineData("")]
    public async Task A_number_that_is_not_in_the_records_is_never_shown(string written)
    {
        var w = await OneLateJobAsync();
        Ai.Written = _ => written;
        var done = await AskAsync(w, w.Manager);
        Assert.Equal(States.Done, done.State);
        Assert.StartsWith("1 job is late in the city.", done.Answer);
        Assert.Single(done.Sources);
    }

    [Theory]
    [InlineData("What waits for my decision?", ChatService.OldService)]
    [InlineData("ما الذي ينتظر قراري؟", ChatService.OldServiceArabic)]
    public async Task An_ai_service_from_before_the_live_lists_never_answers_from_the_documents(string question, string says)
    {
        var w = await OneLateJobAsync();
        Ai.Use = null;
        Ai.OldService = true;
        Ai.Chat = new AiChatReply("Nothing waits for your decision [1].", [new AiChatPart(1, "RoadNa main flow", "", "Reports are assigned to teams.", null, "main-flow.md")]);
        var told = await AskAsync(w, w.Manager, question);
        Assert.Equal((States.Done, says, 0), (told.State, told.Answer, told.Sources.Count));

        Ai.OldService = false;
        Assert.Equal("Nothing waits for your decision [1].", (await AskAsync(w, w.Manager, question)).Answer);
    }

    [Fact]
    public async Task When_the_ai_stops_after_choosing_the_list_itself_is_the_answer()
    {
        var w = await OneLateJobAsync();
        Assert.StartsWith("1 job is late in the city.", (await AskAsync(w, w.Manager)).Answer);
    }

    [Fact]
    public async Task A_list_the_role_does_not_have_is_refused_even_when_the_ai_asks_for_it()
    {
        var w = await SetUpWorldAsync();
        Ai.Use = new AiChatUse(LiveLists.Budget, null, "How much money is left?");
        Ai.Written = records => records;
        foreach (var who in new[] { w.Reviewer, w.Supervisor, w.Leader, w.Member })
        {
            var refused = await AskAsync(w, who, "How much money is left?");
            Assert.Equal((States.Failed, (string?)null, 0), (refused.State, refused.Answer, refused.Sources.Count));
            Assert.DoesNotContain(Ai.LastChat!.Lists, l => l.Key == LiveLists.Budget);
        }
        Assert.Null(Ai.LastRecords);
    }

    [Theory]
    [InlineData("One item waits for your decision.", false)]
    [InlineData("There is only 1 job late.", false)]
    [InlineData("1 of them is late by 2 days.", true)]
    [InlineData("1 day is what the last one is late.", true)]
    public void One_is_wrong_when_there_are_more(string answer, bool fits) => Assert.Equal(fits, LiveNumbers.Fit(answer, "4 wait. 1 job, 3 votes, 2 days", 4));

    [Fact]
    public void A_shortened_list_always_says_how_many_there_are()
    {
        string Rows(int n) => string.Join('\n', Enumerable.Range(1, n).Select(i => $"- job {i}"));
        Assert.Equal("48 jobs are late.\nThese are late:\n" + Rows(5), LiveNumbers.Complete("These are late:\n" + Rows(10), "48 jobs are late.", 48));
        Assert.Equal("48 are late:\n" + Rows(5), LiveNumbers.Complete("48 are late:\n" + Rows(10), "48 jobs are late.", 48));
        Assert.Equal("Late:\n" + Rows(3), LiveNumbers.Complete("Late:\n" + Rows(3), "3 jobs are late.", 3));
        Assert.StartsWith("العدد الكلي: 48.\n", LiveNumbers.Complete("الأعمال المتأخرة:\n" + Rows(3), "48 jobs are late.", 48));
        Assert.Equal("Two crews have them.", LiveNumbers.Complete("Two crews have them.", "48 jobs are late.", 48));
    }

    [Fact]
    public async Task Offers_and_applications_are_never_one_number()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.VolunteerOffers.AddRange(Enumerable.Range(1, 2).Select(n => new VolunteerOffer
            { UserId = w.Resident.Id, MunicipalityId = w.City.Id, Kind = "work", What = $"Help {n}", Status = "new", CreatedAt = Now.AddDays(-n) })));
        var text = await Text(w.Manager, w, LiveLists.Volunteers);
        Assert.StartsWith("- No volunteer application waits for an answer.\n- 2 offers of free help wait for an answer, the oldest for 2 days.\n- No volunteer ad is open.", text);
        Assert.DoesNotContain("Waiting for an answer:", text);
    }

    [Fact]
    public async Task The_oldest_report_and_the_crews_with_late_jobs_are_said_in_words()
    {
        var w = await SetUpWorldAsync();
        var reports = Get<RoadNa.Web.Services.Reports.IReportService>();
        var old = (await reports.CreateAsync(w.Resident.Id, Spot("Old and small", "Small.", 32.51m, 35.8469m, w.Category.Id))).Value;
        Clock.Advance(TimeSpan.FromHours(5));
        var urgent = (await reports.CreateAsync(w.Resident.Id, Spot("New and critical", "Large.", 32.53m, 35.8469m, w.Category.Id))).Value;
        await ChangeAsync(db => { db.Reports.Single(r => r.Id == old.Id).Priority = "low"; db.Reports.Single(r => r.Id == urgent.Id).Priority = "critical"; });
        var text = await Text(w.Reviewer, w, LiveLists.ToReview);
        Assert.Contains($"The oldest, waiting longest, is {await ReferenceAsync(old.Id)} \"Old and small\": 5 h.", text);
        Assert.True(text.IndexOf("- " + await ReferenceAsync(urgent.Id)) < text.IndexOf("- " + await ReferenceAsync(old.Id)));

        await DueInAsync((await AssignedJobAsync(w, 32.60m)).OrderId, -3);
        await DueInAsync((await AssignedJobAsync(w, 32.62m, "Second")).OrderId, -4);
        Assert.Contains($"By crew: {w.Team.Name} has 2.", await Text(w.Manager, w, LiveLists.Late));
        Assert.Contains("No shift is planned yet for 1 crew for the next 7 days, today included.", await Text(w.Manager, w, LiveLists.Shifts));
    }

    [Theory]
    [InlineData("3 jobs are late, the oldest by 2 days.", true)]
    [InlineData("Three jobs are late.", true)]
    [InlineData("٣ أعمال متأخرة", true)]
    [InlineData("No, 3 jobs are late.", true)]
    [InlineData("1. RN-2026-0005\n2. RN-2026-0007", true)]
    [InlineData("7,000 JOD is left.", true)]
    [InlineData("7000 JOD is left.", true)]
    [InlineData("One of them is with Crew 4.", true)]
    [InlineData("5 jobs are late.", false)]
    [InlineData("RN-2026-0006 is late.", false)]
    [InlineData("70,000 JOD is left.", false)]
    [InlineData("Seven jobs are late.", false)]     // 7 stands only in the number of a report
    [InlineData("Eleven jobs are late.", false)]
    [InlineData("None are late.", false)]
    [InlineData("لا توجد أعمال متأخرة", false)]
    public void The_number_check(string answer, bool fits) =>
        Assert.Equal(fits, LiveNumbers.Fit(answer, "3 jobs are late.\n- RN-2026-0005, 2 days late, Crew 4\n- RN-2026-0007, 10 h late\n7,000 JOD left", 3));

    [Fact]
    public void A_crews_own_jobs_are_never_called_those_of_the_city()
    {
        Assert.True(LiveNumbers.SaysCity("27 عمل متأخر في المدينة الآن."));
        Assert.True(LiveNumbers.SaysCity("27 jobs are late in the city."));
        Assert.False(LiveNumbers.SaysCity("27 of our jobs are late."));
        Assert.False(LiveNumbers.Fit("All 27 jobs are late.", "Now it is noon.\n27 of the 28 jobs your crew has to do are late.", 27));
        Assert.True(LiveNumbers.Fit("All 27 jobs are late.", "27 jobs are late.", 27));
    }

    [Fact]
    public void Two_in_one_Arabic_word_is_a_number_too()
    {
        Assert.False(LiveNumbers.Fit("لا دوام في اليومين القادمين", "No shift is planned yet for the next 7 days.", null));
        Assert.True(LiveNumbers.Fit("متأخر يومين", "- 2 days late", null));
    }
}
