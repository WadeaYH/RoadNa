using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/crews. The city's crews, one crew, and a new one. A supervisor sees the crews they check. The services
// check every rule again; after a change the page draws itself again (js/admin/crews.js).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager, Statuses.AppUserRole.Supervisor)]
public class CrewsController(ICrewBoardService board, ICrewAdminService crews, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    // ?closed=1 the closed crews, ?page= their page.
    public async Task<IActionResult> Index(int closed = 0, int page = 1) =>
        await board.GetListAsync(Me, closed == 1, page) is { } list ? View(new CrewsPage(list)) : NotFound();

    // ?history= the page of the crew's history.
    public async Task<IActionResult> Details(int id, int history = 1) =>
        await board.GetCrewAsync(Me, id, history) is { } sheet ? View(new CrewDetailsPage(sheet, user.Role == Statuses.AppUserRole.Admin)) : NotFound();

    public async Task<IActionResult> New() =>
        await board.GetNewAsync(Me) is { } sheet ? View(new NewCrewPage(sheet, user.Role == Statuses.AppUserRole.Admin)) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Create(string? name, int departmentId, int leaderId, int[]? members, int supervisorId, int? vehicleId)
    {
        var result = await crews.CreateAsync(Me, new NewCrew(name ?? "", departmentId, leaderId, members ?? [], supervisorId, vehicleId));
        return Reply(result, result.Succeeded ? result.Value : null);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, int version, string? name, int leaderId, int supervisorId) =>
        Reply(await crews.EditAsync(Me, id, version, name ?? "", leaderId, supervisorId));

    /// <summary>Gives the crew a vehicle, changes it, or takes it away.</summary>
    [HttpPost]
    public async Task<IActionResult> Vehicle(int id, int version, int? vehicleId) => Reply(await crews.SetVehicleAsync(Me, id, version, vehicleId));

    [HttpPost]
    public async Task<IActionResult> Close(int id, int version) => Reply(await crews.CloseAsync(Me, id, version));

    private IActionResult Reply(Result result, int? id = null)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error, stale = result.Error == CrewAdminService.Stale, id });
    }
}
