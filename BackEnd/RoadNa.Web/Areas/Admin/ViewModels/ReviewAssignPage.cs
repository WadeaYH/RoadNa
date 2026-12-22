using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>
/// The review screen: the queue and crews from the service, the time of the page, and whether the viewer may act (only the reviewer; everyone else looks).
/// <paramref name="FixHours"/> is the city's promise per priority, shown under each choice.
/// </summary>
public sealed record ReviewAssignPage(ReviewBoard Board, IReadOnlyDictionary<string, short> FixHours, DateTime Now, bool CanAct);
