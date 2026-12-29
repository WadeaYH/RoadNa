using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.AiCards;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The care words: fixed lines, picked by the kind of problem, the danger that was saved and what the resident ticked.</summary>
public sealed class CareWordsTests
{
    private static readonly string[] Kinds = [.. RoadNa.Web.Data.Seed.CategorySeeder.Categories.Select(c => c.Name)];
    private static readonly DateTime Noon = new(2098, 3, 10, 9, 0, 0, DateTimeKind.Utc), Evening = new(2098, 3, 10, 17, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Every_kind_of_the_site_has_its_own_two_lines()
    {
        var real = Kinds.Select(k => CareWords.ForDanger("real", k)!.Text).ToList();
        var life = Kinds.Select(k => CareWords.ForDanger("life", k)!.Text).ToList();
        Assert.Equal(Kinds.Length, real.Append("Something here can hurt you.").Distinct().Count() - 1);
        Assert.Equal(Kinds.Length, life.Append("Danger to life. Stay back.").Distinct().Count() - 1);
        Assert.All(life, l => Assert.StartsWith("Danger to life. ", l));
        Assert.Equal(CareKind.Life, CareWords.ForDanger("life", Kinds[0])!.Kind);
    }

    [Theory]
    [InlineData("none"), InlineData("small"), InlineData(null)]
    public void Without_a_real_danger_there_are_no_words_and_never_safe(string? danger) => Assert.Null(CareWords.ForDanger(danger, "Roads & Potholes"));

    [Fact]
    public void Another_kind_gets_the_general_words() =>
        Assert.Equal(("Something here can hurt you.", "Danger to life. Stay back."), (CareWords.ForDanger("real", null)!.Text, CareWords.ForDanger("life", "Something new")!.Text));

    [Fact]
    public void The_list_shows_one_line_the_danger_first_then_one_tick_in_his_order()
    {
        var ticks = CareWords.ForTicks(["night", "pedestrians", "school", "traffic", "school"]);
        Assert.Equal(["The road may be blocked. Watch for cars.", "A school is near. Watch for children.", "People may walk close by.", "Hard to see in the dark."], ticks.Select(t => t.Text));
        Assert.All(ticks, t => Assert.Equal(CareKind.Tick, t.Kind));   // a tick is never "real" or "life"
        Assert.Equal(ticks[0], new JobAbout(null, null, ticks).OnList(Noon));
        Assert.Equal(CareKind.Real, new JobAbout(null, CareWords.ForDanger("real", Kinds[0]), ticks).OnList(Noon)!.Kind);
        Assert.Null(new JobAbout("A hole.", null, []).OnList(Noon));
    }

    [Fact]
    public void Worse_at_night_is_on_the_list_only_in_the_dark()
    {
        var night = new JobAbout(null, null, CareWords.ForTicks(["night"]));
        Assert.Null(night.OnList(Noon));
        Assert.Equal(CareWords.Night, night.OnList(Evening)!.Text);
        Assert.Single(night.Ticks);   // the job page always has it
    }
}

/// <summary>The sentence for the crew: written once in the background, from what the AI already saw.</summary>
public class JobLineTests : ServiceTest
{
    private World w = null!;
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    private IJobLineService Lines => Get<IJobLineService>();
    private IAiCardRepository CardRows => Get<IAiCardRepository>();
    private AiReportCheckReply Good => new("A wide hole in the lane.", "agree", "clear", "good", "real", w.Category.Id, "high", "accept", "It fits.", 96, "qwen3.5:9B", false);
    private const string Line = "A wide hole in the right lane.";

    /// <summary>A report with a photo that the AI looked at (or not), given to the crew.</summary>
    private async Task<int> JobAsync(AiReportCheckReply? seen, string[]? flags = null)
    {
        var sent = await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Hole by the school gate", "It grows every day.", 32.55m, 35.85m, w.Category.Id) with { PhotoUrls = [Photos.Add()], Flags = flags ?? [] });
        Assert.True(sent.Succeeded, sent.Error);
        if (seen is not null)
        {
            Ai.ReportCheck = seen;
            await Get<IReportCardService>().RunAsync((await CardRows.ReadLatestAsync(sent.Value.Id))!.Id, default);
        }
        Assert.True((await Get<IReviewService>().AssignAsync(sent.Value.Id, w.Reviewer.Id)).Succeeded);
        return sent.Value.Id;
    }

