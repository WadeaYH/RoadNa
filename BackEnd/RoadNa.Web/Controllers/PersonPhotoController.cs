using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Controllers;

/// <summary>Personal photos. The only address that opens one, and it checks who asks every time (PersonPhotoService). For the super admin it holds for every city, like the accounts screen.</summary>
[Authorize, AllCities]
public class PersonPhotoController(IPersonPhotoService photos, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    // /account/photo/12 (?size=large). No browser keeps it, so a photo somebody removed is gone at the next page.
    [HttpGet("account/photo/{id:int}")]
    public async Task<IActionResult> Show(int id, string? size)
    {
        Response.Headers.CacheControl = "no-store";
        return await photos.OpenAsync(id, size == "large") is { } photo ? File(photo, "image/jpeg") : NotFound();
    }

    // /account/photo: my own, as two small squares made by the page (js/account/photo.js).
    [HttpPost("account/photo"), RequestSizeLimit(PersonPhotoFiles.MaxUpload)]
    public async Task<IActionResult> Save(IFormFile? small, IFormFile? large)
    {
        if (small is null || large is null) return Reply(Result.Fail("Choose a photo first."));
        await using var one = small.OpenReadStream();
        await using var two = large.OpenReadStream();
        return Reply(await photos.SetAsync(Me, one, two));
    }

    // /account/remove-photo: my own, or for the super admin the photo of a member of staff.
    [HttpPost("account/remove-photo")]
    public async Task<IActionResult> Remove(int? person) => Reply(await photos.RemoveAsync(Me, person ?? Me));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
