using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>The resident's community screen: the city's proposals, my vote on each, and the results once voting has closed.</summary>
public sealed record CommunityPage(IReadOnlyList<ProposalCard> Proposals, DateTime Now, bool CanVote, AdCard? Ad)
{
    public int Open => Proposals.Count(p => p.State == ProposalState.Open);
    public int Closed => Proposals.Count - Open;
}
