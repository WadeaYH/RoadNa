using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>"On time, last 6 months" on Deadlines: months of Jordan, the rule of the 30-day figure, and nothing made up for an empty month.</summary>
public class OnTimeMonthsTests : ServiceTest
{
    private async Task ApproveAsync(World w, decimal lat, double hours)
    {
        var (_, order) = await AssignedJobAsync(w, lat, $"Pothole at {lat}");
        await SubmitJobAsync(w, order, hours);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(order, w.Supervisor.Id, null)).Succeeded);
    }

    [Fact]
    public async Task Six_months_oldest_first_and_an_empty_month_has_no_percent()
    {
        var w = await SetUpWorldAsync(fixHours: 48);       // the test starts on 10 March 2098
        await ApproveAsync(w, 32.51m, 2);
        await ApproveAsync(w, 32.52m, 60);                  // late
        Clock.Advance(TimeSpan.FromDays(61));               // May
        await ApproveAsync(w, 32.53m, 2);

        var services = SignedIn(w.Manager).GetRequiredService<IDashboardService>();
        var months = await services.ListOnTimeMonthsAsync();

        Assert.Equal([12, 1, 2, 3, 4, 5], months.Select(m => AmmanTime.ToLocal(m.Start).Month));
        Assert.Equal([null, null, null, 50, null, 100], months.Select(m => m.Percent));
        Assert.Equal((2, 1), (months[3].Total, months[3].OnTime));
        Assert.Equal(100, (await services.GetFiguresAsync()).OnTimePercent);   // the 30-day figure follows the same rule
    }

    [Fact]
    public void A_month_starts_at_midnight_in_jordan()
    {
        // 1 May, 00:30 in Jordan is still 30 April in UTC
        var now = new DateTime(2026, 4, 30, 21, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 4, 30, 21, 0, 0), AmmanTime.MonthStart(now));
        Assert.Equal(new DateTime(2025, 11, 30, 21, 0, 0), AmmanTime.MonthStart(now, 5));
    }
}
