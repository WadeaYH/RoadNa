using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Tests.Services;

/// <summary>What the Community votes, Cities, Accounts and AI documents screens show. No database.</summary>
public class ManagementPagesTests
{
    private static readonly DateTime Now = new(2098, 3, 10, 9, 0, 0, DateTimeKind.Utc);

    private static ProposalCard Vote(int openedDaysAgo, double closesInDays) =>
        new(1, "Plant shade trees?", null, Now.AddDays(closesInDays), ProposalState.Open, [], null, null, null, Now.AddDays(-openedDaysAgo));

    [Theory]
    [InlineData(0.5, "last day")]
    [InlineData(1.2, "2 days left")]
    [InlineData(16, "16 days left")]
    public void An_open_vote_says_how_long_is_left(double days, string expected) => Assert.Equal(expected, CommunityText.TimeLeft(Vote(1, days), Now));

    [Theory]
    [InlineData(5, 5, 50)]
    [InlineData(3, -1, 100)]
    [InlineData(-1, 4, 0)]
    public void The_time_bar_of_a_vote_stays_between_0_and_100(int opened, double closes, int expected) => Assert.Equal(expected, CommunityText.TimePassed(Vote(opened, closes), Now));

    private static MunicipalityCard City(int id, string code, bool live, int approved = 0, int onTime = 0) =>
        new(id, code, $"Greater {code} Municipality", null, live, Now, "No manager yet", 0, 0, 0, null, null, 0, approved, onTime);

    [Fact]
    public void Cities_opens_on_the_working_city_and_puts_a_city_without_finished_jobs_last()
    {
        var page = new MunicipalitiesPage([City(1, "IR", true, 10, 8), City(2, "AM", true), City(3, "ZA", true, 4, 4), City(4, "KA", false), City(5, "XX", true, 2, 1)], WorkingIn: 3);

        Assert.Equal(3, page.Chosen!.Id);
        Assert.Equal([3, 1, 5, 2], page.ByOnTime.Select(c => c.Id));
        Assert.Equal([4], page.GettingReady.Select(c => c.Id));
        Assert.DoesNotContain(page.OnTheRoad, c => c.City.Id == 5);   // not on the drawing, still in the list
        Assert.Equal("IR", page.Cities[0].ShortName);
    }

    [Theory]
    [InlineData("Dashboard", "supervisor,manager,admin")]
    [InlineData("Team tasks", "team_member,team_leader,supervisor,manager,admin")]
    [InlineData("Crews", "supervisor,manager,admin")]
    [InlineData("People", "supervisor,manager,admin")]
    [InlineData("Vehicles", "supervisor,manager,admin")]
    [InlineData("Shifts", "supervisor,manager,admin")]
    [InlineData("Heat map", "manager,admin")]
    [InlineData("Volunteer work", "reviewer,supervisor,manager,admin")]
    [InlineData("Accounts and teams", "admin")]
    [InlineData("AI documents", "admin")]
    public void The_table_of_roles_shows_who_the_screen_really_lets_in(string screen, string roles) =>
        Assert.Equal(roles.Split(',').Order(), Assert.Single(AccountsPage.Screens, s => s.Name == screen).Roles.Order());

    [Theory]
    [InlineData("guide.PDF", "PDF")]
    [InlineData("prices.xlsx", "Excel")]
    [InlineData("notes.md", "Text file")]
    public void A_document_says_its_kind_in_plain_words(string file, string expected) => Assert.Equal(expected, AiDocumentsPage.KindText(file));
}
