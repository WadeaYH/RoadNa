using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.Controllers;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.AiCards;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Tests.Services;

/// <summary>The AI card of a new report: written in the background, about what is on the report now, and never deciding anything.</summary>
public class ReportCardTests : ServiceTest
{
    private World w = null!;
    private Category other = null!;
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    private IReportCardService Cards => Get<IReportCardService>();
    private AiReportCheckReply Good => new("A deep hole in the lane.", "agree", "clear", "good", "real", w.Category.Id, "high", "accept", "The photo shows the hole.", 96, "qwen3.5:9B", false);

    private async Task<Report> SendAsync(int photos = 1)
    {
        w = await SetUpWorldAsync();
        other = await AddCategoryAsync();
        var urls = Enumerable.Range(0, photos).Select(_ => Photos.Add()).ToList();
        var sent = await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Hole by the school gate", "It grows every day.", 32.55m, 35.85m, w.Category.Id) with { PhotoUrls = urls, Flags = ["school"] });
        Assert.True(sent.Succeeded, sent.Error);
        return sent.Value;
    }

    private Task<List<AiCard>> RowsAsync(int reportId) => Fresh().AiCards.Where(c => c.ReportId == reportId).OrderBy(c => c.Id).ToListAsync();
    private async Task<AiCard> LastAsync(int reportId) => (await RowsAsync(reportId))[^1];
    private async Task<AiCard> RunAsync(int reportId, AiReportCheckReply? reply)
    {
        Ai.ReportCheck = reply;
        await Cards.RunAsync((await LastAsync(reportId)).Id, default);
        return await LastAsync(reportId);
    }

    [Fact]
    public async Task A_new_report_gets_its_card_in_the_background()
    {
        var report = await SendAsync(photos: 4);
        Assert.Equal("waiting", (await Cards.GetAsync(report.Id))!.State);
        Assert.Equal((await LastAsync(report.Id)).Id, await Get<IAiCardRepository>().NextReportDueAsync(Now, []));

        var row = await RunAsync(report.Id, Good);
        Assert.Equal(("done", "agree", "high", (byte?)96, w.City.Id, Now), (row.Result, row.PhotoMatch, row.Priority, row.Confidence, row.MunicipalityId, row.FinishedAt));
        Assert.Equal(3, row.PhotoIds!.Split('-').Length);

        var card = (await Cards.GetAsync(report.Id))!;
        Assert.Equal(("done", "good", "Looks right", 96, "High"), (card.State, card.Tone, card.Advice, card.Confidence, card.Urgency));
        Assert.StartsWith("Looked at 3 photos, ", card.Foot);
        Assert.Null(await Get<IAiCardRepository>().NextReportDueAsync(Now, []));

        // It changed nothing on the report.
        var saved = await Fresh().Reports.SingleAsync(r => r.Id == report.Id);
        Assert.Equal((report.CategoryId, report.Priority, "review"), (saved.CategoryId, saved.Priority, saved.Stage));
    }

    [Fact]
    public async Task The_AI_gets_no_name_and_no_place()
    {
        var report = await SendAsync();
        await RunAsync(report.Id, Good);
        var asked = Ai.LastReportCheck!;
        Assert.Equal(("Hole by the school gate", "It grows every day.", w.Category.Id, 1, "school"), (asked.Title, asked.Description, asked.CategoryId, asked.Pictures.Count, asked.Flags.Single()));
        var sent = System.Text.Json.JsonSerializer.Serialize(asked);
        foreach (var secret in new[] { w.Resident.FullName, w.Resident.Email!, report.Reference, "32.55", "35.85", w.City.Name }) Assert.DoesNotContain(secret, sent);
    }

