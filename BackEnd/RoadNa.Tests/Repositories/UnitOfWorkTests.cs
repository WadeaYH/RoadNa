using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Repositories;

namespace RoadNa.Tests.Repositories;

/// <summary>This one cannot use the rolled-back test transaction (it tests transactions), so it cleans up after itself.</summary>
[Collection(DatabaseCollection.Name)]
public class UnitOfWorkTests
{
    [Fact]
    public async Task Work_that_throws_inside_a_transaction_is_undone()
    {
        const string code = "UW";
        await using var connection = new SqlConnection(TestDatabase.ConnectionString);
        await using var db = new ApplicationDbContext(TestDatabase.Options(connection));
        var unitOfWork = new UnitOfWork(db);
        await db.Municipalities.Where(m => m.Code == code).ExecuteDeleteAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.InTransactionAsync(async () =>
        {
            db.Municipalities.Add(new Municipality { Code = code, Name = "Rolled back" });
            await unitOfWork.SaveChangesAsync();
            Assert.True(await db.Municipalities.AnyAsync(m => m.Code == code)); // saved, but not committed yet
            throw new InvalidOperationException("something went wrong half way");
        }));

        db.ChangeTracker.Clear();
        Assert.False(await db.Municipalities.AnyAsync(m => m.Code == code));
    }

    [Fact]
    public async Task Work_that_finishes_inside_a_transaction_is_kept()
    {
        const string code = "UK";
        await using var connection = new SqlConnection(TestDatabase.ConnectionString);
        await using var db = new ApplicationDbContext(TestDatabase.Options(connection));
        var unitOfWork = new UnitOfWork(db);
        await db.Municipalities.Where(m => m.Code == code).ExecuteDeleteAsync();
        try
        {
            await unitOfWork.InTransactionAsync(async () =>
            {
                db.Municipalities.Add(new Municipality { Code = code, Name = "Kept" });
                await unitOfWork.SaveChangesAsync();
            });

            await using var fresh = new ApplicationDbContext(TestDatabase.Options(new SqlConnection(TestDatabase.ConnectionString)));
            Assert.True(await fresh.Municipalities.AnyAsync(m => m.Code == code));
        }
        finally
        {
            await db.Municipalities.Where(m => m.Code == code).ExecuteDeleteAsync();
        }
    }
}
