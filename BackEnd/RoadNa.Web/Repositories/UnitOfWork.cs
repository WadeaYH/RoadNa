using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Services.Live;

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

    /// <summary>Runs the work while nobody else runs work under the same name (a lock in the database, held until the
    /// transaction ends), so a rule that was just checked cannot be broken by someone saving at the same moment.</summary>
    Task<T> LockedAsync<T>(string name, Func<Task<T>> work);
}

/// <summary>Someone else held the lock for too long.</summary>
public sealed class BusyException : Exception;

/// <summary>A save broke a unique index (another row already has that value). The database message names the index.</summary>
public sealed class DuplicateKeyException(string databaseMessage, Exception inner)
    : Exception($"A row with the same value already exists. {databaseMessage}", inner)
{
    /// <summary>True when the clash is on this index, e.g. "UQ_report_reference".</summary>
    public bool IsOn(string indexName) => Message.Contains($"'{indexName}'", StringComparison.OrdinalIgnoreCase);
}

public sealed class UnitOfWork(ApplicationDbContext db, ILiveSignals? live = null) : IUnitOfWork
{
    // The live bell: whose messages changed. They are told once everything is saved for good, so nobody hears of work that was undone.
    private readonly HashSet<int> bells = [];
    private int inside;

    // SQL Server error numbers for "duplicate key": 2601 = unique index, 2627 = unique constraint.
    private static readonly int[] DuplicateKeyErrors = [2601, 2627];

    public async Task<int> SaveChangesAsync()
    {
        var changed = live is null ? [] : db.ChangeTracker.Entries<Notification>().Where(ChangesTheBell).Select(e => e.Entity.UserId).ToList();
        try
        {
            var saved = await db.SaveChangesAsync();
            bells.UnionWith(changed);
            if (inside == 0) TellBells();
            return saved;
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
        await InsideAsync(async () =>
        {
            await work();
            await transaction.CommitAsync(); // leaving without this line (an exception) rolls everything back
            return true;
        });
    }

    // The bells wait until the outermost piece of work is done. Work that failed tells nobody.
    private async Task<T> InsideAsync<T>(Func<Task<T>> work)
    {
        inside++;
        var done = false;
        try
        {
            var result = await work();
            done = true;
            return result;
        }
        finally
        {
            inside--;
            if (!done) bells.Clear();
            else if (inside == 0) TellBells();
        }
    }

    private void TellBells()
    {
        if (bells.Count > 0) live?.Bell([.. bells]);
        bells.Clear();
    }

    private static bool ChangesTheBell(EntityEntry<Notification> note) =>
        note.State is EntityState.Added or EntityState.Deleted || (note.State == EntityState.Modified && note.Property(n => n.IsRead).IsModified);

    public async Task<T> LockedAsync<T>(string name, Func<Task<T>> work)
    {
        // The tests run inside their own transaction; then the lock joins it.
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync() : null;
        try
        {
            await db.Database.ExecuteSqlAsync($"DECLARE @r int; EXEC @r = sp_getapplock @Resource = {name}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 51000, 'busy', 1;");
        }
        catch (SqlException ex) when (ex.Number == 51000)
        {
            throw new BusyException();
        }
        return await InsideAsync(async () =>
        {
            var result = await work();
            if (transaction is not null) await transaction.CommitAsync();
            return result;
        });
    }
}
