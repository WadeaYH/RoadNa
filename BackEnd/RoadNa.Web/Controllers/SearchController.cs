using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Controllers;

// Address: GET /search?q=. Read only. The search box in the staff and crew top bar (wwwroot/js/search.js).
// Residents and guests are refused here; SearchService decides what each of the other roles may find.
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager,
    Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.TeamMember)]
public class SearchController(ISearchService search) : Controller
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(string? q) => Json(await search.FindAsync(q));
}
