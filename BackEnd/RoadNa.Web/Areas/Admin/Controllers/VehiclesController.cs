using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Fleet;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/vehicles. The city's vehicles, one vehicle, and a new one. A supervisor only looks at their department's.
// Which crew has a vehicle is changed by /admin/crews/vehicle. After a change the page draws itself again (js/admin/vehicles.js).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager, Statuses.AppUserRole.Supervisor)]
public class VehiclesController(IVehicleBoardService board, IVehicleAdminService vehicles, IVehiclePhotoService pictures, IVehicleLookService looks, ICurrentUser user) : CrewReplyController(user)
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
    public async Task<IActionResult> New() => await board.GetNewAsync(Me) is { } form ? View(form) : NotFound();

    // Photos: 1 to 4 of the vehicle ("photos") and one of the plate ("platePhoto").
    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    [RequestSizeLimit(PhotoStorage.MaxUploadOfFive), RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUploadOfFive)]
    public async Task<IActionResult> Create(string? plate, string? kind, int departmentId, List<IFormFile> photos, IFormFile? platePhoto, CancellationToken cancel)
    {
        var result = await pictures.CreateAsync(Me, plate ?? "", kind ?? "", departmentId, photos, platePhoto, cancel);
        return Reply(result, result.Succeeded ? result.Value : null);
    }

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> Edit(int id, int version, string? plate, string? kind, int departmentId) =>
        Reply(await vehicles.EditAsync(Me, id, version, plate ?? "", kind ?? "", departmentId));

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> OutOfWork(int id, int version, string? reason) => Reply(await vehicles.SetOutOfWorkAsync(Me, id, version, reason ?? ""));

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> Fixed(int id, int version) => Reply(await vehicles.SetFixedAsync(Me, id, version));

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    [RequestSizeLimit(PhotoStorage.MaxUploadOfFive), RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUploadOfFive)]
    public async Task<IActionResult> AddPhotos(int id, int version, List<IFormFile> photos, CancellationToken cancel) => Reply(await pictures.AddAsync(Me, id, version, photos, cancel));

    // What the model sees in the photos of the form, or (with an id) in those the vehicle has. It only answers; nothing is saved.
    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager), RequestSizeLimit(PhotoStorage.MaxUploadOfFive)]
    public async Task<IActionResult> Look(int? id, IFormFile? photo, IFormFile? platePhoto, CancellationToken cancel)
    {
        var look = id is int vehicle ? await looks.LookAsync(Me, vehicle, cancel) : await looks.LookAsync(Me, photo, platePhoto, cancel);
        return look.Succeeded ? Json(new { ok = true, look = look.Value }) : Reply(look);
    }

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager), RequestSizeLimit(PhotoStorage.MaxUpload)]
    public async Task<IActionResult> PlatePhoto(int id, int version, IFormFile? photo, CancellationToken cancel) => Reply(await pictures.SetPlateAsync(Me, id, version, photo, cancel));

    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> RemovePhoto(int id, int version, int photoId) => Reply(await pictures.RemoveAsync(Me, id, version, photoId));
}
