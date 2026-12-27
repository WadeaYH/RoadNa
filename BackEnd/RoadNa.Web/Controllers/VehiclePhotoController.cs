using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Fleet;

namespace RoadNa.Web.Controllers;

/// <summary>Photos of vehicles. The only address that opens one, and it checks who asks every time (VehiclePhotoService). For the super admin it holds for every city.</summary>
[Authorize, AllCities]
public class VehiclePhotoController(IVehiclePhotoService photos) : Controller
{
    // /vehicle/photo/12. No browser keeps it, so a photo somebody removed is gone at the next page.
    [HttpGet("vehicle/photo/{id:int}")]
    public async Task<IActionResult> Show(int id)
    {
        Response.Headers.CacheControl = "no-store";
        return await photos.OpenAsync(id) is { } photo ? File(photo.Content, photo.ContentType) : NotFound();
    }
}
