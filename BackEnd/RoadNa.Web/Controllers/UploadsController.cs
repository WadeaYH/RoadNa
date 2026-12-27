using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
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
        // The browser keeps the photo but asks every time whether it is still there, so a removed photo is gone at once.
        Response.Headers.CacheControl = "private, no-cache";
        return File(photo.Value.Content, photo.Value.ContentType, null, new EntityTagHeaderValue($"\"{name}\""));
    }
}
