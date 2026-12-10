using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Controllers;

// Serves saved photos. Only signed-in people can see them; names are random, so a name cannot be guessed.
[Authorize]
public class UploadsController(IPhotoStorage photos) : Controller
{
    [HttpGet("uploads/{name}")]
    public IActionResult Show(string name)
    {
        var photo = photos.Open(name);
        if (photo is null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=86400";
        return File(photo.Value.Content, photo.Value.ContentType);
    }
}