    private async Task<JobAbout> AboutAsync(int report) => (await Get<ITaskBoardService>().GetTasksAsync(w.Member.Id, allCrews: false)).Todo.Single(c => c.Report.Id == report).About!;
    private Task<List<AiCard>> RowsAsync(int report) => Fresh().AiCards.Where(c => c.ReportId == report && c.Kind == "crew").OrderBy(c => c.Id).ToListAsync();

    [Fact]
    public async Task The_sentence_comes_from_what_the_AI_already_saw_and_is_written_once()
    {
        w = await SetUpWorldAsync();
        var report = await JobAsync(Good);
        Assert.Null((await AboutAsync(report)).Shows);                       // the page does not wait
        Assert.Equal("Something here can hurt you.", (await AboutAsync(report)).Danger!.Text);   // the words of a danger are there without it
        Assert.Equal(report, await Lines.NextDueAsync([]));

        (Ai.JobLine, Ai.ReportCheck) = (Line, null);
        var photosBefore = Ai.LastReportCheck;
        await Lines.RunAsync(report, default);

        Assert.Equal(Line, (await AboutAsync(report)).Shows);
        Assert.Same(photosBefore, Ai.LastReportCheck);                       // no second look at the photos
        var asked = Assert.Single(Ai.JobLinesAsked);
        Assert.Equal(("Hole by the school gate", "It grows every day.", w.Category.Name, "A wide hole in the lane."), (asked.Title, asked.Description, asked.Kind, asked.Shows));
        Assert.Null(await Lines.NextDueAsync([]));
        Assert.Equal(("crew", "done", (int?)null), Assert.Single(await RowsAsync(report)) is var row ? (row.Kind, row.Result!, row.TeamId) : default);
        Assert.Equal("done", (await Get<IReportCardService>().GetAsync(report))!.State);   // the reviewer's card is still the reviewer's
    }

    [Fact]
    public async Task A_change_of_the_report_hides_the_sentence_until_there_is_a_new_one()
    {
        w = await SetUpWorldAsync();
        var report = await JobAsync(Good);
        Ai.JobLine = Line;
        await Lines.RunAsync(report, default);

        await Get<IReportCardService>().ChangedAsync((await Get<IReportRepository>().FindAsync(report))!);
        await Get<IUnitOfWork>().SaveChangesAsync();
        Assert.Null((await AboutAsync(report)).Shows);
        Assert.Equal(report, await Lines.NextDueAsync([]));

        (Ai.JobLine, Ai.ReportCheck) = ("A small crack beside the wall.", Good with { Shows = "A crack.", Danger = "none" });
        await Lines.RunAsync(report, default);
        var about = await AboutAsync(report);
        Assert.Equal(("A small crack beside the wall.", null), (about.Shows, about.Danger));
        Assert.Equal("A crack.", Ai.JobLinesAsked[^1].Shows);                // the photos changed, so they were looked at again
    }

    [Fact]
    public async Task A_change_while_the_AI_writes_throws_the_sentence_away()
    {
        w = await SetUpWorldAsync();
        var report = await JobAsync(Good);
        Ai.JobLine = Line;
        Ai.WhileChecking = async _ => { Ai.WhileChecking = null; await Get<IReportCardService>().ChangedAsync((await Get<IReportRepository>().FindAsync(report))!); await Get<IUnitOfWork>().SaveChangesAsync(); };
        await Lines.RunAsync(report, default);
        Assert.Empty(await RowsAsync(report));
        Assert.Equal(report, await Lines.NextDueAsync([]));
    }

