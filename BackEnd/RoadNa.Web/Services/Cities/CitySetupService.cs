using System.Text.Json.Nodes;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Cities;

/// <summary>A kind of problem and the department that fixes it. <see cref="Saved"/> is false for a suggestion nobody has saved yet.</summary>
public sealed record KindRow(int CategoryId, string Kind, string Department, bool Saved);
/// <summary>Hours to answer and to fix, for one priority.</summary>
public sealed record DeadlineRow(string Priority, int Respond, int Fix, bool Saved);
public sealed record CityPerson(int Id, string Name, string Email, string Role, bool SignedIn);
/// <summary>An area on the setup map. An area in use (a resident, a report or a proposal names it) cannot be removed.</summary>
public sealed record AreaRow(int Id, string Name, double Lat, double Lng, bool Inside);

/// <summary>Everything the five steps show about one city.</summary>
public sealed record CitySetup(
    int Id, string Code, string Name, string? NameAr, bool Live, JsonNode? Border, string? BorderSource, string Center,
    DateTime? OpenedAt, string? OpenedBy, CityCheck Check, IReadOnlyList<AreaRow> Areas, IReadOnlyList<KindRow> Kinds,
    IReadOnlyList<DeadlineRow> Deadlines, IReadOnlyList<CityPerson> People, int Reports, int Residents)
{
    public string ShortName => CityName.Short(Name);
}

/// <summary>A city that is getting ready, to choose from in the first step.</summary>
public sealed record WaitingCity(int Id, string Name, string? NameAr, bool Started);

/// <summary>Where a new border comes from: a governorate's outline (its code), a drawn line, or a file (then <see cref="From"/> says whose it is).</summary>
public sealed record NewBorder(string? Outline, string? GeoJson, string? From);

/// <summary>
/// Opening a city, in five steps the super admin can leave and come back to. Every step saves into the city's own tables;
/// nothing is open to residents before <see cref="OpenAsync"/>, which checks everything again.
/// </summary>
public interface ICitySetupService
{
    Task<IReadOnlyList<WaitingCity>> ListWaitingAsync();
    Task<CitySetup?> GetAsync(int cityId);
    Task<Result<int>> CreateAsync(int adminId, string? code, string? name, string? nameAr);
    Task<Result> SetNamesAsync(int adminId, int cityId, string? name, string? nameAr);
    Task<Result> SetBorderAsync(int adminId, int cityId, NewBorder border);
    Task<Result> AddAreaAsync(int adminId, int cityId, string? name, decimal lat, decimal lng);
    Task<Result> RemoveAreaAsync(int adminId, int cityId, int areaId);
    /// <summary>Saves who fixes each kind of problem, and the hours for each priority.</summary>
    Task<Result> SetDepartmentsAsync(int adminId, int cityId, IReadOnlyDictionary<int, string?> departmentOfKind, IReadOnlyList<DeadlineRow> deadlines);
    Task<Result> AddPersonAsync(int adminId, int cityId, string? name, string? email, string? role);
    Task<Result> ResendAsync(int adminId, int cityId, int userId);
    Task<Result> OpenAsync(int adminId, int cityId);
    /// <summary>Back to getting ready. Only while the city has no reports.</summary>
    Task<Result> CloseAsync(int adminId, int cityId);
}

