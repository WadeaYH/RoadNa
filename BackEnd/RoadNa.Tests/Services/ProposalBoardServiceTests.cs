using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Services.Community;

namespace RoadNa.Tests.Services;

public class ProposalBoardServiceTests : ServiceTest
{
    private NewProposal Valid() =>
        new("Should we plant trees along Al-Nuzha street?", "Shade, but fewer parking places.", Clock.GetUtcNow().UtcDateTime.AddDays(7), ["Yes, plant them", "No, keep parking"]);

    [Fact]
    public async Task An_open_proposal_hides_the_counts_and_shows_my_vote()
    {
        var w = await SetUpWorldAsync();
        var id = (await Get<IProposalService>().PublishAsync(w.Manager.Id, Valid())).Value.Id;
        var option = (await Fresh().ProposalOptions.ToListAsync()).First(o => o.ProposalId == id);
        await Get<IProposalService>().VoteAsync(id, w.Resident.Id, option.Id);

        var card = Assert.Single(await Get<IProposalBoardService>().GetBoardAsync(w.Resident.Id), p => p.Id == id);

        Assert.Equal(ProposalState.Open, card.State);
        Assert.Equal(option.Id, card.MyVote);
        Assert.Equal(2, card.Choices.Count);
        Assert.All(card.Choices, c => Assert.Null(c.Votes));
        Assert.Null(card.TotalVotes);
    }

    [Fact]
    public async Task A_closed_proposal_shows_the_counts_and_a_decided_one_shows_the_decision()
    {
        var w = await SetUpWorldAsync();
        var id = (await Get<IProposalService>().PublishAsync(w.Manager.Id, Valid())).Value.Id;
        var option = (await Fresh().ProposalOptions.ToListAsync()).First(o => o.ProposalId == id);
        await Get<IProposalService>().VoteAsync(id, w.Resident.Id, option.Id);
        Clock.Advance(TimeSpan.FromDays(8));

        var closed = Assert.Single(await Get<IProposalBoardService>().GetBoardAsync(null), p => p.Id == id);
        Assert.Equal(ProposalState.Closed, closed.State);
        Assert.Equal(1, closed.TotalVotes);
        Assert.Equal(1, closed.Choices.First(c => c.Id == option.Id).Votes);
        Assert.Null(closed.MyVote);   // nobody is asking as a voter

        await Get<IProposalService>().DecideAsync(id, w.Manager.Id, "go_ahead", "We will plant them in spring.");
        var decided = Assert.Single(await Get<IProposalBoardService>().GetBoardAsync(null), p => p.Id == id);
        Assert.Equal(ProposalState.Decided, decided.State);
        Assert.Equal("go_ahead", decided.Decision!.Choice);
    }
}
