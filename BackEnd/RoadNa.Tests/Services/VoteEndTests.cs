using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Briefings;
using RoadNa.Web.Services.Briefings.Sections;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.ForYou;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Tests.Services;

/// <summary>Ending a vote early and cancelling it: who may, when, what stays saved, and that every place that shows votes knows "cancelled".</summary>
public class VoteEndTests : ServiceTest
{
    private const string Early = Statuses.ProposalEndKind.Early, Cancel = Statuses.ProposalEndKind.Cancelled;
    private const string Reason = "The street is closed for the whole spring.";

    private async Task<(World World, int Id, int[] Options)> OpenVoteAsync(string city = "TA", int voters = 2)
    {
        var w = await SetUpWorldAsync(city);
        var id = await PublishAsync(w);
        var options = await Fresh().ProposalOptions.Where(o => o.ProposalId == id).OrderBy(o => o.SortOrder).Select(o => o.Id).ToArrayAsync();
        if (voters > 0) Assert.True((await Votes.VoteAsync(id, w.Resident.Id, options[0])).Succeeded);
        for (var i = 1; i < voters; i++) Assert.True((await Votes.VoteAsync(id, (await AddUserAsync(w.City)).Id, options[1])).Succeeded);
        return (w, id, options);
    }

    private async Task<int> PublishAsync(World w) =>
        (await Votes.PublishAsync(w.Manager.Id, new NewProposal("Should we plant trees along Al-Nuzha street?", null, Now.AddDays(7), ["Yes, plant them", "No, keep parking"]))).Value.Id;

    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    private IProposalService Votes => Get<IProposalService>();
    private async Task<ProposalCard> CardAsync(int id, int? userId = null) => (await Get<IProposalBoardService>().GetBoardAsync(userId)).Single(c => c.Id == id);

    // ---------- When ----------
    [Fact]
    public async Task Only_an_open_vote_can_be_cancelled()
    {
        var (w, open, _) = await OpenVoteAsync();
        var early = await PublishAsync(w);
        Assert.True((await Votes.EndAsync(early, w.Manager.Id, Early, Reason)).Succeeded);
        Assert.True((await Votes.EndAsync(open, w.Manager.Id, Cancel, Reason)).Succeeded);

        Assert.Equal("Voting has closed. Answer with a decision instead.", (await Votes.EndAsync(early, w.Manager.Id, Cancel, Reason)).Error);
        Assert.Equal("This vote is already cancelled.", (await Votes.EndAsync(open, w.Manager.Id, Early, Reason)).Error);

        var closed = await PublishAsync(w);
        var decided = await PublishAsync(w);
        Clock.Advance(TimeSpan.FromDays(8));
        Assert.True((await Votes.DecideAsync(decided, w.Manager.Id, Statuses.ProposalDecisionChoice.NotNow, "Not this year.")).Succeeded);
        foreach (var kind in Statuses.ProposalEndKind.All)
        {
            Assert.Equal("Voting has closed. Answer with a decision instead.", (await Votes.EndAsync(closed, w.Manager.Id, kind, Reason)).Error);
            Assert.Equal("This vote already has a decision.", (await Votes.EndAsync(decided, w.Manager.Id, kind, Reason)).Error);
        }
        Assert.Equal(2, await Fresh().ProposalEnds.CountAsync(e => e.Proposal.MunicipalityId == w.City.Id));
    }

    [Fact]
    public async Task A_reason_and_a_known_kind_are_needed()
    {
        var (w, id, _) = await OpenVoteAsync();
        Assert.False((await Votes.EndAsync(id, w.Manager.Id, Cancel, "  no  ")).Succeeded);
        Assert.False((await Votes.EndAsync(id, w.Manager.Id, Cancel, new string('a', 601))).Succeeded);
        Assert.False((await Votes.EndAsync(id, w.Manager.Id, "delete", Reason)).Succeeded);
        Assert.Equal(ProposalState.Open, await Votes.GetStateAsync(id));
        Assert.True((await Votes.EndAsync(id, w.Manager.Id, Cancel, new string('a', 600))).Succeeded);
    }