    [Theory]
    [InlineData("photo", "cannot_tell", "good"), InlineData("photo", "agree", "too_dark"), InlineData("look", "different", "good")]
    public async Task Photos_that_do_not_help_give_no_sentence_but_the_danger_stays(string advice, string match, string quality)
    {
        w = await SetUpWorldAsync();
        var report = await JobAsync(Good with { Advice = advice, Match = match, Quality = quality, Danger = "life" });
        Ai.JobLine = Line;
        await Lines.RunAsync(report, default);
        var about = await AboutAsync(report);
        Assert.Equal((null, CareKind.Life), (about.Shows, about.Danger!.Kind));
        Assert.Empty(Ai.JobLinesAsked);
        Assert.Null(await Lines.NextDueAsync([]));                            // it is not asked again
    }

    [Fact]
    public async Task With_the_AI_off_or_too_old_the_list_is_whole_and_it_is_asked_again_later()
    {
        w = await SetUpWorldAsync();
        var report = await JobAsync(null, ["school"]);
        (Ai.ReportCheck, Ai.JobLine) = (null, null);
        await Lines.RunAsync(report, default);                                // all of the AI is off
        var about = await AboutAsync(report);
        Assert.Equal((null, null, "A school is near. Watch for children."), (about.Shows, about.Danger, about.OnList(Now)!.Text));
        Assert.Null(await Lines.NextDueAsync([]));
        Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(report, await Lines.NextDueAsync([]));

        Ai.ReportCheck = Good;                                                // an older AI service: it knows the photos but not the sentence
        await Lines.RunAsync(report, default);
        about = await AboutAsync(report);
        Assert.Equal((null, CareKind.Real), (about.Shows, about.Danger!.Kind));
        Clock.Advance(TimeSpan.FromMinutes(3));
        (Ai.ReportCheck, Ai.JobLine) = (null, Line);
        await Lines.RunAsync(report, default);                                // the look was kept, so only the sentence is asked
        Assert.Equal(Line, (await AboutAsync(report)).Shows);
        Assert.Single(await RowsAsync(report));
    }

    [Theory]
    [InlineData(""), InlineData("A hole of 20 cm."), InlineData(" ")]
    public async Task An_answer_that_cannot_be_used_is_no_sentence(string line)
    {
        w = await SetUpWorldAsync();
        var report = await JobAsync(Good);
        Ai.JobLine = line;
        await Lines.RunAsync(report, default);
        Assert.Null((await AboutAsync(report)).Shows);
        Assert.Null(await Lines.NextDueAsync([]));
    }

    [Fact]
    public async Task The_danger_of_another_kind_gets_the_general_words()
    {
        w = await SetUpWorldAsync();
        await ChangeAsync(db => { var c = db.Categories.Single(k => k.Id == w.Category.Id); c.Name = "Parks & Trees"; });
        var wires = await AddCategoryAsync();
        var same = await JobAsync(Good);
        Assert.Equal("A branch may fall.", (await AboutAsync(same)).Danger!.Text);
        await ChangeAsync(db => db.AiCards.Where(c => c.ReportId == same).ToList().ForEach(c => c.CategoryId = wires.Id));
        Assert.Equal("Something here can hurt you.", (await AboutAsync(same)).Danger!.Text);
    }

    [Fact]
    public async Task The_ticks_of_joined_reports_count_too_each_one_once()
    {
        w = await SetUpWorldAsync();
        async Task<int> SendAsync(params string[] flags) => (await Get<IReportService>().CreateAsync((await AddUserAsync(w.City)).Id,
            Spot("Hole by the school gate", "It grows every day.", 32.55m, 35.85m, w.Category.Id) with { PhotoUrls = [Photos.Add()], Flags = flags })).Value.Id;
        var (first, second, main) = (await SendAsync("night", "school"), await SendAsync("traffic"), await SendAsync("school"));
        Assert.True((await Get<IReviewService>().MergeAsync(first, second, w.Reviewer.Id)).Succeeded);
        Assert.True((await Get<IReviewService>().MergeAsync(second, main, w.Reviewer.Id)).Succeeded);   // joined into one that is joined later
        Assert.True((await Get<IReviewService>().AssignAsync(main, w.Reviewer.Id)).Succeeded);
        Assert.Equal(["The road may be blocked. Watch for cars.", "A school is near. Watch for children.", "Hard to see in the dark."], (await AboutAsync(main)).Ticks.Select(t => t.Text));
    }
}
