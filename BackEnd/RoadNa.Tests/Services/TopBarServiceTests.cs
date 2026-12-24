using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Tests.Services;

/// <summary>The small numbers of the top bar: each role gets its own, and a resident gets none.</summary>
public class TopBarServiceTests : ServiceTest
{
    // The signed-in person changes from test to test, so the service reads it through this
    private sealed class Person : ICurrentUser
    {
        public string? Role { get; set; }
        public int? UserId { get; set; }
        public int? MunicipalityId { get; set; }
        public bool IsSignedIn => Role is not null;
    }

    private readonly Person person = new();

    protected override void AddMoreServices(IServiceCollection services) => services.AddSingleton<ICurrentUser>(person);

    private async Task<Dictionary<string, string>> FiguresAsync(RoadNa.Web.Data.Entities.AppUser? who)
    {
        (person.Role, person.UserId, person.MunicipalityId) = (who?.Role, who?.Id, who?.MunicipalityId);
        return (await Get<ITopBarService>().GetAsync()).ToDictionary(f => f.Key, f => f.Value);
    }

    [Fact]
    public async Task Each_role_gets_its_own_numbers()
    {
        var w = await SetUpWorldAsync("BA");

        Assert.Equal(["to-review", "waiting", "sent-today"], (await FiguresAsync(w.Reviewer)).Keys);
        Assert.Equal(["to-check", "late", "crews-out"], (await FiguresAsync(w.Supervisor)).Keys.Take(3));
        Assert.Equal(["open", "crews-out", "free"], (await FiguresAsync(w.Manager)).Keys.Take(3));
        Assert.Empty(await FiguresAsync(w.Resident));
        Assert.Empty(await FiguresAsync(null));
    }

    [Fact]
    public void A_crew_gets_its_jobs_to_do_sent_back_and_waiting()
    {
        var figures = TopBarFigures.ForCrew(todo: 4, sentBack: 1, checking: 2);

        Assert.Equal(["to-do", "sent-back", "in-check"], figures.Select(f => f.Key));
        Assert.Equal(["4", "1", "2"], figures.Select(f => f.Value));
    }
}