    // ---------- Who ----------
    [Fact]
    public async Task Only_an_active_manager_of_this_city_ends_or_cancels_a_vote()
    {
        var (w, id, _) = await OpenVoteAsync();
        var other = await SetUpWorldAsync("TB");
        var admin = await AddUserAsync(w.City, Statuses.AppUserRole.Admin);
        var second = await AddUserAsync(w.City, Statuses.AppUserRole.Manager);
        var gone = await AddUserAsync(w.City, Statuses.AppUserRole.Manager);
        await ChangeAsync(db => db.Users.Single(u => u.Id == gone.Id).IsActive = false);

        foreach (var person in new[] { other.Manager, admin, w.Reviewer, w.Supervisor, w.Resident, w.Leader, gone })
            foreach (var kind in Statuses.ProposalEndKind.All)
                Assert.Equal("Only the manager of this city can end or cancel a vote.", (await Votes.EndAsync(id, person.Id, kind, Reason)).Error);
        // Signed in: the super admin works in this city and is still refused, and the other manager does not even find the vote.
        Assert.False((await SignedInTo(admin, w.City.Id).GetRequiredService<IProposalService>().EndAsync(id, admin.Id, Cancel, Reason)).Succeeded);
        Assert.Equal("Proposal not found.", (await SignedIn(other.Manager).GetRequiredService<IProposalService>().EndAsync(id, other.Manager.Id, Cancel, Reason)).Error);
        Assert.Equal(ProposalState.Open, await Votes.GetStateAsync(id));

        Assert.True((await Votes.EndAsync(id, second.Id, Cancel, Reason)).Succeeded);   // another manager published it
        Assert.Equal(second.Id, (await Fresh().ProposalEnds.SingleAsync(e => e.ProposalId == id)).EndedById);
    }

    // ---------- Ended early ----------
    [Fact]
    public async Task Ended_early_the_results_count_and_the_city_decides()
    {
        var (w, id, options) = await OpenVoteAsync(voters: 3);
        var first = (await Fresh().Proposals.SingleAsync(p => p.Id == id)).ClosesAt;
        Clock.Advance(TimeSpan.FromDays(2));
        Assert.True((await Votes.EndAsync(id, w.Manager.Id, Early, Reason)).Succeeded);

        var end = await Fresh().ProposalEnds.SingleAsync(e => e.ProposalId == id);
        Assert.Equal((Early, Reason, w.Manager.Id, Now, first), (end.Kind, end.Reason, end.EndedById, end.EndedAt, end.FirstClosesAt));
        Assert.Equal(Now, (await Fresh().Proposals.SingleAsync(p => p.Id == id)).ClosesAt);
        Assert.Equal("Voting has closed.", (await Votes.VoteAsync(id, (await AddUserAsync(w.City)).Id, options[0])).Error);

        var card = await CardAsync(id);
        Assert.Equal(ProposalState.Closed, card.State);
        Assert.Equal([1, 2], card.Choices.Select(c => c.Votes));
        Assert.Equal((false, Reason), (card.End!.Cancelled, card.End.Reason));
        Assert.True((await Votes.DecideAsync(id, w.Manager.Id, Statuses.ProposalDecisionChoice.GoAhead, "We will plant them.")).Succeeded);
        Assert.Equal(Reason, (await CardAsync(id)).End!.Reason);   // still there beside the decision
    }

    // ---------- Cancelled, place by place ----------
    [Fact]
    public async Task Cancelled_nobody_votes_or_decides_and_no_count_is_sent()
    {
        var (w, id, options) = await OpenVoteAsync();
        Assert.True((await Votes.EndAsync(id, w.Manager.Id, Cancel, Reason)).Succeeded);

        async Task CheckAsync()
        {
            Assert.Equal("This vote was cancelled.", (await Votes.VoteAsync(id, (await AddUserAsync(w.City)).Id, options[0])).Error);
            Assert.Equal("This vote was cancelled, so there is nothing to decide.", (await Votes.DecideAsync(id, w.Manager.Id, Statuses.ProposalDecisionChoice.GoAhead, "We will plant them.")).Error);
            Assert.Equal("This vote was cancelled, so it has no result.", (await Votes.GetResultsAsync(id)).Error);
            Assert.False((await Votes.SetPictureAsync(id, w.Manager.Id, "/uploads/x.jpg")).Succeeded);
            var card = await CardAsync(id, w.Resident.Id);
            Assert.Equal(ProposalState.Cancelled, card.State);
            Assert.Null(card.TotalVotes);
            Assert.All(card.Choices, c => Assert.Null(c.Votes));
            Assert.Equal(["Yes, plant them", "No, keep parking"], card.Choices.Select(c => c.Label));
            Assert.Empty(await Get<IProposalBoardService>().ListByHandAsync([card]));
        }
        await CheckAsync();
        Clock.Advance(TimeSpan.FromDays(8));   // also after the first closing date
        await CheckAsync();
        Assert.Equal(2, await Fresh().ProposalVotes.CountAsync(v => v.ProposalId == id));   // the votes stay saved
        Assert.Equal([id], (await Votes.ListAsync(ProposalState.Cancelled)).Select(p => p.Id));
        Assert.Empty(await Votes.ListAsync(ProposalState.Closed));
    }

