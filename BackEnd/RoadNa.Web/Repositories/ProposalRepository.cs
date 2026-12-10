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
    Task<ProposalVote?> FindVoteAsync(int proposalId, int userId);
    Task<List<int>> ListVoterIdsAsync(int proposalId);
    Task<ProposalDecision?> FindDecisionAsync(int proposalId);
    Task<HashSet<int>> ListDecidedIdsAsync(IEnumerable<int> proposalIds);
    void AddOption(ProposalOption option);
    void AddVote(ProposalVote vote);
    void AddDecision(ProposalDecision decision);
}

public sealed class ProposalRepository(ApplicationDbContext db) : Repository<Proposal>(db), IProposalRepository
{
    public Task<List<ProposalOption>> ListOptionsAsync(int proposalId) =>
        Db.ProposalOptions.Where(o => o.ProposalId == proposalId).OrderBy(o => o.SortOrder).ToListAsync();

    public async Task<Dictionary<int, int>> CountVotesAsync(int proposalId) =>
        await Db.ProposalVotes.Where(v => v.ProposalId == proposalId).GroupBy(v => v.OptionId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);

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
}
