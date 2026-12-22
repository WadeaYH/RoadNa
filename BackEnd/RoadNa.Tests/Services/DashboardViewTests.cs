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
}
