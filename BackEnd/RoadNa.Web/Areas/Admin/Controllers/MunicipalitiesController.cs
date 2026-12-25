using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.Controllers;

/// <summary>The third step as the page sends it: a department for each kind, and the hours for each priority.</summary>
public sealed class DepartmentsForm
{
    public int[] KindId { get; set; } = [];
    public string?[] Department { get; set; } = [];
    public string[] Priority { get; set; } = [];
    public int[] Respond { get; set; } = [];
    public int[] Fix { get; set; } = [];
}

// Address: /admin/municipalities. Super admin only: every city on the platform with a few figures, and the five steps that open a new one.
[Area("Admin")]
[AllowRoles()]
[AllCities]   // the list of cities and their figures covers every city
public class MunicipalitiesController(
    IPlatformService platform, IWorkingCityService working, ICitySetupService setup, ICurrentUser user,
    IOptions<SmtpOptions> smtp, IHostEnvironment environment) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index() => View(new MunicipalitiesPage(await platform.ListMunicipalitiesAsync(), (await working.GetAsync()).Current?.Id));

    // The first step: choose a city that is getting ready, or add one.
    public async Task<IActionResult> New() => View("Setup", new CitySetupPage(null, await setup.ListWaitingAsync(), 1, smtp.Value.Enabled, environment.IsDevelopment()));

    // ?step= 1 to 5; without it, the first step that still needs something.
    public async Task<IActionResult> Setup(int id, int? step)
    {
        if (await setup.GetAsync(id) is not { } city) return NotFound();
        var shown = Math.Clamp(step ?? CitySetupPage.NextStep(city), 1, CitySetupPage.Last);
        return View(new CitySetupPage(city, [], shown, smtp.Value.Enabled, environment.IsDevelopment()));
    }

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Create(string? code, string? name, string? nameAr)
    {
        var made = await setup.CreateAsync(Me, code, name, nameAr);
        return made.Succeeded ? Json(new { ok = true, id = made.Value }) : Reply(made);
    }

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Names(int id, string? name, string? nameAr) => Reply(await setup.SetNamesAsync(Me, id, name, nameAr));

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Border(int id, string? outline, string? geoJson, string? from) =>
        Reply(await setup.SetBorderAsync(Me, id, new NewBorder(outline, geoJson, from)));

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> AddArea(int id, string? name, decimal lat, decimal lng) => Reply(await setup.AddAreaAsync(Me, id, name, lat, lng));

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> RemoveArea(int id, int areaId) => Reply(await setup.RemoveAreaAsync(Me, id, areaId));

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Departments(int id, DepartmentsForm form)
    {
        if (form.KindId.Length != form.Department.Length || form.Priority.Length != form.Respond.Length || form.Priority.Length != form.Fix.Length)
            return Reply(Result.Fail("Something is missing. Reload the page and try again."));
        var kinds = form.KindId.Zip(form.Department).DistinctBy(x => x.First).ToDictionary(x => x.First, x => x.Second);
        var hours = form.Priority.Select((p, i) => new DeadlineRow(p, form.Respond[i], form.Fix[i], true)).ToList();
        return Reply(await setup.SetDepartmentsAsync(Me, id, kinds, hours));
    }

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> AddPerson(int id, string? name, string? email, string? role) => Reply(await setup.AddPersonAsync(Me, id, name, email, role));

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Resend(int id, int userId) => Reply(await setup.ResendAsync(Me, id, userId));

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Open(int id) => Reply(await setup.OpenAsync(Me, id));

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Close(int id) => Reply(await setup.CloseAsync(Me, id));

    private JsonResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
