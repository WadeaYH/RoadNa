using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Briefings;
using RoadNa.Web.Services.LiveRecords;
using Roles = RoadNa.Web.Infrastructure.Statuses.AppUserRole;

namespace RoadNa.Tests.Services;

/// <summary>The card under a live answer: made by the website from the records it read, for the rows the question is about.</summary>
public class LiveCardTests : ServiceTest
{
    protected override void AddMoreServices(IServiceCollection services) => new BriefingModule().Register(services, new ConfigurationBuilder().Build());

    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    private async Task<LiveRecords> Read(AppUser who, World w, string list, string question, string? report = null, string? before = null) =>
        (await SignedInTo(who, w.City.Id).GetRequiredService<ILiveRecordService>().ReadAsync(list, report, new LiveAsker(who.Id, who.Role, w.City.Id), new LiveAsked(question, before)))!;
    private Task DueInAsync(int orderId, double hours) => ChangeAsync(db => { var o = db.WorkOrders.Single(x => x.Id == orderId); (o.CreatedAt, o.DueAt) = (Now.AddHours(-48), Now.AddHours(hours)); });
    private async Task<string> ReferenceAsync(int reportId) => (await Fresh().Reports.SingleAsync(r => r.Id == reportId)).Reference;
    private Task PriorityAsync(int reportId, string priority) => ChangeAsync(db => db.Reports.Single(r => r.Id == reportId).Priority = priority);

    /// <summary>Three late jobs: critical and the least late, high, and low and the most late.</summary>
    private async Task<(World W, int[] Reports)> ThreeLateAsync()
    {
        var w = await SetUpWorldAsync();
        var jobs = new List<(int ReportId, int OrderId)>();
        // First all three, then their times: a crew that goes to an emergency gets no other job.
        foreach (var title in new[] { "Hole by the school", "Broken kerb", "Loose sign" }) jobs.Add(await AssignedJobAsync(w, 32.5568m + jobs.Count * 0.02m, title));
        foreach (var (job, (priority, hours)) in jobs.Zip(new[] { ("critical", -3), ("high", -30), ("low", -200) }))
        {
            await DueInAsync(job.OrderId, hours);
            await PriorityAsync(job.ReportId, priority);
        }
        var reports = jobs.Select(j => j.ReportId);
        return (w, [.. reports]);
    }

    [Fact]
    public async Task A_late_job_is_a_row_with_words_and_colour_and_its_number_is_only_for_copying()
    {
        var (w, reports) = await ThreeLateAsync();
        var records = await Read(w.Manager, w, LiveLists.Late, "How many jobs are late now?");
        Assert.True(records.Sure);
        var card = records.Card;
        Assert.Equal((LiveShape.Rows, "Live records, 11:00 am", "/admin/sla-orders?show=breach", "Open Deadlines"), (card.Shape, card.Foot, card.Page, card.PageName));
        Assert.Equal(["Loose sign", "Broken kerb", "Hole by the school"], card.Rows!.Select(r => r.Title));
        var kerb = card.Rows![1];
        Assert.Equal(("1 day 6 h late", LiveTone.Late, await ReferenceAsync(reports[1])), (kerb.Tag, kerb.Tone, kerb.Reference));
        Assert.EndsWith("igh priority, not started", kerb.Small);
        Assert.All(card.Rows!, r => { Assert.DoesNotContain("RN-", r.Title + r.Small + r.Tag); Assert.StartsWith("i-report-", r.Icon); });
        Assert.Null(card.More);
        Assert.Equal(card.ToJson(), LiveCard.FromJson(card.ToJson())!.ToJson());
    }

