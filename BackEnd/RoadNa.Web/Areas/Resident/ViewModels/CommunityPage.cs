using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>
/// The resident's community screen: the city's proposals, my vote on each, and the results once voting has closed.
/// The votes still to decide are all here; the finished ones (decided or cancelled) come a page at a time. <see cref="Show"/> is "", "open" or "closed".
/// </summary>
public sealed record CommunityPage(IReadOnlyList<ProposalCard> Current, Paged<ProposalCard> Finished, string Show, DateTime Now, bool CanVote, AdCard? Ad)
{
    public int Open => Current.Count(p => p.State == ProposalState.Open);
    public int Closed => Current.Count - Open + Finished.Total;
    public IEnumerable<ProposalCard> Waiting => Current.Where(p => Show switch { "open" => p.State == ProposalState.Open, "closed" => p.State != ProposalState.Open, _ => true });
}
