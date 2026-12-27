using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Community;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The manager's community screen: the votes still to decide (<see cref="Proposals"/>) and one page of the decided ones.</summary>
public sealed record CommunityPage(IReadOnlyList<ProposalCard> Proposals, Paged<ProposalCard> Decided, DateTime Now, bool ViewOnly, IReadOnlyDictionary<int, string> ByHand);
