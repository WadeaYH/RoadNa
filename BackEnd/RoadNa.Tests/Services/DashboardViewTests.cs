using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Tests.Services;

/// <summary>Only the city's manager answers a supervisor, so only the manager gets the Decide button.</summary>
public class DashboardViewTests : ServiceTest
{
    [Theory]
    [InlineData(Statuses.AppUserRole.Manager, true)]
    [InlineData(Statuses.AppUserRole.Admin, false)]
    [InlineData(Statuses.AppUserRole.Supervisor, false)]
    public async Task Only_the_manager_may_decide(string role, bool decides)
    {
        var w = await SetUpWorldAsync();
        var view = new DashboardView(await Get<IOverviewService>().GetDashboardAsync(w.Manager.Id, 7), await Get<ITrendService>().GetAsync(),
            "Irbid", "", Clock.GetUtcNow().UtcDateTime, role);

        Assert.Equal(decides, view.CanDecide);
        Assert.Equal(decides, view.DecisionsLine.Length > 0);
        Assert.Equal(role == Statuses.AppUserRole.Admin, view.WhoDecidesNote.Contains("only the manager answers"));
    }

    [Theory]
    [InlineData(-10, 13)]    // late: before the "Now" line
    [InlineData(1, 41)]      // due in a minute: next to the line, not on it
    [InlineData(13, 41)]
    [InlineData(120, 56)]    // on the "+2 h" line
    [InlineData(240, 78)]    // on the "+4 h" line
    [InlineData(360, 100)]
    public async Task A_due_dot_never_sits_on_the_now_line(int minutes, double place)
    {
        var w = await SetUpWorldAsync();
        var now = Clock.GetUtcNow().UtcDateTime;
        var view = new DashboardView(await Get<IOverviewService>().GetDashboardAsync(w.Manager.Id, 7), await Get<ITrendService>().GetAsync(),
            "Irbid", "", now, Statuses.AppUserRole.Manager);

        Assert.Equal(place, double.Parse(view.DuePlace(now.AddMinutes(minutes)), System.Globalization.CultureInfo.InvariantCulture), 1);
    }
}