public sealed class CitySetupService(
    IMunicipalityRepository cities, IAreaRepository areas, IRepository<Category> categories, IRepository<Department> departments,
    IRepository<DepartmentCategory> routes, IRepository<SlaTarget> deadlines, IRepository<AppUser> users, IRepository<Report> reports,
    IRepository<Proposal> proposals, IRepository<Team> teams, IRepository<StaffMember> staff, IRepository<Vehicle> vehicles,
    IRepository<Budget> budgets, IRepository<BudgetTransfer> transfers, ICityCheckService checks, ICityMapService maps,
    IStaffAccountService accounts, IAuthService auth, IUnitOfWork unitOfWork, TimeProvider clock) : ICitySetupService
{
    private const string NotYours = "Only the super admin can set up a city.";
    private const string NoCity = "This city was not found.";
    private const string Busy = "Someone else is changing this city. Try again in a moment.";
    private const int MaxFixHours = 24 * 90;

    /// <summary>The people a city can start with. Crews are made on the Crews page once the city is open.</summary>
    public static readonly IReadOnlyList<string> FirstRoles = [Statuses.AppUserRole.Manager, Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor];

    public async Task<IReadOnlyList<WaitingCity>> ListWaitingAsync()
    {
        var all = await checks.ListAsync();
        return (await cities.ListAsync(c => c.Status != Statuses.MunicipalityLive)).OrderBy(c => CityName.Short(c.Name))
            .Select(c => new WaitingCity(c.Id, CityName.Short(c.Name), c.NameAr, all[c.Id].HasBorder || all[c.Id].Areas.Count > 0 || all[c.Id].HasManager)).ToList();
    }

    public async Task<CitySetup?> GetAsync(int cityId)
    {
        if (await cities.FindAsync(cityId) is not { } city || await checks.GetAsync(cityId) is not { } check) return null;
        var names = (await departments.ListAsync(d => d.MunicipalityId == cityId)).ToDictionary(d => d.Id, d => d.Name);
        var routed = (await routes.ListAsync(r => r.MunicipalityId == cityId)).ToDictionary(r => r.CategoryId, r => names[r.DepartmentId]);
        var hours = (await deadlines.ListAsync(d => d.MunicipalityId == cityId)).ToDictionary(d => d.Priority);
        var people = await users.ListAsync(u => u.MunicipalityId == cityId && u.IsActive && u.Role != Statuses.AppUserRole.Resident);
        var opener = city.OpenedById is int by ? await users.FindAsync(by) : null;

        // A city with nothing yet gets the usual departments as a suggestion. A city with some of its own only shows the gaps.
        string Suggest(string kind) => routed.Count > 0 ? "" : CityDefaults.Departments.FirstOrDefault(d => d.Categories.Contains(kind)).Department ?? "";
        return new CitySetup(city.Id, city.Code, city.Name, city.NameAr, check.Live,
            city.Boundary is null ? null : CityBorder.ToGeoJson(city.Boundary), city.BorderSource, await maps.CenterAsync(cityId),
            city.OpenedAt, opener?.FullName, check,
            check.Areas.Select(a => new AreaRow(a.Id, a.Name, (double)a.CenterLat, (double)a.CenterLng, check.AreasInside.Contains(a.Id))).ToList(),
            (await categories.ListAsync()).OrderBy(c => c.Id)
                .Select(c => routed.TryGetValue(c.Id, out var name) ? new KindRow(c.Id, c.Name, name, true) : new KindRow(c.Id, c.Name, Suggest(c.Name), false)).ToList(),
            CityDefaults.Deadlines.Select(d => hours.TryGetValue(d.Priority, out var own)
                ? new DeadlineRow(d.Priority, own.RespondHours, own.FixHours, true) : new DeadlineRow(d.Priority, d.Respond, d.Fix, false)).ToList(),
            people.OrderBy(p => p.Role != Statuses.AppUserRole.Manager).ThenBy(p => p.Id)
                .Select(p => new CityPerson(p.Id, p.FullName, p.Email ?? "", p.Role, p.LastLoginAt is not null)).ToList(),
            await reports.CountAsync(r => r.MunicipalityId == cityId),
            await users.CountAsync(u => u.MunicipalityId == cityId && u.Role == Statuses.AppUserRole.Resident));
    }

    public async Task<Result<int>> CreateAsync(int adminId, string? code, string? name, string? nameAr)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result<int>.Fail(NotYours);
        var letters = (code ?? "").Trim().ToUpperInvariant();
        if (letters.Length is < 2 or > 4 || letters.Any(c => c is not (>= 'A' and <= 'Z'))) return Result<int>.Fail("The code is 2 to 4 English letters, like ZA.");
        if (await cities.FindByCodeAsync(letters) is { } taken) return Result<int>.Fail($"{CityName.Short(taken.Name)} already has the code {letters}.");
        var checkedNames = await NamesAsync(0, name, nameAr);
        if (!checkedNames.Succeeded) return Result<int>.Fail(checkedNames.Error);

        var city = new Municipality { Code = letters, Name = checkedNames.Value.Name, NameAr = checkedNames.Value.NameAr, Status = Statuses.MunicipalitySetup };
        cities.Add(city);
        try { await unitOfWork.SaveChangesAsync(); }
        catch (DuplicateKeyException clash) when (clash.IsOn("UQ_municipality_code")) { return Result<int>.Fail($"Another city already has the code {letters}."); }
        return Result<int>.Ok(city.Id);
    }

    public async Task<Result> SetNamesAsync(int adminId, int cityId, string? name, string? nameAr)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result.Fail(NotYours);
        if (await cities.FindAsync(cityId) is not { } city) return Result.Fail(NoCity);
        var checkedNames = await NamesAsync(cityId, name, nameAr);
        if (!checkedNames.Succeeded) return checkedNames;
        (city.Name, city.NameAr) = checkedNames.Value;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> SetBorderAsync(int adminId, int cityId, NewBorder border)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result.Fail(NotYours);
        if (await cities.FindAsync(cityId) is not { } city) return Result.Fail(NoCity);

        if (!string.IsNullOrEmpty(border.Outline))
        {
            if (CityOutlines.Find(border.Outline) is not { } outline) return Result.Fail("Choose a governorate from the list.");
            (city.Boundary, city.BorderSource) = (outline.Border, outline.Source);
        }
        else
        {
            var from = border.From?.Trim();
            // A file can come from anywhere, and the map must be able to say from where.
            if (from is { Length: 0 }) return Result.Fail("Write where this file comes from.");
            if (from is { Length: > 150 }) return Result.Fail("Keep the source short (150 characters at most).");
            var read = CityBorder.Read(border.GeoJson, out var simplified);
            if (!read.Succeeded) return read;
            city.Boundary = read.Value;
            city.BorderSource = (from ?? "Drawn on the map by the super admin") + (simplified ? " (made simpler)" : "");
        }
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> AddAreaAsync(int adminId, int cityId, string? name, decimal lat, decimal lng)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result.Fail(NotYours);
        if (await cities.FindAsync(cityId) is not { } city) return Result.Fail(NoCity);
        var words = (name ?? "").Trim();
        if (words.Length is < 2 or > 80) return Result.Fail("Write the name of the area (2 to 80 characters).");
        if (city.Boundary is null) return Result.Fail("Give the city a border first.");
        if (!CityBorder.Contains(city.Boundary, lat, lng)) return Result.Fail("This place is outside the border. Click a place inside it.");
        if (await areas.AnyAsync(a => a.MunicipalityId == cityId && a.Name == words)) return Result.Fail($"There is already an area called {words}.");
        areas.Add(new Area { MunicipalityId = cityId, Name = words, CenterLat = Math.Round(lat, 6), CenterLng = Math.Round(lng, 6) });
        try { await unitOfWork.SaveChangesAsync(); }
        catch (DuplicateKeyException clash) when (clash.IsOn("UX_area_name")) { return Result.Fail($"There is already an area called {words}."); }
        return Result.Ok();
    }

    public async Task<Result> RemoveAreaAsync(int adminId, int cityId, int areaId)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result.Fail(NotYours);
        if (await areas.FindAsync(areaId) is not { } area || area.MunicipalityId != cityId) return Result.Fail("This area was not found.");
        if (await users.AnyAsync(u => u.HomeAreaId == areaId)) return Result.Fail($"Residents live in {area.Name}, so it stays.");
        if (await reports.AnyAsync(r => r.AreaId == areaId) || await proposals.AnyAsync(p => p.AreaId == areaId))
            return Result.Fail($"Reports or votes name {area.Name}, so it stays.");
        areas.Remove(area);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> SetDepartmentsAsync(int adminId, int cityId, IReadOnlyDictionary<int, string?> departmentOfKind, IReadOnlyList<DeadlineRow> hours)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result.Fail(NotYours);
        if (await cities.FindAsync(cityId) is null) return Result.Fail(NoCity);

        var wanted = new Dictionary<int, string>();
        foreach (var kind in await categories.ListAsync())
        {
            var name = (departmentOfKind.GetValueOrDefault(kind.Id) ?? "").Trim();
            if (name.Length == 0) return Result.Fail($"Write the department that fixes {kind.Name}.");
            if (name.Length > 120) return Result.Fail("Keep a department's name under 120 characters.");
            wanted[kind.Id] = name;
        }
        foreach (var priority in Statuses.SlaTargetPriority.All)
            if (hours.Count(h => h.Priority == priority) != 1) return Result.Fail("Every priority needs its hours.");
        if (hours.Any(h => h.Respond < 1 || h.Fix < h.Respond || h.Fix > MaxFixHours))
            return Result.Fail("Answering takes at least 1 hour, and fixing at least as long (up to 90 days).");

        return await LockedAsync(adminId, cityId, async _ =>
        {
            await RouteAsync(cityId, wanted);
            var own = (await deadlines.ListAsync(d => d.MunicipalityId == cityId)).ToDictionary(d => d.Priority);
            foreach (var row in hours)
            {
                if (!own.TryGetValue(row.Priority, out var target)) deadlines.Add(target = new SlaTarget { MunicipalityId = cityId, Priority = row.Priority });
                (target.RespondHours, target.FixHours) = ((short)row.Respond, (short)row.Fix);
            }
            await unitOfWork.SaveChangesAsync();
            return Result.Ok();
        });
    }

    // Gives every kind its department. A department whose kinds all moved to one new name was renamed, not replaced, so its crews and people stay with it.
    private async Task RouteAsync(int cityId, Dictionary<int, string> wanted)
    {
        var all = await departments.ListAsync(d => d.MunicipalityId == cityId);
        var now = await routes.ListAsync(r => r.MunicipalityId == cityId);
        Department? Named(string name) => all.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));

        foreach (var old in all.ToList())
        {
            var kinds = now.Where(r => r.DepartmentId == old.Id).Select(r => r.CategoryId).ToList();
            if (kinds.Count == 0 || wanted.Values.Contains(old.Name, StringComparer.OrdinalIgnoreCase)) continue;
            var names = kinds.Select(k => wanted.GetValueOrDefault(k, old.Name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (names.Count == 1 && Named(names[0]) is null) old.Name = names[0];
        }
        foreach (var name in wanted.Values.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (Named(name) is { } same) { same.Name = name; continue; }   // the same letters, maybe with other capitals
            var made = new Department { MunicipalityId = cityId, Name = name };
            departments.Add(made);
            all.Add(made);
        }
        await unitOfWork.SaveChangesAsync();

        foreach (var (kind, name) in wanted)
        {
            var department = Named(name)!.Id;
            if (now.FirstOrDefault(r => r.CategoryId == kind) is { } route) route.DepartmentId = department;
            else routes.Add(new DepartmentCategory { MunicipalityId = cityId, CategoryId = kind, DepartmentId = department });
        }
        await unitOfWork.SaveChangesAsync();

        // One that fixes nothing any more goes, unless a crew, a person, a vehicle or money belongs to it.
        foreach (var idle in all.Where(d => !wanted.Values.Contains(d.Name, StringComparer.OrdinalIgnoreCase)))
            if (!await teams.AnyAsync(t => t.DepartmentId == idle.Id) && !await staff.AnyAsync(s => s.DepartmentId == idle.Id)
                && !await vehicles.AnyAsync(v => v.DepartmentId == idle.Id) && !await budgets.AnyAsync(b => b.DepartmentId == idle.Id)
                && !await transfers.AnyAsync(t => t.FromDepartmentId == idle.Id || t.ToDepartmentId == idle.Id))
                departments.Remove(idle);
    }

    public async Task<Result> AddPersonAsync(int adminId, int cityId, string? name, string? email, string? role)
    {
        if (role is null || !FirstRoles.Contains(role)) return Result.Fail("Choose what this person does.");
        return await accounts.AddAsync(adminId, new NewStaff(name ?? "", email ?? "", role, cityId, null));
    }

    public async Task<Result> ResendAsync(int adminId, int cityId, int userId)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result.Fail(NotYours);
        var person = await users.FindAsync(userId);
        if (person is null || person.MunicipalityId != cityId || !person.IsActive || person.Role is Statuses.AppUserRole.Resident or Statuses.AppUserRole.Admin)
            return Result.Fail("This person does not work for this city.");
        // Somebody who has signed in has a password already: for them it is a normal reset.
        if (person.LastLoginAt is null) await auth.SendFirstLinkAsync(person);
        else await auth.SendPasswordResetAsync(person.Email!);
        return Result.Ok();
    }

    public Task<Result> OpenAsync(int adminId, int cityId) => LockedAsync(adminId, cityId, async city =>
    {
        if (city.Status == Statuses.MunicipalityLive) return Result.Fail($"{CityName.Short(city.Name)} is already open.");
        var check = (await checks.GetAsync(cityId))!;
        if (!check.CanOpen) return Result.Fail($"Not ready yet. {string.Join(" ", check.Missing)}");

        // Without these a report in the new city would fall back on hours nobody chose.
        foreach (var (priority, respond, fix) in CityDefaults.Deadlines.Where(d => check.DeadlinesLeft.Contains(d.Priority)))
            deadlines.Add(new SlaTarget { MunicipalityId = cityId, Priority = priority, RespondHours = respond, FixHours = fix });
        city.Status = Statuses.MunicipalityLive;
        city.OpenedAt = clock.GetUtcNow().UtcDateTime;
        city.OpenedById = adminId;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    public Task<Result> CloseAsync(int adminId, int cityId) => LockedAsync(adminId, cityId, async city =>
    {
        if (city.Status != Statuses.MunicipalityLive) return Result.Fail($"{CityName.Short(city.Name)} is not open.");
        if (await reports.AnyAsync(r => r.MunicipalityId == cityId)) return Result.Fail($"{CityName.Short(city.Name)} already has reports, so it stays open.");
        city.Status = Statuses.MunicipalitySetup;
        city.OpenedAt = null;
        city.OpenedById = null;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    private async Task<Result> LockedAsync(int adminId, int cityId, Func<Municipality, Task<Result>> work)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result.Fail(NotYours);
        try
        {
            return await unitOfWork.LockedAsync($"city-{cityId}", async () => await cities.FindAsync(cityId) is { } city ? await work(city) : Result.Fail(NoCity));
        }
        catch (BusyException) { return Result.Fail(Busy); }
    }

    private async Task<Result<(string Name, string? NameAr)>> NamesAsync(int cityId, string? name, string? nameAr)
    {
        var english = (name ?? "").Trim();
        var arabic = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();
        if (english.Length is < 3 or > 120) return Result<(string, string?)>.Fail("Write the city's name in English (3 to 120 characters).");
        if (arabic is null) return Result<(string, string?)>.Fail("Write the city's name in Arabic.");
        if (arabic.Length > 120) return Result<(string, string?)>.Fail("Keep the Arabic name under 120 characters.");
        if ((await cities.ListAsync()).Any(c => c.Id != cityId && string.Equals(CityName.Short(c.Name), CityName.Short(english), StringComparison.OrdinalIgnoreCase)))
            return Result<(string, string?)>.Fail($"{CityName.Short(english)} is already on RoadNa.");
        return Result<(string, string?)>.Ok((english, arabic));
    }

    private async Task<bool> IsSuperAdminAsync(int userId) =>
        await users.FindAsync(userId) is { Role: Statuses.AppUserRole.Admin, MunicipalityId: null, IsActive: true };
}
