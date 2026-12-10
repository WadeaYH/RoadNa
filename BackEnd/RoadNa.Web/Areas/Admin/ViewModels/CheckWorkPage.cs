using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The check screen: the jobs from the service, the time of the page, and whether the viewer may decide (only the supervisor of the crew).</summary>
public sealed record CheckWorkPage(CheckBoard Board, DateTime Now, bool CanAct);
