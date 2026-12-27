using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Controllers;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Live;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The live line: who hears what, when it is said, and whose connection closes.</summary>
public class LiveTests : ServiceTest
{
    private IJobMessageService Talk => Get<IJobMessageService>();
    private IUnitOfWork Unit => Get<IUnitOfWork>();
    private Task<int> LastAsync(int orderId) => Fresh().JobMessages.Where(m => m.WorkOrderId == orderId).MaxAsync(m => m.Id);

    // ---------- Who hears a job ----------
    [Fact]
    public async Task A_message_is_heard_by_the_crew_their_supervisor_and_the_reviewers_only()
    {
        var w = await SetUpWorldAsync("LA");
        await SetUpWorldAsync("LB");   // another city
        var (_, id) = await AssignedJobAsync(w);
        var second = await AddUserAsync(w.City, Statuses.AppUserRole.Reviewer);
        var off = await AddUserAsync(w.City, Statuses.AppUserRole.Reviewer);
        await ChangeAsync(db => db.AppUsers.Single(u => u.Id == off.Id).IsActive = false);
        var otherBoss = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        await AddTeamAsync(w.Department, await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader), otherBoss);   // another crew
        await AddUserAsync(w.City, Statuses.AppUserRole.Admin);
        Live.Clear();

        Assert.True((await Talk.SendAsync(id, w.Leader.Id, "The street is closed", "/uploads/a.jpg")).Succeeded);

        // Exactly these: no manager, no super admin, no resident, no other crew, no other city, nobody who was turned off
        int[] readers = [.. new[] { w.Leader.Id, w.Member.Id, w.Supervisor.Id, w.Reviewer.Id, second.Id }.Order()];
        Assert.Equal(id, Assert.Single(Live.Jobs).OrderId);
        Assert.Equal(readers, Live.Jobs[0].Readers);
        foreach (var person in readers) Assert.NotNull(await Talk.GetAsync(id, person));   // the same people as the page lets in

