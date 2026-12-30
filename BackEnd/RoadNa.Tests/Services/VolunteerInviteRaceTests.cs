using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

/// <summary>
/// Two people at the same moment, each on their own connection, as on the real site. A rolled-back transaction cannot show that,
/// so these rows are really saved, in two cities of their own that are deleted before and after.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class VolunteerInviteRaceTests : IAsyncLifetime
{
    private static readonly string[] Codes = ["ZQA", "ZQB"];
    private const int Rounds = 6;
    private ServiceProvider provider = null!;

    public async Task InitializeAsync()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        services.AddScoped(_ => new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(TestDatabase.ConnectionString, sql => sql.UseNetTopologySuite()).Options, null));
        new RepositoryModule().Register(services, configuration);
        new ServiceModule().Register(services, configuration);
        services.AddSingleton<RoadNa.Web.Services.Ai.IAiClient>(new FakeAiClient());
        services.AddSingleton<ICurrentUser>(new FakeCurrentUser());
        services.AddSingleton<RoadNa.Web.Services.Uploads.IPhotoStorage>(new FakePhotoStorage());
        services.AddSingleton<RoadNa.Web.Services.Live.ILiveSignals>(new FakeLiveSignals());
        provider = services.BuildServiceProvider();
        await CleanAsync();
    }

    public async Task DisposeAsync() { await CleanAsync(); await provider.DisposeAsync(); }

    /// <summary>One request: its own scope, its own connection.</summary>
    private async Task<T> RequestAsync<T>(Func<IServiceProvider, Task<T>> work) { await using var scope = provider.CreateAsyncScope(); return await work(scope.ServiceProvider); }

    private Task CleanAsync() => RequestAsync(async s =>
    {
        var db = s.GetRequiredService<ApplicationDbContext>();
        var cities = db.Municipalities.Where(m => Codes.Contains(m.Code)).Select(m => m.Id);
        var people = db.Users.Where(u => cities.Contains(u.MunicipalityId!.Value)).Select(u => u.Id);
        await db.Notifications.Where(n => people.Contains(n.UserId)).ExecuteDeleteAsync();
        await db.VolunteerApplications.Where(a => cities.Contains(a.Ad.MunicipalityId)).ExecuteDeleteAsync();
        await db.VolunteerAds.Where(a => cities.Contains(a.MunicipalityId)).ExecuteDeleteAsync();
        await db.VolunteerProfileCities.Where(c => people.Contains(c.UserId)).ExecuteDeleteAsync();
        await db.VolunteerProfiles.Where(p => people.Contains(p.UserId)).ExecuteDeleteAsync();
        await db.VolunteerSignatures.Where(p => people.Contains(p.UserId)).ExecuteDeleteAsync();
        await db.VolunteerPolicies.Where(p => cities.Contains(p.MunicipalityId)).ExecuteDeleteAsync();
        await db.Users.Where(u => cities.Contains(u.MunicipalityId!.Value)).ExecuteDeleteAsync();
        await db.Municipalities.Where(m => Codes.Contains(m.Code)).ExecuteDeleteAsync();
        return true;
    });

    private Task<(int City, int Manager)> CityAsync(string code) => RequestAsync(async s =>
    {
        var db = s.GetRequiredService<ApplicationDbContext>();
        var city = new Municipality { Code = code, Name = $"Test city {code}", Status = Statuses.MunicipalityStatus.Live };
        db.Municipalities.Add(city);
        await db.SaveChangesAsync();
        var manager = Person(city.Id, Statuses.AppUserRole.Manager);
        db.Users.Add(manager);
        await db.SaveChangesAsync();
        Assert.True((await s.GetRequiredService<IVolunteerPolicyService>().PublishAsync(manager.Id, "Volunteers work unpaid and follow the crew leader.", null)).Succeeded);
        return (city.Id, manager.Id);
    });

    private static AppUser Person(int city, string role)
    {
        var email = $"{Guid.NewGuid():N}@roadna.test";
        return new AppUser { UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant(), FullName = "Test person", Role = role, MunicipalityId = city, IsActive = true };
    }

    private Task<int> VolunteerAsync(int home, params int[] cities) => RequestAsync(async s =>
    {
        var db = s.GetRequiredService<ApplicationDbContext>();
        var person = Person(home, Statuses.AppUserRole.Resident);
        db.Users.Add(person);
        await db.SaveChangesAsync();
        Assert.True((await s.GetRequiredService<IVolunteerPolicyService>().SignAsync(person.Id, "Test person", null)).Succeeded);
        Assert.True((await s.GetRequiredService<IVolunteerProfileService>().SaveAsync(person.Id, new ProfileInput(true, false, null, [], cities))).Succeeded);
        return person.Id;
    });

    private Task<int> AdAsync(int manager, int spots) => RequestAsync(async s =>
        (await s.GetRequiredService<IVolunteerAdService>().PostAsync(manager, new NewAd("work", "Plant olive trees", "University Street", DateTime.UtcNow.AddDays(5), spots))).Value.Id);

    private Task<Result<InvitesSent>> InviteAsync(int manager, int ad, int user) => RequestAsync(s => s.GetRequiredService<IVolunteerInviteService>().InviteAsync(manager, ad, user));

    [Fact]
    public async Task Two_people_who_say_yes_at_the_same_second_do_not_share_the_last_place()
    {
        var (city, manager) = await CityAsync(Codes[0]);
        int[] people = [await VolunteerAsync(city, city), await VolunteerAsync(city, city)];
        for (var round = 0; round < Rounds; round++)
        {
            var ad = await AdAsync(manager, 1);
            foreach (var person in people) Assert.True((await InviteAsync(manager, ad, person)).Succeeded);
            var rows = await RequestAsync(s => s.GetRequiredService<ApplicationDbContext>().VolunteerApplications.Where(a => a.AdId == ad).ToListAsync());

            var answers = await Task.WhenAll(rows.Select(r => Task.Run(() => RequestAsync(s => s.GetRequiredService<IVolunteerInviteService>().AnswerAsync(r.Id, r.UserId, true)))));

            Assert.Single(answers, a => a.Succeeded);
            Assert.Equal(InviteRules.Full, answers.Single(a => !a.Succeeded).Error);
            var after = await RequestAsync(s => s.GetRequiredService<ApplicationDbContext>().VolunteerApplications.Where(a => a.AdId == ad).Select(a => a.Status).Order().ToListAsync());
            Assert.Equal([Statuses.VolunteerApplicationStatus.Accepted, Statuses.VolunteerApplicationStatus.Ended], after);
        }
    }

    [Fact]
    public async Task Two_managers_at_the_same_moment_do_not_make_four_questions()
    {
        var (a, b) = (await CityAsync(Codes[0]), await CityAsync(Codes[1]));
        for (var round = 0; round < Rounds; round++)
        {
            var person = await VolunteerAsync(a.City, a.City, b.City);
            foreach (var manager in new[] { a.Manager, b.Manager }) Assert.True((await InviteAsync(manager, await AdAsync(manager, 5), person)).Succeeded);
            var (first, second) = (await AdAsync(a.Manager, 5), await AdAsync(b.Manager, 5));

            var sent = await Task.WhenAll(Task.Run(() => InviteAsync(a.Manager, first, person)), Task.Run(() => InviteAsync(b.Manager, second, person)));

            Assert.Single(sent, s => s.Succeeded);
            Assert.Equal(InviteRules.Busy, sent.Single(s => !s.Succeeded).Error);
            Assert.Equal(3, await RequestAsync(s => s.GetRequiredService<ApplicationDbContext>().VolunteerApplications.CountAsync(x => x.UserId == person)));
        }
    }
}
