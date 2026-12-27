using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Community;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The manager's community screen: the votes still to decide (<see cref="Proposals"/>) and one page of the finished ones.
/// <see cref="CanEnd"/>: only the city's own manager ends or cancels a vote. The super admin sees it, without the buttons.</summary>
public sealed record CommunityPage(IReadOnlyList<ProposalCard> Proposals, Paged<ProposalCard> Finished, int Cancelled, DateTime Now, bool ViewOnly, bool CanEnd, IReadOnlyDictionary<int, string> ByHand);
