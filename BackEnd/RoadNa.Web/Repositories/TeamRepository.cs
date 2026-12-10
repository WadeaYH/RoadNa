using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

public interface ITeamRepository : IRepository<Team>
{
    /// <summary>The team a person is a member of or leads (a person is in at most one), or null.</summary>
    Task<Team?> FindForMemberAsync(int userId);
    Task<List<Team>> ListForDepartmentAsync(int departmentId);
    /// <summary>The teams of a department that are not on the way, on site or working: the ones a reviewer can give a job to.</summary>
    Task<List<Team>> ListFreeForDepartmentAsync(int departmentId);
}

public sealed class TeamRepository(ApplicationDbContext db) : Repository<Team>(db), ITeamRepository
{
    public Task<Team?> FindForMemberAsync(int userId) =>
        Set.Where(t => t.LeaderId == userId || Db.TeamMembers.Any(m => m.TeamId == t.Id && m.UserId == userId)).FirstOrDefaultAsync();

    public Task<List<Team>> ListForDepartmentAsync(int departmentId) =>
        Set.Where(t => t.DepartmentId == departmentId).OrderBy(t => t.Name).ToListAsync();

    public Task<List<Team>> ListFreeForDepartmentAsync(int departmentId) =>
        Set.Where(t => t.DepartmentId == departmentId
                       && !Db.WorkOrders.Any(w => w.TeamId == t.Id && Statuses.BusyWorkOrderStatuses.Contains(w.Status)))
            .OrderBy(t => t.Name).ToListAsync();
}