        Live.Clear();
        Assert.True((await Talk.RemovePhotoAsync(id, await LastAsync(id), w.Leader.Id)).Succeeded);
        Assert.Equal(readers, Assert.Single(Live.Jobs).Readers);
    }

    [Fact]
    public async Task Somebody_who_left_the_crew_hears_nothing_more()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        await Talk.SendAsync(id, w.Leader.Id, "One");
        Assert.Contains(w.Member.Id, Live.Jobs[^1].Readers);
        await ChangeAsync(db => db.TeamMembers.Remove(db.TeamMembers.Single(m => m.UserId == w.Member.Id)));
        await Talk.SendAsync(id, w.Leader.Id, "Two");
        Assert.DoesNotContain(w.Member.Id, Live.Jobs[^1].Readers);
    }

    [Fact]
    public async Task Read_by_is_told_once_and_only_for_a_message_of_somebody_else()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        await Talk.SendAsync(id, w.Leader.Id, "We are on it");
        var last = await LastAsync(id);
        Live.Clear();

        await Talk.MarkReadAsync(id, w.Leader.Id, last);        // my own message
        Assert.Empty(Live.Jobs);
        await Talk.MarkReadAsync(id, w.Supervisor.Id, last);
        Assert.Single(Live.Jobs);
        Assert.Contains(w.Supervisor.Id, Live.Bells);           // the bell in the other tabs goes off
        await Talk.MarkReadAsync(id, w.Supervisor.Id, last);    // again, from a second tab
        Assert.Single(Live.Jobs);
    }

    [Fact]
    public async Task A_message_that_was_refused_is_not_told()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        Live.Clear();
        Assert.False((await Talk.SendAsync(id, w.Manager.Id, "Hello")).Succeeded);
        Assert.False((await Talk.SendAsync(id, w.Leader.Id, " ")).Succeeded);
        Assert.Empty(Live.Jobs);
        Assert.Empty(Live.Bells);
    }

    // ---------- The bell ----------
    [Fact]
    public async Task The_bell_is_told_to_the_person_of_the_message_after_the_save()
    {
        var w = await SetUpWorldAsync();
        var saved = -1;
        Live.OnBell = () => saved = Fresh().Notifications.Count(n => n.UserId == w.Resident.Id);
        Live.Clear();
        Get<INotificationService>().Send(w.Resident.Id, null, NotificationKinds.NameAsked, "Please write your full name.");
        Assert.Empty(Live.Bells);
        await Unit.SaveChangesAsync();
        Assert.Equal([w.Resident.Id], Live.Bells);
        Assert.Equal(1, saved);

        // Reading them tells the other tabs; reading nothing tells nobody
        await Get<INotificationService>().MarkAllReadAsync(w.Resident.Id);
        Assert.Equal([w.Resident.Id, w.Resident.Id], Live.Bells);
        await Get<INotificationService>().MarkAllReadAsync(w.Resident.Id);
        Assert.Equal(2, Live.Bells.Count);
    }

    [Fact]
    public async Task Inside_a_lock_the_bell_waits_for_the_end_and_undone_work_tells_nobody()
    {
        var w = await SetUpWorldAsync();
        Live.Clear();
        void Send(string text) => Get<INotificationService>().Send(w.Resident.Id, null, NotificationKinds.NameAsked, text);

        await Unit.LockedAsync("live-test", async () =>
        {
            Send("One");
            await Unit.SaveChangesAsync();
            return await Unit.LockedAsync("live-test-inner", async () =>
            {
                Send("Two");
                await Unit.SaveChangesAsync();
                Assert.Empty(Live.Bells);
                return true;
            }) && Live.Bells.Count == 0 ? true : throw new InvalidOperationException("told too early");
        });
        Assert.Equal([w.Resident.Id], Live.Bells);   // two messages, one bell

        Live.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Unit.LockedAsync<bool>("live-test", async () =>
        {
            Send("Three");
            await Unit.SaveChangesAsync();
            throw new InvalidOperationException("half way");
        }));
        Assert.Empty(Live.Bells);
        await Unit.SaveChangesAsync();
        Assert.Empty(Live.Bells);
    }

    [Fact]
    public async Task The_number_is_the_one_of_the_notifications_page_and_only_my_own()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        await Talk.SendAsync(id, w.Leader.Id, "We need cones");
        foreach (var person in new[] { w.Supervisor, w.Reviewer, w.Resident, w.Leader })
        {
            var mine = await Fresh().Notifications.CountAsync(n => n.UserId == person.Id && !n.IsRead);
            var page = (await SignedIn(person).GetService<INotificationService>()!.StaffPageAsync(person.Id, 1)).Unread;
            var answer = await new LiveController(Get<INotificationService>(), new FakeCurrentUser(w.City.Id, person.Role, person.Id)).Count();
            Assert.Equal(page, mine);
            Assert.Equal($"{{ count = {mine} }}", ((Microsoft.AspNetCore.Mvc.JsonResult)answer).Value!.ToString());
        }
    }

    // ---------- What is said ----------
    [Fact]
    public void Several_new_things_become_one_piece_of_news_for_each_person()
    {
        var packed = LiveSignals.Pack([(1, 7), (1, null), (2, null), (1, 7), (1, 9), (1, null)]).ToDictionary(p => p.UserId, p => p.News);
        Assert.Equal(2, packed.Count);
        Assert.Equal([7, 9], packed[1].Jobs);
        Assert.True(packed[1].Bell);
        Assert.Empty(packed[2].Jobs);
        Assert.False(LiveSignals.Pack([(3, 7)]).Single().News.Bell);
    }

    [Fact]
    public void The_news_holds_no_words_and_a_browser_can_ask_for_nothing()
    {
        Assert.Equal(["Bell:Boolean", "Jobs:IReadOnlyCollection`1"], typeof(LiveNews).GetProperties().Select(p => $"{p.Name}:{p.PropertyType.Name}").Order());
        Assert.NotNull(typeof(LiveHub).GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(typeof(LiveController).GetCustomAttribute<AuthorizeAttribute>());
        // Only the two methods SignalR itself calls
        Assert.Equal(["OnConnectedAsync", "OnDisconnectedAsync"], typeof(LiveHub).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(m => m.Name).Order());
    }

    // ---------- Whose connection stays ----------
    [Fact]
    public async Task A_blocked_account_and_an_old_sign_in_lose_their_connection_and_the_others_keep_it()
    {
        var w = await SetUpWorldAsync();
        var lines = new LiveConnections();
        var door = new LiveDoor(Get<IStaffRepository>(), lines);
        var closed = new List<string>();
        await ChangeAsync(db => { foreach (var u in new[] { w.Leader, w.Member, w.Reviewer, w.Resident }) db.AppUsers.Single(x => x.Id == u.Id).SecurityStamp = $"now-{u.Id}"; });
        void Open(AppUser who, string name, string? stamp = null) => Assert.True(lines.Add(who.Id, name, stamp ?? $"now-{who.Id}", () => { closed.Add(name); lines.Remove(who.Id, name); }));
        Open(w.Leader, "leader phone");
        Open(w.Leader, "leader computer");
        Open(w.Member, "member new");
        Open(w.Member, "member old password", "before");
        Open(w.Reviewer, "reviewer");
        Open(w.Resident, "resident");

        await door.CheckAsync();
        Assert.Equal(["member old password"], closed);

        await ChangeAsync(db => { var u = db.AppUsers.Single(x => x.Id == w.Leader.Id); u.IsActive = false; u.SecurityStamp = "blocked"; });
        closed.Clear();
        await door.CheckAsync();
        Assert.Equal(["leader computer", "leader phone"], closed.Order());
        Assert.False(await door.IsOpenAsync(w.Leader.Id, "blocked"));   // and it cannot open a new one
        Assert.False(await door.IsOpenAsync(w.Member.Id, "before"));
        Assert.True(await door.IsOpenAsync(w.Resident.Id, $"now-{w.Resident.Id}"));

        closed.Clear();
        lines.Close(w.Resident.Id);   // signed out
        Assert.Equal(["resident"], closed);
    }

    [Fact]
    public void Connections_are_counted_for_each_person()
    {
        var lines = new LiveConnections();
        for (var i = 0; i < LiveConnections.MostForOnePerson; i++) Assert.True(lines.Add(1, $"a{i}", "s", () => { }));
        Assert.False(lines.Add(1, "one more", "s", () => { }));
        Assert.True(lines.Add(2, "b", "s", () => { }));
        lines.Remove(1, "a0");
        Assert.True(lines.Add(1, "one more", "s", () => { }));
        lines.Remove(2, "b");
        Assert.False(lines.IsHere(2));
        Assert.Equal([1], lines.People());
    }
}
