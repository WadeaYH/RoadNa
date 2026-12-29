using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

/// <summary>The city asks one volunteer for one report: who may ask, one question at a time, yes and no, and what the crew and the volunteer see.</summary>
public class VolunteerAskTests : ServiceTest
{
    // The clock of the tests stands on Monday 10 March 2098, 11:00 in Jordan.
    private static readonly DateOnly Today = new(2098, 3, 10);

    private IVolunteerAskService Asks => Get<IVolunteerAskService>();

    private async Task SignAsync(World w, int userId)
    {
        if (await Get<IVolunteerPolicyService>().GetCurrentAsync(w.City.Id) is null) await Get<IVolunteerPolicyService>().PublishAsync(w.Manager.Id, "Volunteers work unpaid, wear the vest and follow the crew leader.", null);
        Assert.True((await Get<IVolunteerPolicyService>().SignAsync(userId, "Lina Obeidat", null)).Succeeded);
    }

    private static AskInput Input(int? reportId, DateOnly? day = null, int from = 16 * 60, int to = 19 * 60) => new(reportId, "Hold the signs while the crew paints", day ?? Today.AddDays(2), from, to);

    private async Task<(World World, int ReportId)> ReadyAsync(string code = "TA")
    {
        var w = await SetUpWorldAsync(code);
        await SignAsync(w, w.Resident.Id);
        return (w, (await AssignedJobAsync(w)).ReportId);
    }

    private async Task<int> AskedAsync(World w, int reportId)
    {
        var asked = await Asks.AskAsync(w.Manager.Id, w.Resident.Id, Input(reportId));
        Assert.True(asked.Succeeded, asked.Error);
        return asked.Value.Id;
    }

    private Task<VolunteerOffer> SavedAsync(int id) => Fresh().VolunteerOffers.SingleAsync(o => o.Id == id);

    [Fact]
    public async Task A_yes_shows_the_name_the_help_and_the_time_to_the_crew()
    {
        var (w, report) = await ReadyAsync();
        var id = await AskedAsync(w, report);

        Assert.Empty((await Get<IReportHelpService>().ListAsync(report))!);   // the crew sees nothing before the answer
        Assert.Equal("waiting", Assert.Single((await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id)).Offers).Ask);
        var board = (await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!;
        Assert.Empty(board.Offers);                                           // it is the city's question, not their offer
        Assert.Equal(("waiting", "Hold the signs while the crew paints"), (Assert.Single(board.Asks).State, board.Asks[0].What));

        Assert.True((await Asks.AnswerAsync(id, w.Resident.Id, true)).Succeeded);

        var helper = Assert.Single((await Get<IReportHelpService>().ListAsync(report))!);
        Assert.Equal((w.Resident.FullName, "Hold the signs while the crew paints"), (helper.Name, helper.What));
        Assert.Equal("On Wednesday 12 March, about 4:00 pm to 7:00 pm", helper.When);
        Assert.Equal("yes", (await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!.Asks[0].State);
        Assert.Contains(await Fresh().Notifications.ToListAsync(), n => n.UserId == w.Manager.Id && n.Kind == NotificationKinds.VolunteerAnswered && n.Body.Contains("said yes"));

        // The hours are written down as for every other offer.
        Assert.True((await Get<IVolunteerOfferService>().RecordReceivedAsync(id, w.Manager.Id, 3m, null)).Succeeded);
        Assert.Equal(1, await Get<IReportHelpService>().CountHelpedAsync(report));
    }

    [Fact]
    public async Task After_a_no_the_crew_sees_nothing_and_they_are_not_asked_again()
    {
        var (w, report) = await ReadyAsync();
        var id = await AskedAsync(w, report);
        Assert.True((await Asks.AnswerAsync(id, w.Resident.Id, false)).Succeeded);

        Assert.Empty((await Get<IReportHelpService>().ListAsync(report))!);
        var row = Assert.Single((await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id)).Answered.Items);
        Assert.Equal("no", row.Ask);                     // never "You said: ..." of the city
        Assert.Contains("said no", (await Asks.AskAsync(w.Manager.Id, w.Resident.Id, Input(report))).Error);
        Assert.False((await Asks.AnswerAsync(id, w.Resident.Id, true)).Succeeded);
    }

