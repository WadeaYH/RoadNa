using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Fleet;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/vehicles. The city's vehicles, one vehicle, and a new one. A supervisor only looks at their department's.
// Which crew has a vehicle is changed by /admin/crews/vehicle. After a change the page draws itself again (js/admin/vehicles.js).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager, Statuses.AppUserRole.Supervisor)]
public class VehiclesController(IVehicleBoardService board, IVehicleAdminService vehicles, ICurrentUser user) : CrewReplyController(user)
{
    // ?q= words, ?state=working or out.
    public async Task<IActionResult> Index(string? q, string? state, int page = 1)
    {
        var words = PagedQuery.Words(q);
        bool? works = state switch { "working" => true, "out" => false, _ => null };
        return await board.GetListAsync(Me, words, works, page) is { } list ? View(new VehiclesPage(list, words, works)) : NotFound();
    }

    // ?history= the page of the vehicle's history.
    public async Task<IActionResult> Details(int id, int history = 1) =>
        await board.GetVehicleAsync(Me, id, history) is { } sheet ? View(sheet) : NotFound();

    [AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> New() => await board.GetNewAsync(Me) is { } departments ? View(departments) : NotFound();

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> Create(string? plate, string? kind, int departmentId)
    {
        var result = await vehicles.CreateAsync(Me, plate ?? "", kind ?? "", departmentId);
        return Reply(result, result.Succeeded ? result.Value : null);
    }

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> Edit(int id, int version, string? plate, string? kind, int departmentId) =>
        Reply(await vehicles.EditAsync(Me, id, version, plate ?? "", kind ?? "", departmentId));

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> OutOfWork(int id, int version, string? reason) => Reply(await vehicles.SetOutOfWorkAsync(Me, id, version, reason ?? ""));

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> Fixed(int id, int version) => Reply(await vehicles.SetFixedAsync(Me, id, version));
}
