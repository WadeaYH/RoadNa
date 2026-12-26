using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Tests.Services;

/// <summary>The operations map only offers a role the pages it may open.</summary>
public class OpsMapPageTests
{
    private static string? Href(string role, string status, int? job = null) =>
        new OpsMapPage(new OpsMapData(RoadNa.Web.Services.Figures.MapPins.None, []), role, 1, DateTime.UnixEpoch).LinkFor(status, "RN-2026-0001", job)?.Href;

    [Theory]
    [InlineData("review")]
    [InlineData("waiting")]
    public void A_report_without_a_crew_opens_in_review_and_assign_for_every_role(string status)
    {
        foreach (var role in new[] { Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager })
            Assert.Equal("/admin/review-assign?q=RN-2026-0001", Href(role, status));
    }

    [Fact]
    public void The_reviewer_gets_no_link_to_pages_of_the_supervisor()
    {
        Assert.Null(Href(Statuses.AppUserRole.Reviewer, "progress"));
        Assert.Null(Href(Statuses.AppUserRole.Reviewer, "check"));
        Assert.Equal("/admin/sla-orders", Href(Statuses.AppUserRole.Supervisor, "progress"));
        Assert.Equal("/admin/check-work", Href(Statuses.AppUserRole.Manager, "check"));
        // The job itself is a page for all three; the check stays on Check work for those who may open it
        Assert.Equal("/admin/job/7", Href(Statuses.AppUserRole.Reviewer, "progress", 7));
        Assert.Equal("/admin/job/7", Href(Statuses.AppUserRole.Reviewer, "check", 7));
        Assert.Equal("/admin/job/7", Href(Statuses.AppUserRole.Manager, "progress", 7));
        Assert.Equal("/admin/check-work", Href(Statuses.AppUserRole.Supervisor, "check", 7));
        Assert.Equal("/admin/archive", Href(Statuses.AppUserRole.Reviewer, "fixed"));
    }
}
