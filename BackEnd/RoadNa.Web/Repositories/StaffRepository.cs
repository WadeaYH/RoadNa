using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>The photo of a member of staff: whose, of which city, and the name of its files.</summary>
public sealed record StaffPhoto(int UserId, int? CityId, string Key);

/// <summary>The pages of the super admin's accounts screen, the day a person was last here, and who has a photo. Residents are never in them.</summary>
public interface IStaffRepository
{
    /// <summary>The staff and crews with a personal photo. Only for PersonPhotoService, which says who may see one.</summary>
    Task<List<StaffPhoto>> ListPhotosAsync();
    /// <summary>One page of staff by city, then role, then name. The words look in the name, email, city, job title, crew and department.</summary>
    Task<Paged<AppUser>> PagePeopleAsync(string? words, IReadOnlyCollection<string>? roles, int page, int size);
    /// <summary>One page of crews by name.</summary>
    Task<Paged<Team>> PageCrewsAsync(int page, int size);
    /// <summary>Writes the day this person was last here, unless it is there already. Never for a resident.</summary>
    Task MarkSeenAsync(int userId, DateOnly day);
    /// <summary>The security stamp of these accounts, residents too, without the ones that are turned off. For the live connections.</summary>
    Task<Dictionary<int, string>> ListStampsAsync(IReadOnlyCollection<int> userIds);
}

public sealed class StaffRepository(ApplicationDbContext db) : IStaffRepository
{
    public Task<List<StaffPhoto>> ListPhotosAsync() =>
        db.AppUsers.Where(u => u.PhotoKey != null && u.Role != Statuses.AppUserRole.Resident).Select(u => new StaffPhoto(u.Id, u.MunicipalityId, u.PhotoKey!)).ToListAsync();

    public Task<Paged<AppUser>> PagePeopleAsync(string? words, IReadOnlyCollection<string>? roles, int page, int size)
    {
        var people = db.AppUsers.Where(u => u.Role != Statuses.AppUserRole.Resident);
        if (roles is not null) people = people.Where(u => roles.Contains(u.Role));
        var openCrews = db.Teams.Open();
        if (words is not null)
            people = people.WhereFound(words, u => u.Email != null && u.Email.Contains(words),
                part => u => NameSearch.Folded(u.FullName).Contains(part)
                    || db.Municipalities.Any(c => c.Id == u.MunicipalityId && NameSearch.Folded(c.Name).Contains(part))
                    || db.StaffMembers.Any(s => s.UserId == u.Id && (NameSearch.Folded(s.JobTitle).Contains(part)
                        || db.Departments.Any(d => d.Id == s.DepartmentId && NameSearch.Folded(d.Name).Contains(part))))
                    || openCrews.Any(t => (t.LeaderId == u.Id || db.TeamMembers.Any(m => m.TeamId == t.Id && m.UserId == u.Id))
                        && (NameSearch.Folded(t.Name).Contains(part) || db.Departments.Any(d => d.Id == t.DepartmentId && NameSearch.Folded(d.Name).Contains(part)))));
        return people.OrderBy(u => u.MunicipalityId)
            .ThenBy(u => u.Role == Statuses.AppUserRole.Admin ? 0 : u.Role == Statuses.AppUserRole.Manager ? 1 : u.Role == Statuses.AppUserRole.Reviewer ? 2
                : u.Role == Statuses.AppUserRole.Supervisor ? 3 : u.Role == Statuses.AppUserRole.TeamLeader ? 4 : 5)
            .ThenBy(u => u.FullName).ThenBy(u => u.Id).ToPagedAsync(page, size);
    }

    public Task<Paged<Team>> PageCrewsAsync(int page, int size) => db.Teams.Open().OrderBy(t => t.Name).ThenBy(t => t.Id).ToPagedAsync(page, size);

    public Task MarkSeenAsync(int userId, DateOnly day) =>
        db.AppUsers.Where(u => u.Id == userId && u.Role != Statuses.AppUserRole.Resident && (u.LastSeenOn == null || u.LastSeenOn < day))
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.LastSeenOn, day));

    public Task<Dictionary<int, string>> ListStampsAsync(IReadOnlyCollection<int> userIds) =>
        db.AppUsers.Where(u => userIds.Contains(u.Id) && u.IsActive).Select(u => new { u.Id, u.SecurityStamp }).ToDictionaryAsync(u => u.Id, u => u.SecurityStamp ?? "");
}