    [Theory]
    [InlineData("Which late jobs are critical?", "Hole by the school", "1 of the 3 late jobs in the city is critical priority.")]
    [InlineData("Which late jobs are critical or high?", "Broken kerb,Hole by the school", "2 of the 3 late jobs in the city are ")]
    [InlineData("Which job is the most late?", "Loose sign", "1 of the 3 late jobs in the city is the one that is late the longest.")]
    [InlineData("أي الأعمال المتأخرة حرجة؟", "Hole by the school", "1 of the 3 late jobs in the city is critical priority.")]
    public async Task A_question_about_some_rows_gets_only_those_in_the_text_and_in_the_card(string question, string titles, string first)
    {
        var (w, _) = await ThreeLateAsync();
        var records = await Read(w.Manager, w, LiveLists.Late, question);
        Assert.True(records.Sure);
        Assert.Equal(titles.Split(','), records.Card.Rows!.Select(r => r.Title));
        Assert.StartsWith(first, records.Text);
        Assert.Equal(titles.Split(',').Length, records.Text.Split("\n- ").Length - 1);
    }

    [Fact]
    public async Task When_nothing_fits_there_are_no_rows_and_a_named_crew_gets_its_own()
    {
        var (w, _) = await ThreeLateAsync();
        var none = await Read(w.Manager, w, LiveLists.Late, "Which late jobs are medium priority?");
        Assert.Equal((LiveShape.None, 0, true), (none.Card.Shape, none.Count, none.Sure));
        Assert.StartsWith("None of the 3 late jobs in the city is medium priority. 3 jobs are late in the city.", none.Text);
        var crew = await Read(w.Manager, w, LiveLists.Late, $"How many late jobs does {w.Team.Name} have?");
        Assert.Equal((3, true), (crew.Card.Rows!.Count, crew.Sure));
        Assert.StartsWith("3 jobs are late in the city.", crew.Text);
    }

    [Theory]
    [InlineData("Which late jobs are near the school?")]
    [InlineData("Which late jobs are not critical?")]
    [InlineData("Which crews have the late jobs?")]
    [InlineData("Which jobs were late yesterday?")]
    [InlineData("Why are they late?")]
    public async Task One_word_that_is_not_understood_means_no_card(string question)
    {
        var (w, _) = await ThreeLateAsync();
        var records = await Read(w.Manager, w, LiveLists.Late, question);
        Assert.False(records.Sure);
        Assert.StartsWith("3 jobs are late in the city.", records.Text);   // the model still reads the whole list
    }

    [Fact]
    public async Task A_question_that_goes_on_from_a_part_is_not_sure()
    {
        var (w, _) = await ThreeLateAsync();
        Assert.True((await Read(w.Manager, w, LiveLists.Late, "which of them are critical?", before: "How many jobs are late now?")).Sure);
        Assert.False((await Read(w.Manager, w, LiveLists.Late, "which of them are critical?", before: "Which late jobs are with the new crew?")).Sure);
        Assert.False((await Read(w.Manager, w, LiveLists.Late, "which of them are high?", before: "Which late jobs are critical?")).Sure);
    }

    [Fact]
    public async Task An_Arabic_question_gets_an_Arabic_card()
    {
        var (w, _) = await ThreeLateAsync();
        var records = await Read(w.Manager, w, LiveLists.Late, "كم عدد الأعمال المتأخرة الآن؟");
        Assert.True(records.Sure);
        Assert.Equal((true, "سجلات مباشرة، 11:00 ص", "افتح المواعيد", "العدد الكلي: 3."), (records.Card.Arabic, records.Card.Foot, records.Card.PageName, records.Lead));
        Assert.Equal(("Loose sign", "متأخر 8 أيام"), (records.Card.Rows![0].Title, records.Card.Rows[0].Tag));
        Assert.Contains("أولوية منخفضة", records.Card.Rows[0].Small);
    }

