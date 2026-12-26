using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Community;

public sealed record ChoiceCard(int Id, string Label, int? Votes);
public sealed record DecisionCard(string Choice, string Message, DateTime DecidedAt);

/// <summary>A proposal as a screen shows it. Votes are filled in only after voting has closed.</summary>
public sealed record ProposalCard(int Id, string Question, string? Details, DateTime ClosesAt, ProposalState State, List<ChoiceCard> Choices,
    int? TotalVotes, int? MyVote, DecisionCard? Decision, DateTime OpenedAt = default, string? PhotoUrl = null);

/// <summary>Reads the community screens (resident and manager): every proposal of the city with its choices, results, decision and my vote.</summary>
public interface IProposalBoardService
{
    /// <summary>Open proposals first, then closed ones waiting for a decision, then decided ones. <paramref name="userId"/> adds that person's vote.</summary>
    Task<List<ProposalCard>> GetBoardAsync(int? userId);
    /// <summary>Every vote still to decide, open ones first, and one page of the decided ones. With a user, also that user's own votes.</summary>
    Task<(List<ProposalCard> Current, Paged<ProposalCard> Decided)> GetPagedAsync(int? userId, int page, int size);
}

public sealed class ProposalBoardService(IProposalService proposals, IProposalRepository repository) : IProposalBoardService
{
    public async Task<List<ProposalCard>> GetBoardAsync(int? userId)
    {
        var cards = new List<ProposalCard>();
        foreach (var state in new[] { ProposalState.Open, ProposalState.Closed, ProposalState.Decided })
            foreach (var proposal in await proposals.ListAsync(state))
                cards.Add(await CardAsync(proposal, state, userId));
        return cards;
    }

    public async Task<(List<ProposalCard> Current, Paged<ProposalCard> Decided)> GetPagedAsync(int? userId, int page, int size)
    {
        var current = new List<ProposalCard>();
        foreach (var proposal in await repository.ListUndecidedAsync())
            current.Add(await CardAsync(proposal, (await proposals.GetStateAsync(proposal.Id))!.Value, userId));
        var past = await repository.PageDecidedAsync(page, size);
        var decided = new List<ProposalCard>();
        foreach (var proposal in past.Items) decided.Add(await CardAsync(proposal, ProposalState.Decided, userId));
        // Open ones first, then those waiting for a decision, as GetBoardAsync gives them.
        return (current.OrderBy(c => c.State).ToList(), past.With<ProposalCard>(decided));
    }

    private async Task<ProposalCard> CardAsync(Data.Entities.Proposal proposal, ProposalState state, int? userId)
    {
        var options = await repository.ListOptionsAsync(proposal.Id);
        var results = state == ProposalState.Open ? null : (await proposals.GetResultsAsync(proposal.Id)).Value;
        var choices = options.Select(o => new ChoiceCard(o.Id, o.Label, results?.Options.FirstOrDefault(r => r.OptionId == o.Id)?.Votes)).ToList();
        var decision = state == ProposalState.Decided ? await proposals.GetDecisionAsync(proposal.Id) : null;
        var mine = userId is int id ? await proposals.GetMyVoteAsync(proposal.Id, id) : null;
        return new ProposalCard(proposal.Id, proposal.Question, proposal.Details, proposal.ClosesAt, state, choices, results?.TotalVotes, mine,
            decision is null ? null : new DecisionCard(decision.Choice, decision.Message, decision.DecidedAt), proposal.CreatedAt, proposal.PhotoUrl);
    }
}
