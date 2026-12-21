using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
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

/// <summary>A save broke a unique index (another row already has that value). The database message names the index.</summary>
public sealed class DuplicateKeyException(string databaseMessage, Exception inner)
    : Exception($"A row with the same value already exists. {databaseMessage}", inner)
{
    /// <summary>True when the clash is on this index, e.g. "UQ_report_reference".</summary>
    public bool IsOn(string indexName) => Message.Contains($"'{indexName}'", StringComparison.OrdinalIgnoreCase);
}

public sealed class UnitOfWork(ApplicationDbContext db) : IUnitOfWork
{
    // SQL Server error numbers for "duplicate key": 2601 = unique index, 2627 = unique constraint.
    private static readonly int[] DuplicateKeyErrors = [2601, 2627];

    public async Task<int> SaveChangesAsync()
    {
        try
        {
            return await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && DuplicateKeyErrors.Contains(sql.Number))
        {
            // The message names the index ("... with unique index 'UQ_report_reference'"); services decide what to do.
            throw new DuplicateKeyException(sql.Message, ex);
        }
    }

    public async Task InTransactionAsync(Func<Task> work)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await work();
        await transaction.CommitAsync(); // leaving without this line (an exception) rolls everything back
    }
}
