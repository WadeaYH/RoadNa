using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Controllers;

/// <summary>POST /platform/working-city: the super admin picks the city they are working in. Everyone else is refused.</summary>
[AllowRoles()]
[AllCities]
public class WorkingCityController(IRepository<Municipality> cities) : Controller
{
    [HttpPost("platform/working-city")]
    public async Task<IActionResult> Set(int id)
    {
        if (User.HasClaim(c => c.Type == AppClaims.Municipality)) return StatusCode(StatusCodes.Status403Forbidden, new { ok = false, error = "Only the super admin can switch cities." });
        var city = await cities.FirstOrDefaultAsync(m => m.Id == id && m.Status == Statuses.MunicipalityLive);
        if (city is null) return BadRequest(new { ok = false, error = "That city is not live yet." });

        Response.Cookies.Append(WorkingCity.CookieName, city.Id.ToString(), WorkingCityMiddleware.CookieOptions(HttpContext));
        return Json(new { ok = true, name = city.Name });
    }
}
