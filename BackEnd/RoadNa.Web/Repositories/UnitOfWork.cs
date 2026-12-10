using RoadNa.Web.Data;

namespace RoadNa.Web.Repositories;

/// <summary>
/// Saves the work of every repository in one go. A report, its first history line and the notification to the
/// resident are added through three repositories, then <see cref="SaveChangesAsync"/> writes all three or none.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync();

    /// <summary>Runs several saves as one: if the work throws, everything saved so far is undone.</summary>
    Task InTransactionAsync(Func<Task> work);
}

public sealed class UnitOfWork(ApplicationDbContext db) : IUnitOfWork
{
    public Task<int> SaveChangesAsync() => db.SaveChangesAsync();

    public async Task InTransactionAsync(Func<Task> work)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await work();
        await transaction.CommitAsync(); // leaving without this line (an exception) rolls everything back
    }
}