    [Fact]
    public async Task More_than_ten_rows_are_counted_and_a_part_is_looked_for_in_all_of_them()
    {
        var w = await SetUpWorldAsync();
        var ids = new List<int>();
        for (var i = 0; i < 13; i++)
            ids.Add((await Get<RoadNa.Web.Services.Reports.IReportService>().CreateAsync(w.Resident.Id, Spot($"Hole number {i}", "Deep.", 32.50m + i * 0.01m, 35.8469m, w.Category.Id))).Value.Id);
        await ChangeAsync(db => { foreach (var r in db.Reports.Where(r => ids.Contains(r.Id))) r.Priority = r.Id == ids[12] ? "low" : "high"; });
        var all = (await Read(w.Reviewer, w, LiveLists.ToReview, "Which reports wait for a review?")).Card;
        Assert.Equal((10, "10 of 13 are shown here", "/admin/review-assign?tab=review"), (all.Rows!.Count, all.More, all.Page));
        var low = await Read(w.Reviewer, w, LiveLists.ToReview, "Which reports to review are low priority?");   // the last one of the list, behind the ten
        Assert.Equal(("Hole number 12", (string?)null, 1), (low.Card.Rows!.Single().Title, low.Card.More, low.Count));
    }

    [Fact]
    public async Task Money_shows_what_is_spent_and_who_is_over()
    {
        var w = await SetUpWorldAsync();
        var none = (await Read(w.Manager, w, LiveLists.Budget, "How much of the budget is left?")).Card;
        Assert.Equal((LiveShape.Money, "0", "JOD spent"), (none.Shape, none.Big, none.Unit));
        Assert.StartsWith("No budget yet.", none.Say);
        await ChangeAsync(db => db.Budgets.Add(new Budget { DepartmentId = w.Department.Id, Year = (short)AmmanTime.ToLocal(Now).Year, Amount = 1000 }));
        var fresh = await Read(w.Manager, w, LiveLists.Budget, "How much of the budget is left?");
        Assert.StartsWith("Everything is left: 1,000 JOD. No cost is written down for 2098 yet.", fresh.Text);
        Assert.StartsWith("No cost is written down for 2098 yet.", fresh.Card.Say);
        Assert.Equal((0, "1,000 JOD left"), (fresh.Card.Parts!.Single().Percent, fresh.Card.Parts!.Single().Say));
        Assert.False((await Read(w.Manager, w, LiveLists.Budget, "Which repair cost the most?")).Sure);

        // Spent more than its budget: its own words in the text, and another department has none.
        var job = await AssignedJobAsync(w);
        await ChangeAsync(db => { db.Departments.Add(new Department { Name = "Parks", MunicipalityId = w.City.Id }); db.WorkCosts.Add(new WorkCost { WorkOrderId = job.OrderId, Kind = Statuses.WorkCostKind.Materials, Amount = 1250, RecordedById = w.Supervisor.Id, RecordedAt = Now }); });
        var over = await Read(w.Manager, w, LiveLists.Budget, "How much of the budget is left?");
        Assert.StartsWith("The departments are 250 JOD over their budgets together.", over.Text);
        Assert.Equal(("250", "JOD over", "250 JOD over", LiveTone.Late), (over.Card.Big, over.Card.Unit, over.Card.Parts![^1].Say, over.Card.Parts[^1].Tone));   // the order of the Budget page: without a budget first
        Assert.DoesNotContain("Parks", over.Told);   // the model gets the totals and who is over, not every department
        var parks = await Read(w.Manager, w, LiveLists.Budget, "How much does Parks have left?");
        Assert.Equal(("Parks has no budget for 2098 yet.", "Parks"), (parks.Lead, parks.Card.Parts!.Single().Name));
    }

