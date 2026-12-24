using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Work;

/// <summary>Someone who works with the crews and vehicles of one city. <see cref="Everything"/>: the city manager or the
/// super admin; else a supervisor.</summary>
public sealed record CrewActor(int Id, int CityId, bool Everything);

/// <summary>What every change to a crew or a vehicle shares: who may do it and in which city, the city's lock, the history
/// row, and the message to the people it touches.</summary>
public interface ICrewChanges
{
    /// <summary>Null for anyone who is not a manager, the super admin in a city, or a supervisor.</summary>
    Task<CrewActor?> WhoAsync(int personId);
    /// <summary>Runs the change while no other change of this city's crews and vehicles runs.</summary>
    Task<T> InCityAsync<T>(int personId, Func<string, T> fail, Func<CrewActor, Task<T>> work) where T : Result;
    void Write(CrewActor actor, string what, int? teamId = null, int? userId = null, int? vehicleId = null, string? oldValue = null, string? newValue = null);
    /// <summary>A message to everyone a change touches, except the person who made it.</summary>
    void Tell(CrewActor actor, string body, IEnumerable<int> userIds);
}

public sealed class CrewChanges(
    ICrewAdminRepository data,
    IRepository<AppUser> users,
    ICurrentUser current,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICrewChanges
{
    /// <summary>What a second person gets when the first one saved while their page was open.</summary>
    public const string Stale = "Someone else changed this a moment ago. Look again and try once more.";
    public const string ManagerOnly = "Only the city manager can do this.";
    public const string PlateTaken = "A vehicle with this plate already exists.";

    public async Task<CrewActor?> WhoAsync(int personId)
    {
        var person = await users.FindAsync(personId);
        if (person is not { IsActive: true }) return null;
        if (CityManagers.CityOf(person, current.MunicipalityId) is int city) return new CrewActor(person.Id, city, Everything: true);
        return person.Role == Statuses.AppUserRole.Supervisor && person.MunicipalityId is int own ? new CrewActor(person.Id, own, Everything: false) : null;
    }

    public async Task<T> InCityAsync<T>(int personId, Func<string, T> fail, Func<CrewActor, Task<T>> work) where T : Result
    {
        if (await WhoAsync(personId) is not { } actor) return fail("Only the city manager or a supervisor can change crews and vehicles.");
        try
        {
            return await unitOfWork.LockedAsync(CrewRules.LockName(actor.CityId), () => work(actor));
        }
        catch (BusyException)
        {
            return fail("Someone else is changing the crews. Try again in a moment.");
        }
        catch (DuplicateKeyException clash)
        {
            // Taken between the check and the save. The lock is per city, but a plate is unique in the whole country.
            return fail(clash.IsOn("UQ_vehicle_plate") ? PlateTaken : Stale);
        }
    }

    public void Write(CrewActor actor, string what, int? teamId = null, int? userId = null, int? vehicleId = null, string? oldValue = null, string? newValue = null) =>
        data.AddHistory(new CrewHistory
        {
            MunicipalityId = actor.CityId, ChangedAt = clock.GetUtcNow().UtcDateTime, ChangedById = actor.Id, What = what,
            TeamId = teamId, UserId = userId, VehicleId = vehicleId, OldValue = oldValue, NewValue = newValue,
        });

    public void Tell(CrewActor actor, string body, IEnumerable<int> userIds)
    {
        foreach (var id in userIds.Distinct().Where(id => id != actor.Id)) notifications.Send(id, null, NotificationKinds.CrewChanged, body);
    }
}