    [Fact]
    public async Task A_change_of_the_photos_or_the_words_makes_a_new_card()
    {
        var report = await SendAsync();
        await RunAsync(report.Id, Good);
        var service = SignedIn(w.Resident).GetRequiredService<IReportService>();

        Assert.True((await service.AddPhotoAsync(report.Id, w.Resident.Id, Photos.Add())).Succeeded);
        Assert.True((await service.EditAsync(report.Id, w.Resident.Id, "Hole by the school gate", "It is deeper now.")).Succeeded);
        var rows = await RowsAsync(report.Id);
        Assert.Equal(["done", "stopped", null], rows.Select(r => r.Result));
        // The same words again change nothing.
        Assert.True((await service.EditAsync(report.Id, w.Resident.Id, "Hole by the school gate", "It is deeper now.")).Succeeded);
        Assert.Equal(3, (await RowsAsync(report.Id)).Count);

        // It waits half a minute for the next change, then looks once.
        Assert.Null(await Get<IAiCardRepository>().NextReportDueAsync(Now, []));
        Assert.Equal(rows[2].Id, await Get<IAiCardRepository>().NextReportDueAsync(Now.AddSeconds(30), []));
        await RunAsync(report.Id, Good);
        Assert.Equal((2, "It is deeper now."), (Ai.LastReportCheck!.Pictures.Count, Ai.LastReportCheck.Description));
    }

    [Fact]
    public async Task An_answer_about_older_photos_is_thrown_away()
    {
        var report = await SendAsync();
        Ai.WhileChecking = async _ =>
        {
            Ai.WhileChecking = null;
            await Get<IReportService>().AddPhotoAsync(report.Id, w.Resident.Id, Photos.Add());
        };
        Ai.ReportCheck = Good;
        await Cards.RunAsync((await LastAsync(report.Id)).Id, default);
        Assert.Equal(["stopped", null], (await RowsAsync(report.Id)).Select(r => r.Result));
    }

    [Fact]
    public async Task Many_changes_do_not_keep_the_AI_busy()
    {
        var report = await SendAsync();
        for (var i = 0; i < 9; i++) await Get<IReportService>().EditAsync(report.Id, w.Resident.Id, "Hole by the school gate", $"Words {i}");
        Assert.DoesNotContain(await RowsAsync(report.Id), r => r.FinishedAt is null);
        Assert.Equal(("none", true), ((await Cards.GetAsync(report.Id))!.State, (await Cards.GetAsync(report.Id))!.MayAsk));
        Assert.True((await Cards.AgainAsync(report.Id)).Succeeded);
        Assert.Equal("waiting", (await Cards.GetAsync(report.Id))!.State);
        Assert.Contains("already", (await Cards.AgainAsync(report.Id)).Error);
    }

    [Fact]
    public async Task Without_an_answer_it_asks_again_later_and_then_says_so()
    {
        var report = await SendAsync();
        var row = await RunAsync(report.Id, null);
        Assert.Equal((null, (short)1, Now.AddMinutes(1)), (row.Result, row.Tries, row.NextTryAt));
        Assert.Equal("late", (await Cards.GetAsync(report.Id))!.State);
        row = await RunAsync(report.Id, Good with { Advice = "send the money" });
        Assert.Equal((null, (short)2), (row.Result, row.Tries));
        for (var i = 2; i < ReportCards.MaxTries; i++) row = await RunAsync(report.Id, null);
        Assert.Equal("failed", row.Result);
        Assert.Equal(("failed", true), ((await Cards.GetAsync(report.Id))!.State, (await Cards.GetAsync(report.Id))!.MayAsk));
    }

    [Fact]
    public async Task When_the_ai_did_not_answer_the_reviewer_can_try_now()
    {
        var report = await SendAsync();
        for (var i = 0; i < 3; i++) await RunAsync(report.Id, null);
        Assert.Equal(("late", true), ((await Cards.GetAsync(report.Id))!.State, (await Cards.GetAsync(report.Id))!.MayAsk));

        Assert.True((await Cards.AgainAsync(report.Id)).Succeeded);
        var row = Assert.Single(await RowsAsync(report.Id));                       // the same card, not a second one
        Assert.Equal(((short)0, null), (row.Tries, row.NextTryAt));
        Assert.Equal(("waiting", false), ((await Cards.GetAsync(report.Id))!.State, (await Cards.GetAsync(report.Id))!.MayAsk));
        Assert.Contains("already", (await Cards.AgainAsync(report.Id)).Error);     // pressed twice
    }

