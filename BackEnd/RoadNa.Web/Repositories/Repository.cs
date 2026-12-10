using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;

namespace RoadNa.Web.Repositories;

/// <summary>The EF Core version of <see cref="IRepository{T}"/>. Specific repositories inherit from it.</summary>
public class Repository<T>(ApplicationDbContext db) : IRepository<T> where T : class
{
    protected ApplicationDbContext Db { get; } = db;
    protected DbSet<T> Set => Db.Set<T>();

    public async Task<T?> FindAsync(params object[] keys) => await Set.FindAsync(keys);
    public Task<List<T>> ListAsync() => Set.ToListAsync();
    public Task<List<T>> ListAsync(Expression<Func<T, bool>> where) => Set.Where(where).ToListAsync();
    public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> where) => Set.FirstOrDefaultAsync(where);
    public Task<bool> AnyAsync(Expression<Func<T, bool>> where) => Set.AnyAsync(where);
    public Task<int> CountAsync(Expression<Func<T, bool>> where) => Set.CountAsync(where);
    public void Add(T entity) => Set.Add(entity);
    public void AddRange(IEnumerable<T> entities) => Set.AddRange(entities);
    public void Remove(T entity) => Set.Remove(entity);
}
