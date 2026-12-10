using RoadNa.Web.Services.Community;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The manager's community screen: every proposal, with its results once voting has closed.</summary>
public sealed record CommunityPage(IReadOnlyList<ProposalCard> Proposals, DateTime Now, bool ViewOnly);
