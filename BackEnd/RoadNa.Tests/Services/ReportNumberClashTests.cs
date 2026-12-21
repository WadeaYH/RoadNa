using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Tests.Services;

/// <summary>
/// Two residents send at the same moment and both read the same "next" number. Here the race is played by a
/// repository that hands out an already used number once; the service must take the next one by itself.
/// </summary>
public class ReportNumberClashTests : ServiceTest
{
    private string? staleNumber;

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddScoped<IReportRepository>(sp =>
        {
            var real = new ReportRepository(sp.GetRequiredService<ApplicationDbContext>());
            var proxy = DispatchProxy.Create<IReportRepository, StaleNumberOnce>();
            ((StaleNumberOnce)(object)proxy).Setup(real, () => { var n = staleNumber; staleNumber = null; return n; });
            return proxy;
        });
    }

    [Fact]
    public async Task A_number_taken_at_the_same_moment_is_skipped_and_the_messages_quote_the_final_number()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IReportService>();
        var first = (await service.CreateAsync(w.Resident.Id, Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id))).Value;

        staleNumber = first.Reference; // the next resident reads the number the first one just took
        var second = await service.CreateAsync(w.Resident.Id, Spot("Broken drain cover near the mosque", "Cars hit it.", 32.5570m, 35.8471m, w.Category.Id));

        Assert.True(second.Succeeded, second.Error);
        Assert.Equal("RN-2098-0002", second.Value.Reference);
        await using var db = Fresh();
        Assert.Equal(2, await db.Reports.CountAsync(r => r.MunicipalityId == w.City.Id));
        var messages = await db.Notifications.Where(n => n.ReportId == second.Value.Id).Select(n => n.Body).ToListAsync();
        Assert.NotEmpty(messages);
        Assert.All(messages, body => Assert.Contains("RN-2098-0002", body));
    }

    /// <summary>Passes every call to the real repository, except one NextReferenceAsync that returns a used number.</summary>
    public class StaleNumberOnce : DispatchProxy
    {
        private IReportRepository real = null!;
        private Func<string?> takeStale = () => null;

        public void Setup(IReportRepository repository, Func<string?> stale) => (real, takeStale) = (repository, stale);

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == nameof(IReportRepository.NextReferenceAsync) && takeStale() is string used)
                return Task.FromResult(used);
            return method.Invoke(real, args);
        }
    }
}
