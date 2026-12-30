using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Volunteers;

public sealed record ProfileInput(bool CanWork, bool CanLend, string? Skills, IReadOnlyCollection<FreeTimeInput> Times, IReadOnlyCollection<int> CityIds);

/// <summary>A volunteer as the manager sees them; <see cref="Times"/> says in words when they are free. No phone or email: the city reaches them through an invitation.</summary>
public sealed record VolunteerCard(int UserId, string Name, string Area, bool FromOtherCity, bool Available, bool HasProfile,
    bool CanWork, bool CanLend, string? Skills, IReadOnlyList<string> Times);

/// <summary>The ready list of volunteers: a resident says what they can do, when, and for which cities. Inviting them stands in <see cref="VolunteerInviteService"/>.</summary>
public interface IVolunteerProfileService
{
    Task<VolunteerProfile?> GetAsync(int userId);
    Task<Result> SaveAsync(int userId, ProfileInput input);
    /// <summary>Everyone the city may ask, available people first.</summary>
    Task<List<VolunteerCard>> ListForCityAsync(int municipalityId);
    /// <summary><paramref name="day"/> is a day of the week ("sat"); a <paramref name="date"/> counts more. Hours never leave anybody out.</summary>
    Task<Paged<VolunteerCard>> PageForCityAsync(int municipalityId, string? kind, string? day, DateOnly? date, int page);
    Task<(int All, int Ready)> CountForCityAsync(int municipalityId);
    /// <summary>How many available people have a time on the next Friday or Saturday. Their hours do not count.</summary>
    Task<int> CountFreeThisWeekendAsync(int municipalityId);
}

public sealed class VolunteerProfileService(
    IVolunteerProfileRepository profiles,
    IVolunteerPolicyService policy,
    IRepository<Municipality> cities,
    IRepository<AppUser> users,
    IRepository<FreeTime> freeTimes,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IVolunteerProfileService
{
    public Task<VolunteerProfile?> GetAsync(int userId) => profiles.GetWithCitiesAsync(userId);

    public async Task<Result> SaveAsync(int userId, ProfileInput input)
    {
        var user = await users.FindAsync(userId);
        if (user is not { Role: Statuses.AppUserRole.Resident, MunicipalityId: not null }) return Result.Fail("Only residents of a city can volunteer.");
        if (!await policy.HasSignedCurrentAsync(userId)) return Result.Fail("Read and sign the volunteer rules first.");

        var skills = input.Skills?.Trim();
        var cityIds = input.CityIds.Distinct().ToList();
        if (!input.CanWork && !input.CanLend) return Result.Fail("Choose how you can help.");
        if (skills is { Length: > 400 }) return Result.Fail("The description is too long (up to 400 characters).");
        if (cityIds.Count == 0) return Result.Fail("Choose at least one municipality.");
        if (await cities.CountAsync(c => cityIds.Contains(c.Id) && (c.Status == Statuses.MunicipalityStatus.Live || c.Id == user.MunicipalityId)) != cityIds.Count)
            return Result.Fail("One of the municipalities is not on RoadNa yet.");

        var profile = await profiles.GetWithCitiesAsync(userId);
        // Without a time they are still on the list: the city reads "has not said yet when they are free".
        var times = FreeTimes.Make(input.Times, profile?.FreeTimes ?? [], clock.GetUtcNow().UtcDateTime);
        if (!times.Succeeded) return Result.Fail(times.Error);
        if (profile is null) profiles.Add(profile = new VolunteerProfile { UserId = userId });
        profile.CanWork = input.CanWork;
        profile.CanLend = input.CanLend;
        profile.Skills = string.IsNullOrEmpty(skills) ? null : skills;
        // Really deleted: a time that is only taken off the list would stay in the table with no owner, which the table refuses.
        foreach (var gone in profile.FreeTimes.Except(times.Value).ToList()) freeTimes.Remove(gone);
        profile.FreeTimes.AddRange(times.Value.Except(profile.FreeTimes).ToList());
        profile.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        profile.Cities.RemoveAll(c => !cityIds.Contains(c.MunicipalityId));
        foreach (var id in cityIds.Where(id => profile.Cities.All(c => c.MunicipalityId != id)))
            profile.Cities.Add(new VolunteerProfileCity { UserId = userId, MunicipalityId = id });
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<List<VolunteerCard>> ListForCityAsync(int municipalityId)
    {
        var rows = await profiles.ListForCityAsync(municipalityId);
        return rows
            // A person of another city who paused is not this city's business; its own residents stay listed as not available.
            .Where(r => r.Available || r.HomeCityId == municipalityId)
            .OrderByDescending(r => r.Available).ThenBy(r => r.Name)
            .Select(r => Card(r, municipalityId, Today))
            .ToList();
    }

    public async Task<Paged<VolunteerCard>> PageForCityAsync(int municipalityId, string? kind, string? day, DateOnly? date, int page)
    {
        var weekday = Array.IndexOf(Statuses.VolunteerDay.All, day);
        var free = date is DateOnly on ? FreeTimeQuery.On(on) : weekday >= 0 ? FreeTimeQuery.OnWeekday(weekday, Today) : null;
        var rows = await profiles.PageForCityAsync(municipalityId, kind, free, page, Paging.Rows);
        return rows.With(rows.Items.Select(r => Card(r, municipalityId, Today)).ToList());
    }

    public Task<(int All, int Ready)> CountForCityAsync(int municipalityId) => profiles.CountForCityAsync(municipalityId);

    public Task<int> CountFreeThisWeekendAsync(int municipalityId)
    {
        var (friday, saturday) = Weekend(Today);
        return profiles.CountFreeAsync(municipalityId, friday, saturday);
    }

    /// <summary>The next Friday and Saturday. On a Saturday only that day is left.</summary>
    public static (DateOnly First, DateOnly Last) Weekend(DateOnly today)
    {
        var saturday = today.AddDays((int)DayOfWeek.Saturday - (int)today.DayOfWeek);
        return (today == saturday ? today : saturday.AddDays(-1), saturday);
    }

    private DateOnly Today => AmmanTime.Today(clock.GetUtcNow().UtcDateTime);

    private static VolunteerCard Card(VolunteerRow r, int municipalityId, DateOnly today) =>
        new(r.UserId, r.Name, (r.HomeCityId == municipalityId ? r.Area : r.HomeCity) ?? "", r.HomeCityId != municipalityId, r.Available,
            r.Profile is not null, r.Profile?.CanWork ?? false, r.Profile?.CanLend ?? false, r.Profile?.Skills, FreeTimes.Lines(r.Profile?.FreeTimes ?? [], today));
}
