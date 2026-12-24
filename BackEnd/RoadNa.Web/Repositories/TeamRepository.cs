using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface ITeamRepository : IRepository<Team>
{
    // Every question below is about the crews there are now: closed crews are left out (CrewRules.IsOpen).
    Task<List<Team>> ListOpenAsync(Expression<Func<Team, bool>>? where = null);
    Task<bool> AnyOpenAsync(Expression<Func<Team, bool>> where);
    /// <summary>The team a person is a member of or leads (a person is in at most one), or null.</summary>
    Task<Team?> FindForMemberAsync(int userId);
    Task<List<Team>> ListForDepartmentAsync(int departmentId);
    /// <summary>The teams of a department that are not out on a job and not going to an emergency: the ones a reviewer can give a job to.</summary>
    Task<List<Team>> ListFreeForDepartmentAsync(int departmentId);
}

public sealed class TeamRepository(ApplicationDbContext db) : Repository<Team>(db), ITeamRepository
{
    public Task<List<Team>> ListOpenAsync(Expression<Func<Team, bool>>? where = null) =>
        (where is null ? Set.Open() : Set.Open().Where(where)).ToListAsync();

    public Task<bool> AnyOpenAsync(Expression<Func<Team, bool>> where) => Set.Open().AnyAsync(where);

    public Task<Team?> FindForMemberAsync(int userId) =>
        Set.Open().Where(t => t.LeaderId == userId || Db.TeamMembers.Any(m => m.TeamId == t.Id && m.UserId == userId)).FirstOrDefaultAsync();

    public Task<List<Team>> ListForDepartmentAsync(int departmentId) =>
        Set.Open().Where(t => t.DepartmentId == departmentId).OrderBy(t => t.Name).ToListAsync();

    public Task<List<Team>> ListFreeForDepartmentAsync(int departmentId)
    {
        var kept = Db.WorkOrders.Where(CrewRules.KeepsCrew);
        return Set.Open().Where(t => t.DepartmentId == departmentId && !kept.Any(w => w.TeamId == t.Id)).OrderBy(t => t.Name).ToListAsync();
    }
}