    [Fact]
    public async Task Only_the_manager_of_the_city_asks_and_only_people_who_can_come()
    {
        var (w, report) = await ReadyAsync();
        var other = await SetUpWorldAsync("TB");
        var unsigned = await AddUserAsync(w.City);
        foreach (var person in new[] { w.Reviewer, w.Supervisor, w.Leader, w.Resident, other.Manager })
            Assert.False((await Asks.AskAsync(person.Id, w.Resident.Id, Input(report))).Succeeded);
        Assert.False((await Asks.AskAsync(w.Manager.Id, unsigned.Id, Input(report))).Succeeded);

        // A volunteer of another city who chose this city can be invited, but not asked.
        await ChangeAsync(db => { foreach (var city in db.Municipalities.Where(m => m.Id == w.City.Id || m.Id == other.City.Id)) city.Status = Statuses.MunicipalityStatus.Live; });
        await SignAsync(other, other.Resident.Id);
        Assert.True((await Get<IVolunteerProfileService>().SaveAsync(other.Resident.Id, new ProfileInput(true, false, null, [FreeTimesTests.EveryFriday], [w.City.Id]))).Succeeded);
        Assert.Contains("your own city", (await Asks.AskAsync(w.Manager.Id, other.Resident.Id, Input(report))).Error);

        // Somebody who only lends things is not asked for work.
        Assert.True((await Get<IVolunteerProfileService>().SaveAsync(w.Resident.Id, new ProfileInput(false, true, null, [], [w.City.Id]))).Succeeded);
        Assert.Contains("only lends", (await Asks.AskAsync(w.Manager.Id, w.Resident.Id, Input(report))).Error);
        Assert.Empty(await Fresh().VolunteerOffers.ToListAsync());

        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        Assert.True((await Get<IVolunteerProfileService>().SaveAsync(w.Resident.Id, new ProfileInput(true, true, null, [], [w.City.Id]))).Succeeded);
        Assert.True((await SignedInTo(admin, w.City.Id).GetRequiredService<IVolunteerAskService>().AskAsync(admin.Id, w.Resident.Id, Input(report))).Succeeded);
    }

    [Fact]
    public async Task Everything_must_be_said_and_the_time_must_still_come()
    {
        var (w, report) = await ReadyAsync();
        foreach (var wrong in new[]
        {
            Input(null), Input(999_999), Input(report) with { What = "Help" }, Input(report) with { What = new string('a', 401) }, Input(report) with { Day = null },
            Input(report) with { ToMinute = null }, Input(report, from: 600, to: 600), Input(report, from: 605), Input(report, Today.AddDays(-1)), Input(report, Today.AddDays(400)),
            Input(report, Today, 9 * 60, 12 * 60),      // it started at 9, and it is 11 now
        }) Assert.False((await Asks.AskAsync(w.Manager.Id, w.Resident.Id, wrong)).Succeeded);
        Assert.True((await Asks.AskAsync(w.Manager.Id, w.Resident.Id, Input(report, Today, 12 * 60, 13 * 60))).Succeeded);
    }

    [Fact]
    public async Task One_question_for_each_person_and_report()
    {
        var (w, report) = await ReadyAsync();
        var second = (await AssignedJobAsync(w, 32.57m, "Broken curb near the school")).ReportId;
        await AskedAsync(w, report);
        Assert.Contains("already asked", (await Asks.AskAsync(w.Manager.Id, w.Resident.Id, Input(report))).Error);
        Assert.True((await Asks.AskAsync(w.Manager.Id, w.Resident.Id, Input(second))).Succeeded);   // another report is another question

        var helping = await SignAndAcceptAsync(w, report);
        Assert.Contains("already help", (await Asks.AskAsync(w.Manager.Id, helping, Input(report))).Error);
    }

    private async Task<int> SignAndAcceptAsync(World w, int report)
    {
        var person = await AddUserAsync(w.City);
        await SignAsync(w, person.Id);
        var offer = (await Get<IVolunteerOfferService>().OfferAsync(person.Id, Statuses.VolunteerOfferKind.Work, "I can paint benches.", [FreeTimesTests.EveryFriday])).Value;
        Assert.True((await Get<IVolunteerOfferService>().AcceptAsync(offer.Id, w.Manager.Id, null, report)).Succeeded);
        return person.Id;
    }

