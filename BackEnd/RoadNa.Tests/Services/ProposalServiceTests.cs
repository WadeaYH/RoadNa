using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Tests.Services;

public class ProposalServiceTests : ServiceTest
{
    private NewProposal Valid(int days = 7) =>
        new("Should we plant trees along Al-Nuzha street?", "Shade, but fewer parking places.", Clock.GetUtcNow().UtcDateTime.AddDays(days), ["Yes, plant them", "No, keep parking", "Only on one side"]);

    private async Task<(World World, int ProposalId)> PublishedAsync()
    {
        var w = await SetUpWorldAsync();
        var result = await Get<IProposalService>().PublishAsync(w.Manager.Id, Valid());
        Assert.True(result.Succeeded, result.Error);
        return (w, result.Value.Id);
    }

    [Fact]
    public async Task Only_a_manager_publishes_and_the_input_is_checked()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IProposalService>();

        Assert.False((await service.PublishAsync(w.Reviewer.Id, Valid())).Succeeded);
        Assert.False((await service.PublishAsync(w.Manager.Id, Valid() with { Options = ["Only one"] })).Succeeded);
        Assert.False((await service.PublishAsync(w.Manager.Id, Valid() with { Options = ["Same", "same"] })).Succeeded);
        Assert.False((await service.PublishAsync(w.Manager.Id, Valid() with { Options = ["a1", "b2", "c3", "d4", "e5"] })).Succeeded);
        Assert.False((await service.PublishAsync(w.Manager.Id, Valid(days: -1))).Succeeded);
        Assert.False((await service.PublishAsync(w.Manager.Id, Valid() with { Question = "Why" })).Succeeded);
        Assert.True((await service.PublishAsync(w.Manager.Id, Valid())).Succeeded);

        await using var db = Fresh();
        var options = await db.ProposalOptions.OrderBy(o => o.SortOrder).Select(o => o.Label).ToListAsync();
        Assert.Equal(["Yes, plant them", "No, keep parking", "Only on one side"], options);
    }

    [Fact]
    public async Task A_resident_votes_once_and_can_change_the_vote_until_the_end()
    {
        var (w, id) = await PublishedAsync();
        var service = Get<IProposalService>();
        var options = await Fresh().ProposalOptions.Where(o => o.ProposalId == id).OrderBy(o => o.SortOrder).ToListAsync();

        Assert.True((await service.VoteAsync(id, w.Resident.Id, options[0].Id)).Succeeded);
        Assert.Equal(options[0].Id, await service.GetMyVoteAsync(id, w.Resident.Id));
        Assert.True((await service.VoteAsync(id, w.Resident.Id, options[1].Id)).Succeeded); // changed, still one vote

        Assert.Equal(1, await Fresh().ProposalVotes.CountAsync(v => v.ProposalId == id));
        Assert.Equal(options[1].Id, await service.GetMyVoteAsync(id, w.Resident.Id));
        Assert.NotNull((await Fresh().ProposalVotes.SingleAsync(v => v.ProposalId == id)).ChangedAt);

        Assert.False((await service.VoteAsync(id, w.Resident.Id, 999_999)).Succeeded);      // not an option of this proposal
        Assert.False((await service.VoteAsync(id, w.Reviewer.Id, options[0].Id)).Succeeded); // staff do not vote
    }

    [Fact]
    public async Task A_resident_of_another_city_cannot_vote()
    {
        var (_, id) = await PublishedAsync();
        var other = await SetUpWorldAsync("TB");
        var option = await Fresh().ProposalOptions.FirstAsync(o => o.ProposalId == id);

        Assert.False((await Get<IProposalService>().VoteAsync(id, other.Resident.Id, option.Id)).Succeeded);
    }

    [Fact]
    public async Task Results_are_hidden_until_voting_closes_and_then_counted()
    {
        var (w, id) = await PublishedAsync();
        var service = Get<IProposalService>();
        var options = await Fresh().ProposalOptions.Where(o => o.ProposalId == id).OrderBy(o => o.SortOrder).ToListAsync();
        var second = await AddUserAsync(w.City);
        var third = await AddUserAsync(w.City);
        await service.VoteAsync(id, w.Resident.Id, options[0].Id);
        await service.VoteAsync(id, second.Id, options[0].Id);
        await service.VoteAsync(id, third.Id, options[2].Id);

        Assert.False((await service.GetResultsAsync(id)).Succeeded);
        Assert.Equal(ProposalState.Open, await service.GetStateAsync(id));

        Clock.Advance(TimeSpan.FromDays(8));
        var results = await service.GetResultsAsync(id);

        Assert.True(results.Succeeded, results.Error);
        Assert.Equal(3, results.Value.TotalVotes);
        Assert.Equal([2, 0, 1], results.Value.Options.Select(o => o.Votes));
        Assert.Equal(ProposalState.Closed, await service.GetStateAsync(id));
        Assert.False((await service.VoteAsync(id, w.Resident.Id, options[1].Id)).Succeeded); // too late
    }

    [Fact]
    public async Task The_manager_decides_once_after_the_close_and_the_voters_are_told()
    {
        var (w, id) = await PublishedAsync();
        var service = Get<IProposalService>();
        var option = await Fresh().ProposalOptions.FirstAsync(o => o.ProposalId == id);
        await service.VoteAsync(id, w.Resident.Id, option.Id);

        Assert.False((await service.DecideAsync(id, w.Manager.Id, Statuses.ProposalDecisionChoice.GoAhead, "We will plant them.")).Succeeded); // still open
        Clock.Advance(TimeSpan.FromDays(8));
        Assert.False((await service.DecideAsync(id, w.Reviewer.Id, Statuses.ProposalDecisionChoice.GoAhead, "We will plant them.")).Succeeded); // not a manager
        Assert.False((await service.DecideAsync(id, w.Manager.Id, "maybe", "We will plant them.")).Succeeded);
        Assert.True((await service.DecideAsync(id, w.Manager.Id, Statuses.ProposalDecisionChoice.GoAhead, "We will plant them next spring.")).Succeeded);
        Assert.False((await service.DecideAsync(id, w.Manager.Id, Statuses.ProposalDecisionChoice.NotNow, "Changed my mind.")).Succeeded);

        Assert.Equal(ProposalState.Decided, await service.GetStateAsync(id));
        Assert.Equal(Statuses.ProposalDecisionChoice.GoAhead, (await service.GetDecisionAsync(id))!.Choice);
        Assert.Contains(await Fresh().Notifications.ToListAsync(), n => n.UserId == w.Resident.Id && n.Kind == NotificationKinds.ProposalDecided);
    }

    [Fact]
    public async Task The_list_splits_proposals_into_open_closed_and_decided()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IProposalService>();
        var open = (await service.PublishAsync(w.Manager.Id, Valid(days: 30))).Value;
        var closed = (await service.PublishAsync(w.Manager.Id, Valid(days: 2))).Value;
        var decided = (await service.PublishAsync(w.Manager.Id, Valid(days: 3))).Value;
        Clock.Advance(TimeSpan.FromDays(4));
        await service.DecideAsync(decided.Id, w.Manager.Id, Statuses.ProposalDecisionChoice.NotNow, "Not this year.");

        Assert.Equal([open.Id], (await service.ListAsync(ProposalState.Open)).Select(p => p.Id));
        Assert.Equal([closed.Id], (await service.ListAsync(ProposalState.Closed)).Select(p => p.Id));
        Assert.Equal([decided.Id], (await service.ListAsync(ProposalState.Decided)).Select(p => p.Id));
    }
}