    [Fact]
    public async Task Today_is_tiles_and_a_reviewer_gets_no_late_tile_and_another_page()
    {
        var (w, _) = await ThreeLateAsync();
        var manager = (await Read(w.Manager, w, LiveLists.Today, "What is happening today?")).Card;
        Assert.Equal((LiveShape.Tiles, "/admin/dashboard"), (manager.Shape, manager.Page));
        Assert.Contains(new LiveTile(3, "Late"), manager.Tiles!);
        // The model gets only the two sentences, never the number of every tile.
        var told = await Read(w.Manager, w, LiveLists.Today, "What is happening today?");
        Assert.Equal(("3 reports are open in the city now, and 3 jobs are late.", true), (told.Told, told.Text.Contains("- Waiting for a crew: 0")));
        var reviewer = (await Read(w.Reviewer, w, LiveLists.Today, "What is happening today?")).Card;
        Assert.Equal("/admin/work-board", reviewer.Page);
        Assert.DoesNotContain(reviewer.Tiles!, t => t.Name is "Late" or "Close to the deadline");
        Assert.Equal("Closed today", (await Read(w.Manager, w, LiveLists.Today, "How many reports were closed today?")).Card.Tiles!.Single().Name);
    }

    [Fact]
    public async Task A_crew_opens_its_own_jobs_and_sees_its_week_as_days()
    {
        var (w, _) = await ThreeLateAsync();
        var jobs = (await Read(w.Member, w, LiveLists.MyTasks, "Which of our jobs are late?")).Card;
        Assert.Equal(3, jobs.Rows!.Count);
        Assert.All(jobs.Rows, r => Assert.Matches(@"^/team/task/\d+$", r.Page));
        Assert.Single((await Read(w.Leader, w, LiveLists.MyTasks, "Which job is next for our crew?")).Card.Rows!);
        var today = AmmanTime.Today(Now);
        await ChangeAsync(db => db.TeamShifts.Add(new TeamShift { TeamId = w.Team.Id, Day = today, Kind = Statuses.ShiftKind.Off }));
        var week = (await Read(w.Leader, w, LiveLists.MyShift, "When do we work this week?")).Card;
        Assert.Equal((7, "Off", "Today"), (week.Rows!.Count, week.Rows[0].Tag, week.Rows[0].Title));
        Assert.Equal("Tomorrow", (await Read(w.Leader, w, LiveLists.MyShift, "Do we work tomorrow?")).Card.Rows!.Single().Title);
    }

    [Fact]
    public void No_card_leads_to_a_page_the_role_cannot_open()
    {
        var controllers = typeof(StaffPages).Assembly.GetTypes().Where(t => t.IsAssignableTo(typeof(Controller)) && t.GetCustomAttribute<AllowRolesAttribute>() is not null).ToList();
        var slug = new SlugifyParameterTransformer();
        foreach (var role in new[] { Roles.Reviewer, Roles.Supervisor, Roles.Manager, Roles.Admin, Roles.TeamLeader, Roles.TeamMember })
            foreach (var list in LiveLists.For(role))
                if (LivePages.For(list.Key, role) is { } link)
                {
                    var parts = link.Page.Split('?', '#')[0].Split('/');
                    var page = controllers.Single(t => string.Equals(t.GetCustomAttribute<AreaAttribute>()?.RouteValue, parts[1], StringComparison.OrdinalIgnoreCase)
                        && slug.TransformOutbound(t.Name.Replace("Controller", "")) == parts[2]);
                    Assert.True(page.GetCustomAttribute<AllowRolesAttribute>()!.Roles!.Split(',').Contains(role), $"{role}: {link.Page}");
                }
    }

    [Theory]
    [InlineData("47,499 JOD is left.", true)]
    [InlineData("بقي ٤٧٬٤٩٩ دينار.", true)]
    [InlineData("55,000 JOD is left together.", false)]
    [InlineData("Roads is 781 JOD over its budget.", true)]
    public void What_is_left_is_the_big_number_of_the_card(string answer, bool fits) =>
        Assert.Equal(fits, LiveNumbers.FitsCard(answer, new LiveCard(LiveShape.Money, "", false) { Big = "47,499" }, "47,499 JOD is left."));

    // ---------- In the chat ----------