    [Fact]
    public async Task Photos_that_are_gone_are_not_waited_for()
    {
        var report = await SendAsync();
        Photos.Files.Clear();
        Assert.Equal("failed", (await RunAsync(report.Id, Good)).Result);
        Assert.Null(Ai.LastReportCheck);
    }

    [Fact]
    public async Task A_decided_report_is_left_alone()
    {
        var report = await SendAsync();
        Assert.True((await Get<IReviewService>().RejectAsync(report.Id, w.Reviewer.Id, "Spam or advertising")).Succeeded);
        Assert.Null(await Get<IAiCardRepository>().NextReportDueAsync(Now, []));
        Assert.Null((await RunAsync(report.Id, Good)).Result);
        Assert.False((await Cards.AgainAsync(report.Id)).Succeeded);
    }

    [Fact]
    public async Task Another_city_sees_no_card_and_cannot_ask()
    {
        var report = await SendAsync();
        await RunAsync(report.Id, Good);
        var far = await AddUserAsync(await AddCityAsync("TB", live: true), Statuses.AppUserRole.Reviewer);
        var theirs = SignedIn(far).GetRequiredService<IReportCardService>();
        Assert.Null(await theirs.GetAsync(report.Id));
        Assert.False((await theirs.AgainAsync(report.Id)).Succeeded);
        Assert.Equal("done", (await SignedIn(w.Reviewer).GetRequiredService<IReportCardService>().GetAsync(report.Id))!.State);
    }

    [Theory]
    [InlineData("different", "good", "medium", "look", false, "Look closer")]
    [InlineData("cannot_tell", "too_dark", "medium", "photo", false, "Ask for another photo")]
    [InlineData("agree", "good", "critical", "accept", false, "Send a crew now")]
    [InlineData("agree", "good", "medium", "accept", true, "Check the kind of work")]
    [InlineData("agree", "good", "medium", "accept", false, "Looks right")]
    public async Task The_advice_in_words(string match, string quality, string priority, string advice, bool otherKind, string says)
    {
        var report = await SendAsync();
        await RunAsync(report.Id, Good with { Match = match, Quality = quality, Priority = priority, Advice = advice, CategoryId = otherKind ? other.Id : w.Category.Id });
        var card = (await Cards.GetAsync(report.Id))!;
        Assert.Equal(says, card.Advice);
        Assert.Equal(advice == "accept", card.CategoryId is not null);   // only a photo that fits can suggest something
        Assert.Equal(otherKind, card.Facts!.Any(f => f.Text == $"Looks more like: {other.Name}"));
    }

    [Fact]
    public async Task Only_a_whole_answer_is_used()
    {
        await SendAsync();
        int[] kinds = [w.Category.Id];
        Assert.NotNull(ReportCards.Read(Good, kinds));
        foreach (var bad in new[] { null, Good with { Shows = " " }, Good with { Match = "yes" }, Good with { Words = null }, Good with { Quality = "bad" }, Good with { Danger = "huge" },
            Good with { CategoryId = other.Id }, Good with { Priority = "urgent" }, Good with { Confidence = 101 }, Good with { Confidence = null }, Good with { Advice = "send_back" } })
            Assert.Null(ReportCards.Read(bad, kinds));
        Assert.Equal(600, ReportCards.Read(Good with { Explanation = new string('x', 900) }, kinds)!.Explanation!.Length);
    }

    [Fact]
    public void Only_the_staff_of_the_review_page_reach_it()
    {
        var roles = typeof(ReviewAssignController).GetCustomAttributes(typeof(AllowRolesAttribute), false).Cast<AllowRolesAttribute>().Single().Roles!;
        Assert.DoesNotContain(Statuses.AppUserRole.Resident, roles);
        Assert.DoesNotContain(Statuses.AppUserRole.TeamMember, roles);
    }
}
