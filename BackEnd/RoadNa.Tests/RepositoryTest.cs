using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Tests;

/// <summary>
/// Base class for tests that use the real database. Every test runs inside one transaction that is rolled back
/// at the end, so tests leave nothing behind and cannot disturb each other.
/// Seed(...) writes rows with no city filter; As(...) opens the database "as" a signed-in person.
/// </summary>
[Collection(DatabaseCollection.Name)]
public abstract class RepositoryTest : IAsyncLifetime
{
    private readonly SqlConnection connection = new(TestDatabase.ConnectionString);
    private SqlTransaction transaction = null!;
    private int counter;

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        transaction = connection.BeginTransaction();
    }

    /// <summary>A test class can free its own things here before the transaction is rolled back.</summary>
    protected virtual Task DisposeAsyncCore() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await DisposeAsyncCore();
        await transaction.RollbackAsync();
        await connection.DisposeAsync();
    }

    /// <summary>A database context that belongs to the test's transaction. No user means no city filter.</summary>
    protected ApplicationDbContext As(ICurrentUser? user = null)
    {
        var db = new ApplicationDbContext(TestDatabase.Options(connection), user);
        db.Database.UseTransaction(transaction);
        return db;
    }

    protected ApplicationDbContext AsCity(int municipalityId) => As(new FakeCurrentUser(municipalityId, Statuses.AppUserRole.Manager));

    // ---- small builders: each one saves a row and returns it ----

    /// <summary>A city that is getting ready, or an open one with <paramref name="live"/>.</summary>
    protected async Task<Municipality> AddCityAsync(string code, bool live = false)
    {
        await using var db = As();
        var city = new Municipality { Code = code, Name = $"Test city {code}", Status = live ? Statuses.MunicipalityLive : Statuses.MunicipalitySetup };
        db.Municipalities.Add(city);
        await db.SaveChangesAsync();
        return city;
    }

    protected async Task<Category> AddCategoryAsync()
    {
        await using var db = As();
        var category = new Category { Name = $"Test category {++counter}-{Guid.NewGuid():N}"[..40] };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return category;
    }

    protected async Task<AppUser> AddUserAsync(Municipality? city, string role = Statuses.AppUserRole.Resident)
    {
        await using var db = As();
        var email = $"u{++counter}-{Guid.NewGuid():N}@roadna.test";
        var user = new AppUser
        {
            UserName = email, NormalizedUserName = email.ToUpperInvariant(),
            Email = email, NormalizedEmail = email.ToUpperInvariant(),
            FullName = "Test person", Role = role, MunicipalityId = city?.Id,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    protected async Task<Department> AddDepartmentAsync(Municipality city)
    {
        await using var db = As();
        var department = new Department { MunicipalityId = city.Id, Name = $"Test department {++counter}" };
        db.Departments.Add(department);
        await db.SaveChangesAsync();
        return department;
    }

    protected async Task<Report> AddReportAsync(Municipality city, AppUser reporter, Category category,
        string stage = Statuses.ReportStage.Review, string? reference = null,
        decimal lat = 32.5568m, decimal lng = 35.8469m, DateTime? createdAt = null)
    {
        await using var db = As();
        var report = new Report
        {
            Reference = reference ?? $"RN-1999-{++counter:0000}",
            MunicipalityId = city.Id, ReporterId = reporter.Id, CategoryId = category.Id,
            Title = "Pothole", Description = "A pothole on the road.",
            Lat = lat, Lng = lng,
            Priority = Statuses.ReportPriority.Medium, Stage = stage, Source = Statuses.ReportSource.Resident,
            CreatedAt = createdAt ?? DateTime.UtcNow,
        };
        db.Reports.Add(report);
        await db.SaveChangesAsync();
        return report;
    }

    protected async Task<Team> AddTeamAsync(Department department, AppUser leader, AppUser supervisor, string name = "Crew")
    {
        await using var db = As();
        var team = new Team { DepartmentId = department.Id, LeaderId = leader.Id, SupervisorId = supervisor.Id, Name = $"{name} {++counter}" };
        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return team;
    }

    protected async Task<WorkOrder> AddWorkOrderAsync(Report report, Team team, AppUser assignedBy, string status, string? code = null)
    {
        await using var db = As();
        var order = new WorkOrder
        {
            Code = code ?? $"WO-1999-{++counter:0000}",
            ReportId = report.Id, TeamId = team.Id, AssignedById = assignedBy.Id,
            Status = status, QueuePosition = (short)counter, DueAt = DateTime.UtcNow.AddDays(1),
        };
        db.WorkOrders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }
}
