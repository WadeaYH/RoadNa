using Microsoft.AspNetCore.Mvc;

namespace RoadNa.Web.Infrastructure;

/// <summary>A place a page sends once, after a press on "Use my location" or "Find my city". Only POST. It is not saved.</summary>
public sealed class AskedPlace
{
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
    public int AccuracyMeters { get; set; }
}

/// <summary>The one way to answer such a question (/public/find-city and /account/find-place): nothing is kept by a browser or written down,
/// so an error in the log says only its kind. Its text could hold the numbers.</summary>
public static class PlaceAnswer
{
    public static async Task<IActionResult> AnswerPlaceAsync(this Controller page, ILogger log, Func<Task<object>> find)
    {
        page.Response.Headers.CacheControl = "no-store";
        if (!page.ModelState.IsValid) return page.Json(new { ok = false, error = "We could not read your place. Choose your city from the list." });
        try { return page.Json(await find()); }
        catch (Exception ex)
        {
            log.LogError("Finding the city of a place failed ({Kind}).", ex.GetType().Name);
            return page.Json(new { ok = false, error = "We could not find your city now. Choose it from the list." });
        }
    }
}