    [Fact]
    public async Task A_question_closes_when_the_report_is_finished_or_the_time_is_over()
    {
        var (w, report) = await ReadyAsync();
        var id = await AskedAsync(w, report);
        await ChangeAsync(db => db.Reports.Single(r => r.Id == report).Stage = Statuses.ReportStage.Closed);
        Assert.False((await Asks.AnswerAsync(id, w.Resident.Id, true)).Succeeded);
        Assert.False((await Asks.TakeBackAsync(id, w.Manager.Id)).Succeeded);
        Assert.Equal("late", (await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!.Asks[0].State);
        var board = await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id);
        Assert.Empty(board.Offers);
        Assert.Equal("late", Assert.Single(board.Answered.Items).Ask);

        await ChangeAsync(db => db.Reports.Single(r => r.Id == report).Stage = Statuses.ReportStage.Assigned);
        Clock.Advance(TimeSpan.FromDays(2) + TimeSpan.FromHours(7.9));                 // 18:54 on the day itself: still possible
        Assert.Equal("waiting", (await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!.Asks[0].State);
        Clock.Advance(TimeSpan.FromMinutes(7));                                        // 19:01: over
        Assert.False((await Asks.AnswerAsync(id, w.Resident.Id, true)).Succeeded);
        Assert.True((await Asks.AskAsync(w.Manager.Id, w.Resident.Id, Input(report, Today.AddDays(5)))).Succeeded);   // no answer is not a no
    }

    [Fact]
    public async Task The_manager_takes_a_question_back_only_before_the_answer()
    {
        var (w, report) = await ReadyAsync();
        var other = await SetUpWorldAsync("TB");
        var id = await AskedAsync(w, report);
        foreach (var person in new[] { w.Reviewer, other.Manager, w.Resident }) Assert.False((await Asks.TakeBackAsync(id, person.Id)).Succeeded);
        Assert.True((await Asks.TakeBackAsync(id, w.Manager.Id)).Succeeded);
        Assert.False((await Asks.AnswerAsync(id, w.Resident.Id, true)).Succeeded);
        Assert.Equal(Statuses.VolunteerOfferStatus.Withdrawn, (await SavedAsync(id)).Status);
        Assert.Empty((await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!.Asks);

        var again = await AskedAsync(w, report);
        Assert.True((await Asks.AnswerAsync(again, w.Resident.Id, true)).Succeeded);
        Assert.False((await Asks.TakeBackAsync(again, w.Manager.Id)).Succeeded);
    }

    [Fact]
    public async Task Only_the_person_who_was_asked_answers_and_a_yes_needs_the_rules()
    {
        var (w, report) = await ReadyAsync();
        var id = await AskedAsync(w, report);
        var neighbour = await AddUserAsync(w.City);
        await SignAsync(w, neighbour.Id);
        Assert.False((await Asks.AnswerAsync(id, neighbour.Id, true)).Succeeded);
        Assert.False((await Asks.AnswerAsync(id, w.Manager.Id, true)).Succeeded);

        await Get<IVolunteerPolicyService>().PublishAsync(w.Manager.Id, "New rules for everybody who works at night.", "Night work");
        Assert.False((await Asks.AnswerAsync(id, w.Resident.Id, true)).Succeeded);
        Assert.True((await Asks.AnswerAsync(id, w.Resident.Id, false)).Succeeded);   // a no needs no signature

        // An offer of their own is not a question: this address cannot answer it for the city.
        var own = (await Get<IVolunteerOfferService>().OfferAsync(neighbour.Id, Statuses.VolunteerOfferKind.Work, "I can paint benches.", [FreeTimesTests.EveryFriday])) is { Succeeded: true } made ? made.Value.Id : 0;
        if (own > 0) Assert.False((await Asks.AnswerAsync(own, neighbour.Id, true)).Succeeded);
    }

    [Fact]
    public async Task The_volunteer_never_reads_who_reported_it_or_a_crew_name()
    {
        var (w, report) = await ReadyAsync();
        var volunteer = await AddUserAsync(w.City);
        await SignAsync(w, volunteer.Id);
        await ChangeAsync(db => { db.Users.Single(u => u.Id == w.Resident.Id).FullName = "Reporter Secret"; db.Teams.Single(t => t.Id == w.Team.Id).Name = "Crew Secret"; });
        Assert.True((await Asks.AskAsync(w.Manager.Id, volunteer.Id, Input(report))).Succeeded);

        var note = await Fresh().Notifications.SingleAsync(n => n.UserId == volunteer.Id && n.Kind == NotificationKinds.VolunteerAsked);
        Assert.Null(note.ReportId);
        Assert.Equal("/resident/volunteer", NoteRow.From(note).Link);
        var page = RoadNa.Web.Infrastructure.Ui.Json(new VolunteerPage((await Get<IVolunteerBoardService>().GetResidentBoardAsync(volunteer.Id))!).Data).ToString()!;
        Assert.Contains("Hold the signs", page);
        Assert.DoesNotContain("Secret", page + note.Body);
    }
}
