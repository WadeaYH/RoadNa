using RoadNa.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface IProposalRepository : IRepository<Proposal>
{
    /// <summary>The options of a proposal in the order they were written.</summary>
    Task<List<ProposalOption>> ListOptionsAsync(int proposalId);
    /// <summary>Votes per option (an option nobody picked is missing).</summary>
    Task<Dictionary<int, int>> CountVotesAsync(int proposalId);
    /// <summary>How many votes came from people who chose their city by hand, and from how many it is not known, as it was when they voted.</summary>
    Task<(int ByHand, int NotKnown)> CountByHandAsync(int proposalId);
    Task<ProposalVote?> FindVoteAsync(int proposalId, int userId);
    /// <summary>The proposals still to decide (open, or closed and waiting), newest first. A cancelled one is not among them.</summary>
    Task<List<Proposal>> ListUndecidedAsync();
    /// <summary>One page of the finished proposals, newest first: decided ones and cancelled ones.</summary>
    Task<Paged<Proposal>> PageFinishedAsync(int page, int size);
    Task<int> CountCancelledAsync();
    Task<List<int>> ListVoterIdsAsync(int proposalId);
    Task<ProposalDecision?> FindDecisionAsync(int proposalId);
    Task<HashSet<int>> ListDecidedIdsAsync(IEnumerable<int> proposalIds);
    /// <summary>How the vote stopped before its date, with the person who did it, or null.</summary>
    Task<ProposalEnd?> FindEndAsync(int proposalId);
    Task<HashSet<int>> ListCancelledIdsAsync();
    void AddOption(ProposalOption option);
    void AddVote(ProposalVote vote);
    void AddDecision(ProposalDecision decision);
    void AddEnd(ProposalEnd end);
}

public sealed class ProposalRepository(ApplicationDbContext db) : Repository<Proposal>(db), IProposalRepository
{
    public Task<List<ProposalOption>> ListOptionsAsync(int proposalId) =>
        Db.ProposalOptions.Where(o => o.ProposalId == proposalId).OrderBy(o => o.SortOrder).ToListAsync();

    public async Task<Dictionary<int, int>> CountVotesAsync(int proposalId) =>
        await Db.ProposalVotes.Where(v => v.ProposalId == proposalId).GroupBy(v => v.OptionId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);

    public async Task<(int ByHand, int NotKnown)> CountByHandAsync(int proposalId)
    {
        var votes = Db.ProposalVotes.Where(v => v.ProposalId == proposalId);
        return (await votes.CountAsync(v => v.CityFoundBy == Statuses.CityFoundBy.Hand), await votes.CountAsync(v => v.CityFoundBy == null));
    }

    public Task<List<Proposal>> ListUndecidedAsync() =>
        Set.Where(p => !Db.ProposalDecisions.Any(d => d.ProposalId == p.Id) && !Cancelled.Any(e => e.ProposalId == p.Id)).OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).ToListAsync();

    public Task<Paged<Proposal>> PageFinishedAsync(int page, int size) =>
        Set.Where(p => Db.ProposalDecisions.Any(d => d.ProposalId == p.Id) || Cancelled.Any(e => e.ProposalId == p.Id)).OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).ToPagedAsync(page, size);

    private IQueryable<ProposalEnd> Cancelled => Db.ProposalEnds.Where(e => e.Kind == Statuses.ProposalEndKind.Cancelled);

    public Task<int> CountCancelledAsync() => Set.CountAsync(p => Cancelled.Any(e => e.ProposalId == p.Id));

    public Task<ProposalEnd?> FindEndAsync(int proposalId) => Db.ProposalEnds.Include(e => e.EndedBy).FirstOrDefaultAsync(e => e.ProposalId == proposalId);

    public async Task<HashSet<int>> ListCancelledIdsAsync() => (await Cancelled.Select(e => e.ProposalId).ToListAsync()).ToHashSet();

    public Task<ProposalVote?> FindVoteAsync(int proposalId, int userId) =>
        Db.ProposalVotes.FirstOrDefaultAsync(v => v.ProposalId == proposalId && v.UserId == userId);

    public Task<List<int>> ListVoterIdsAsync(int proposalId) =>
        Db.ProposalVotes.Where(v => v.ProposalId == proposalId).Select(v => v.UserId).ToListAsync();

    public Task<ProposalDecision?> FindDecisionAsync(int proposalId) =>
        Db.ProposalDecisions.FirstOrDefaultAsync(d => d.ProposalId == proposalId);

    public async Task<HashSet<int>> ListDecidedIdsAsync(IEnumerable<int> proposalIds)
    {
        var ids = proposalIds.ToList();
        return (await Db.ProposalDecisions.Where(d => ids.Contains(d.ProposalId)).Select(d => d.ProposalId).ToListAsync()).ToHashSet();
    }

    public void AddOption(ProposalOption option) => Db.ProposalOptions.Add(option);
    public void AddVote(ProposalVote vote) => Db.ProposalVotes.Add(vote);
    public void AddDecision(ProposalDecision decision) => Db.ProposalDecisions.Add(decision);
    public void AddEnd(ProposalEnd end) => Db.ProposalEnds.Add(end);
}
