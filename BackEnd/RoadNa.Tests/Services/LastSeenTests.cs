using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Tests.Services;

/// <summary>"Last seen" on Accounts: one day per person, written once a day, for staff and crews only.</summary>
public class LastSeenTests : ServiceTest
{
    private readonly SeenToday today = new();

    protected override void AddMoreServices(IServiceCollection services) => services.AddScoped<IStaffRepository, StaffRepository>();

    private LastSeen For(AppUser person) => new(new FakeCurrentUser(person.MunicipalityId, person.Role, person.Id), Get<IStaffRepository>(), today, Clock, NullLogger<LastSeen>.Instance);
    private Task<DateOnly?> DayAsync(AppUser person) => Fresh().Users.Where(u => u.Id == person.Id).Select(u => u.LastSeenOn).SingleAsync();

    [Fact]
    public async Task The_day_is_written_once_a_day_and_the_next_pages_ask_the_database_nothing()
    {
        var w = await SetUpWorldAsync();
        Clock.Advance(TimeSpan.FromHours(12.5));                                  // 20:30 UTC = 23:30 in Jordan, the 10th
        using (var sent = new CountCommands("last_seen_on"))
        {
            for (var page = 0; page < 5; page++) await For(w.Reviewer).MarkAsync();
            Assert.Equal(1, sent.Count);
        }
        Assert.Equal(new DateOnly(2098, 3, 10), await DayAsync(w.Reviewer));

        Clock.Advance(TimeSpan.FromHours(1));                                     // still the 10th in UTC, already the 11th in Jordan
        await For(w.Reviewer).MarkAsync();
        Assert.Equal(new DateOnly(2098, 3, 11), await DayAsync(w.Reviewer));
        Assert.Null(await DayAsync(w.Supervisor));                                // nobody else's
    }

    [Fact]
    public async Task A_resident_and_a_visitor_are_never_written_down()
    {
        var w = await SetUpWorldAsync();
        using var sent = new CountCommands("last_seen_on");
        await For(w.Resident).MarkAsync();
        await new LastSeen(new FakeCurrentUser(), Get<IStaffRepository>(), today, Clock, NullLogger<LastSeen>.Instance).MarkAsync();
        Assert.Equal(0, sent.Count);
        await Get<IStaffRepository>().MarkSeenAsync(w.Resident.Id, new DateOnly(2098, 3, 10));   // not even when asked directly
        Assert.Null(await DayAsync(w.Resident));
    }

    [Fact]
    public async Task An_older_day_never_comes_back_when_the_account_is_saved()
    {
        var w = await SetUpWorldAsync();
        var held = await Get<RoadNa.Web.Data.ApplicationDbContext>().Users.SingleAsync(u => u.Id == w.Leader.Id);   // loaded before the day is written
        await For(w.Leader).MarkAsync();
        await ChangeAsync(_ => { held.LastSeenOn = new DateOnly(2000, 1, 1); held.FullName = "New name"; });
        Assert.Equal(new DateOnly(2098, 3, 10), await DayAsync(w.Leader));
        await Get<IStaffRepository>().MarkSeenAsync(w.Leader.Id, new DateOnly(2098, 3, 1));
        Assert.Equal(new DateOnly(2098, 3, 10), await DayAsync(w.Leader));
    }

    [Theory]
    [InlineData("GET", "text/html,application/xhtml+xml,*/*;q=0.8", null, false, true)]     // a page
    [InlineData("GET", "text/html,*/*", "prefetch;prerender", false, false)]                 // the browser loads it ahead
    [InlineData("GET", "application/json", null, false, false)]                              // the maps, every 10 seconds
    [InlineData("GET", "*/*", null, false, false)]                                           // new messages, every few seconds
    [InlineData("POST", "*/*", null, false, true)]                                           // doing something
    [InlineData("POST", "*/*", null, true, false)]                                           // "these messages were read", sent by the page
    public void Only_opening_a_page_or_doing_something_counts(string method, string accept, string? purpose, bool byItself, bool counts)
    {
        var request = new DefaultHttpContext().Request;
        request.Method = method; request.Headers.Accept = accept;
        if (purpose is not null) request.Headers["Sec-Purpose"] = purpose;
        Assert.Equal(counts, LastSeenFilter.IsThePerson(request, byItself ? [new ByItselfAttribute()] : []));
    }

    [Fact]
    public void Reading_the_messages_of_a_job_is_marked_as_done_by_the_page()
    {
        foreach (var page in new[] { typeof(RoadNa.Web.Areas.Admin.Controllers.JobController), typeof(RoadNa.Web.Areas.Team.Controllers.TaskController) })
            Assert.NotNull(page.GetMethod("Read")!.GetCustomAttribute<ByItselfAttribute>());
    }

    [Theory]
    [InlineData("2098-03-10", "Today")]
    [InlineData("2098-03-09", "Yesterday")]
    [InlineData("2098-01-02", "2 Jan")]
    [InlineData("2097-12-12", "12 Dec 2097")]
    public void The_words_say_the_day(string day, string words) => Assert.Equal(words, AmmanTime.DayOnly(DateOnly.Parse(day), new DateTime(2098, 3, 10, 8, 0, 0, DateTimeKind.Utc)));
}
