using System.Linq.Expressions;

namespace RoadNa.Web.Repositories;

/// <summary>
/// The things every table needs: find rows, add, remove. Services talk to repositories and never to DbContext,
/// so the database can be swapped or faked in tests. A table with special questions ("the reports near this
/// spot") gets its own interface that extends this one.
/// A repository never saves: the unit of work (<see cref="IUnitOfWork"/>) saves everything at once.
/// </summary>
public interface IRepository<T> where T : class
{
    Task<T?> FindAsync(params object[] keys);
    Task<List<T>> ListAsync();
    Task<List<T>> ListAsync(Expression<Func<T, bool>> where);
    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> where);
    Task<bool> AnyAsync(Expression<Func<T, bool>> where);
    Task<int> CountAsync(Expression<Func<T, bool>> where);
    void Add(T entity);
    void AddRange(IEnumerable<T> entities);
    void Remove(T entity);
}
