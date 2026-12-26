using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Controllers;
using RoadNa.Web.Infrastructure;
using CrewAi = RoadNa.Web.Areas.Team.Controllers.AiController;

namespace RoadNa.Tests.Services;

// Two pages that had nothing to show for some people now send them to the page that does.
public class SmallRedirectTests
{
    [Fact]
    public void The_super_admin_is_sent_from_the_crew_ai_page_to_the_staff_one()
    {
        var answer = new CrewAi(new FakeCurrentUser(role: Statuses.AppUserRole.Admin)).Index();
        Assert.Equal("/admin/ai", Assert.IsType<RedirectResult>(answer).Url);
    }

    [Theory]
    [InlineData(Statuses.AppUserRole.TeamMember)]
    [InlineData(Statuses.AppUserRole.TeamLeader)]
    public void A_crew_keeps_its_own_ai_page(string role) =>
        Assert.IsType<ViewResult>(new CrewAi(new FakeCurrentUser(role: role)).Index());

    [Theory]
    [InlineData(null, null)]
    [InlineData("a@b.test", null)]
    [InlineData("", "token")]
    public void Without_the_link_from_the_email_the_person_asks_for_one(string? email, string? token)
    {
        var answer = Account().ResetPassword(email, token);
        Assert.Equal("ForgotPassword", Assert.IsType<RedirectToActionResult>(answer).ActionName);
    }

    [Fact]
    public void With_the_link_the_form_opens() => Assert.IsType<ViewResult>(Account().ResetPassword("a@b.test", "token"));

    // These pages use none of the services, only the address.
    private static AccountController Account() =>
        (AccountController)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(AccountController));
}
