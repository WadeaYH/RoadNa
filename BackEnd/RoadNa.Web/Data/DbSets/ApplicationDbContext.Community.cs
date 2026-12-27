using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data;

// Community votes ("community" group in the database design).
public partial class ApplicationDbContext
{
    public DbSet<Proposal> Proposals => Set<Proposal>();
    public DbSet<ProposalOption> ProposalOptions => Set<ProposalOption>();
    public DbSet<ProposalVote> ProposalVotes => Set<ProposalVote>();
    public DbSet<ProposalDecision> ProposalDecisions => Set<ProposalDecision>();
    public DbSet<ProposalEnd> ProposalEnds => Set<ProposalEnd>();
}
