using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The review screen: the queue and teams from the service, the time of the page, and whether the viewer may act (only the reviewer; everyone else looks).</summary>
public sealed record ReviewAssignPage(ReviewBoard Board, DateTime Now, bool CanAct);