    private async Task<(int ChatId, ChatEntry Entry)> AskAsync(World w, AppUser who, string list, string question, string? written)
    {
        Ai.Use = new AiChatUse(list, null, question);
        Ai.Written = written is null ? null : _ => written;
        var chats = SignedInTo(who, w.City.Id).GetRequiredService<IChatService>();
        var asked = (await chats.AskAsync(who.Id, null, question)).Value;
        await chats.AnswerAsync(asked.MessageId, default);
        Clock.Advance(TimeSpan.FromSeconds(5));
        return (asked.ChatId, (await chats.OpenAsync(who.Id, asked.ChatId))!.Messages.Single());
    }

    [Fact]
    public async Task The_sentences_never_repeat_the_rows()
    {
        var (w, reports) = await ThreeLateAsync();
        string a = await ReferenceAsync(reports[0]), b = await ReferenceAsync(reports[1]);
        const string q = "Which jobs are late now?", first = "3 jobs are late in the city.";
        Assert.Equal("3 jobs are late.", (await AskAsync(w, w.Manager, LiveLists.Late, q, $"3 jobs are late:\n- {a} \"Hole\"\n- {b} \"Kerb\"")).Entry.Answer);
        Assert.True(Ai.LastChat!.Card);
        Assert.Equal(first, (await AskAsync(w, w.Manager, LiveLists.Late, q, $"{a} is the first late job.")).Entry.Answer);
        Assert.Equal(first, (await AskAsync(w, w.Manager, LiveLists.Late, q, "هناك 3 أعمال متأخرة.")).Entry.Answer);
        Assert.Equal("هناك 3 أعمال متأخرة.", (await AskAsync(w, w.Manager, LiveLists.Late, "كم عدد الأعمال المتأخرة الآن؟", "هناك 3 أعمال متأخرة.")).Entry.Answer);
        Assert.Equal("One job is new.", (await AskAsync(w, w.Manager, LiveLists.Late, "Which late jobs are high?", "One job is new: \"Broken kerb\", high, 1 day 6 h late.")).Entry.Answer);
        Assert.Equal("3 jobs are late.", (await AskAsync(w, w.Manager, LiveLists.Late, q, "3 jobs are late. The last one has the title Loose sign. Another one.")).Entry.Answer);
        Assert.Equal(first, (await AskAsync(w, w.Manager, LiveLists.Late, q, "3 jobs are late, " + string.Join(" and ", Enumerable.Repeat("one of them has a long story", 9)) + ".")).Entry.Answer);
        Assert.Equal($"{first} These are late.", (await AskAsync(w, w.Manager, LiveLists.Late, q, $"These are late:\n- {a} \"Hole\"")).Entry.Answer);
        Assert.Equal(first, (await AskAsync(w, w.Manager, LiveLists.Late, q, $"3 jobs are late: {a} and {b}.")).Entry.Answer);
        Assert.Equal("3 jobs are late. \"Hole\" is critical.", (await AskAsync(w, w.Manager, LiveLists.Late, q, $"3 jobs are late. {a} \"Hole\" is critical.")).Entry.Answer);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("17 jobs are late.")]
    public async Task Without_a_good_sentence_the_first_one_of_the_records_stands_above_the_card(string? written)
    {
        var (w, _) = await ThreeLateAsync();
        var (_, m) = await AskAsync(w, w.Manager, LiveLists.Late, "Which jobs are late now?", written);
        Assert.Equal(("3 jobs are late in the city.", 3), (m.Answer, m.Card!.Rows!.Count));
        // Not sure which rows, and no model: then the whole list, that is what the sentence is about.
        (_, m) = await AskAsync(w, w.Manager, LiveLists.Late, "Which late jobs are near the school?", written);
        Assert.Equal(("3 jobs are late in the city.", 3), (m.Answer, m.Card!.Rows!.Count));
    }