    [Fact]
    public async Task Residents_read_the_reason_and_only_the_manager_page_says_who_did_it()
    {
        var (w, id, _) = await OpenVoteAsync();
        var early = await PublishAsync(w);
        await Votes.EndAsync(id, w.Manager.Id, Cancel, Reason);
        await Votes.EndAsync(early, w.Manager.Id, Early, Reason);
        var board = Get<IProposalBoardService>();

        var (current, finished) = await board.GetPagedAsync(w.Resident.Id, 1, 10);
        var card = Assert.Single(finished.Items);
        Assert.Equal((id, true, Reason, null), (card.Id, card.End!.Cancelled, card.End.Reason, card.End.By));
        Assert.Null(Assert.Single(current).End!.By);
        Assert.All(await board.GetBoardAsync(null), c => Assert.Null(c.End!.By));   // the City view
        Assert.Equal(1, await board.CountCancelledAsync());

        var (staffCurrent, staffFinished) = await board.GetPagedAsync(null, 1, 10, staff: true);
        Assert.Equal(w.Manager.FullName, Assert.Single(staffFinished.Items).End!.By);
        Assert.Equal(w.Manager.FullName, Assert.Single(staffCurrent).End!.By);
    }

    [Fact]
    public async Task The_home_page_shows_no_cancelled_vote()
    {
        var (w, id, _) = await OpenVoteAsync();
        Assert.Equal(id, (await Get<IPublicPageService>().GetLandingAsync(w.City.Id)).Proposal!.Id);
        await Votes.EndAsync(id, w.Manager.Id, Cancel, Reason);
        Assert.Null((await Get<IPublicPageService>().GetLandingAsync(w.City.Id)).Proposal);

        var next = await PublishAsync(w);   // and the next question takes its place
        Assert.Equal(next, (await Get<IPublicPageService>().GetLandingAsync(w.City.Id)).Proposal!.Id);
    }

    [Fact]
    public async Task For_you_and_the_briefing_never_wait_for_a_cancelled_vote()
    {
        var (w, id, _) = await OpenVoteAsync();
        await Votes.EndAsync(id, w.Manager.Id, Cancel, Reason);
        var source = new CommunitySource(Get<IProposalBoardService>());
        Assert.Empty((await source.ReadAsync(w.City.Id, Now)).Facts);   // only a cancelled vote: the same as no vote

        Clock.Advance(TimeSpan.FromDays(8));
        var tile = (await SignedIn(w.Manager).GetRequiredService<IForYouService>().GetAsync())!.Tiles.Single(t => t.Key == "votes");
        Assert.Contains("Every closed vote has its decision.", tile.ToString());

        var open = await PublishAsync(w);
        var figures = await source.ReadAsync(w.City.Id, Now);
        Assert.Empty(figures.Steps!);
        Assert.Contains(figures.Facts, f => f.Text.StartsWith("1 vote is open"));
        Assert.DoesNotContain(figures.Facts, f => f.Text.Contains("cancel", StringComparison.OrdinalIgnoreCase));
        Assert.NotEqual(id, open);
    }

    [Fact]
    public async Task The_view_in_the_database_knows_cancelled()
    {
        var (w, id, _) = await OpenVoteAsync();
        await using var db = Fresh();
        async Task<string> StatusAsync() => (await db.Database.SqlQuery<string>($"SELECT status AS Value FROM vw_proposal_status WHERE proposal_id = {id}").ToListAsync()).Single();
        Assert.Equal("open", await StatusAsync());
        await Votes.EndAsync(id, w.Manager.Id, Cancel, Reason);
        Assert.Equal("cancelled", await StatusAsync());
    }

    // ---------- The messages ----------
    [Theory]
    [InlineData(Early, NotificationKinds.VoteEndedEarly, "A vote ended early")]
    [InlineData(Cancel, NotificationKinds.VoteCancelled, "A vote was cancelled")]
    public async Task Everybody_who_voted_gets_one_message_with_the_reason_and_no_count(string kind, string note, string title)
    {
        var (w, id, _) = await OpenVoteAsync(voters: 3);
        await Votes.EndAsync(id, w.Manager.Id, kind, Reason);

        var sent = await Fresh().Notifications.Where(n => n.Kind == note).ToListAsync();
        Assert.Equal(3, sent.Count);
        Assert.Equal(3, sent.Select(n => n.UserId).Distinct().Count());
        Assert.All(sent, n =>
        {
            Assert.Contains(Reason, n.Body);
            Assert.DoesNotContain(w.Manager.FullName, n.Body);
            Assert.DoesNotMatch(@"\d", n.Body);   // no number at all, so no count
        });
        var row = NoteRow.From(sent[0]);
        Assert.Equal((title, "/resident/community", "i-report-vote"), (row.Title, row.Link, row.Icon));
    }

    [Fact]
    public async Task A_long_reason_is_cut_after_a_whole_word_and_says_where_the_rest_is()
    {
        var (w, id, _) = await OpenVoteAsync(voters: 1);
        var reason = string.Join(' ', Enumerable.Repeat("because", 70));
        Assert.True((await Votes.EndAsync(id, w.Manager.Id, Cancel, reason)).Succeeded);
        var body = (await Fresh().Notifications.SingleAsync(n => n.Kind == NotificationKinds.VoteCancelled)).Body;
        Assert.True(body.Length <= 300);
        Assert.EndsWith("because... Read all of it on the votes page.", body);
        Assert.Equal(reason, (await CardAsync(id)).End!.Reason);
    }
}