    [Fact]
    public async Task Today_in_numbers_says_both_things_of_its_first_sentence()
    {
        var (w, _) = await ThreeLateAsync();
        const string both = "3 reports are open in the city now, and 3 jobs are late.";
        await ChangeAsync(db => db.WorkOrders.OrderBy(o => o.Id).First().DueAt = Now.AddDays(3));
        Assert.Equal(both.Replace("3 jobs", "2 jobs"), (await AskAsync(w, w.Manager, LiveLists.Today, "What is happening today?", "2 jobs are late now.")).Entry.Answer);
        Assert.Equal("2 jobs are late, 3 reports are open.", (await AskAsync(w, w.Manager, LiveLists.Today, "What is happening today?", "2 jobs are late, 3 reports are open.")).Entry.Answer);
    }

    [Fact]
    public async Task A_crews_answer_never_speaks_of_the_whole_city()
    {
        var (w, _) = await ThreeLateAsync();
        Assert.Equal("3 of our jobs are late.", (await AskAsync(w, w.Leader, LiveLists.MyTasks, "Which of our jobs are late?", "3 of our jobs are late.")).Entry.Answer);
        var kept = (await AskAsync(w, w.Leader, LiveLists.MyTasks, "Which of our jobs are late?", "3 jobs are late in the city.")).Entry;
        Assert.DoesNotContain("in the city", kept.Answer);
        Assert.Equal(3, kept.Card!.Rows!.Count);
    }

    [Fact]
    public async Task Not_sure_which_rows_means_the_sentence_alone_with_the_quiet_line()
    {
        var (w, _) = await ThreeLateAsync();
        var (_, m) = await AskAsync(w, w.Manager, LiveLists.Late, "Which late jobs are near the school?", "1 of the 3 is near the school.");
        Assert.Equal(("1 of the 3 is near the school.", LiveShape.None, "Live records, 11:00 am"), (m.Answer, m.Card!.Shape, m.Card.Foot));
        Assert.Null(m.Card.Rows);
        Assert.False(Ai.LastChat!.Card);
    }

    [Fact]
    public async Task A_row_opens_the_page_where_the_report_is_now_and_no_other_role_or_city_sees_the_card()
    {
        var (w, reports) = await ThreeLateAsync();
        var (chat, m) = await AskAsync(w, w.Manager, LiveLists.Late, "Which jobs are late now?", "3 jobs are late.");
        var number = await ReferenceAsync(reports[2]);
        Assert.Equal($"/admin/sla-orders?q={number}", m.Card!.Rows![0].Page);
        await ChangeAsync(db => db.Reports.Single(r => r.Id == reports[2]).Stage = Statuses.ReportStage.Closed);
        async Task<ChatEntry> Open() => (await SignedIn(w.Manager).GetRequiredService<IChatService>().OpenAsync(w.Manager.Id, chat))!.Messages.Single();
        Assert.Equal($"/admin/archive?q={number}", (await Open()).Card!.Rows![0].Page);

        Assert.Null(await SignedIn(w.Supervisor).GetRequiredService<IChatService>().OpenAsync(w.Supervisor.Id, chat));
        // An answer from before the cards keeps working without one, and so does one whose text cannot be read.
        await ChangeAsync(db => db.AiChatSources.Single(s => s.MessageId == m.Id).Card = "{ not json");
        Assert.Null((await Open()).Card);
        await ChangeAsync(db => db.AiChatSources.Single(s => s.MessageId == m.Id).Card = null);
        Assert.Equal(("3 jobs are late.", true), ((await Open()).Answer, (await Open()).Sources.Single().Live));

        await ChangeAsync(db => db.AiChatSources.Single(s => s.MessageId == m.Id).Card = m.Card.ToJson());
        Assert.NotNull((await Open()).Card);
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Manager.Id).Role = Roles.Reviewer);
        Assert.Null((await Open()).Card);
        var second = await SetUpWorldAsync("TB");
        await ChangeAsync(db => { var u = db.Users.Single(u => u.Id == w.Manager.Id); (u.Role, u.MunicipalityId) = (Roles.Manager, second.City.Id); });
        Assert.Null(await SignedInTo(w.Manager, second.City.Id).GetRequiredService<IChatService>().OpenAsync(w.Manager.Id, chat));
    }
}
