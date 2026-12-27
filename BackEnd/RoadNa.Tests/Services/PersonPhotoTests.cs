using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Tests.Services;

/// <summary>Personal photos: who may see whose, and what is kept of a photo.</summary>
public class PersonPhotoTests : ServiceTest, IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "roadna-test-" + Guid.NewGuid().ToString("N"));
    private readonly UploadOptions uploads;

    public PersonPhotoTests() => uploads = new UploadOptions { RootPath = folder };

    void IDisposable.Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddSingleton<IPersonPhotoFiles>(new PersonPhotoFiles(Microsoft.Extensions.Options.Options.Create(uploads), new HostingEnvironment { ContentRootPath = folder }));
        services.AddScoped<IPersonPhotoService, PersonPhotoService>();
    }

    private static byte[] Square(int side, int? height = null, params byte[][] more) =>
        TestPhoto.Jpeg([.. more, TestPhoto.Part(0xC0, 8, (byte)((height ?? side) >> 8), (byte)(height ?? side), (byte)(side >> 8), (byte)side, 1, 1, 0x11, 0)]);
    private static MemoryStream Small => new(Square(PersonPhotoFiles.Small));
    private static MemoryStream Large => new(Square(PersonPhotoFiles.Large));

    private IPersonPhotoService As(AppUser person) => SignedIn(person).GetRequiredService<IPersonPhotoService>();
    private async Task GiveAsync(AppUser person) => Assert.True((await As(person).SetAsync(person.Id, Small, Large)).Succeeded);
    private static async Task<bool> SeesAsync(IPersonPhotoService viewer, AppUser person)
    {
        await using var photo = await viewer.OpenAsync(person.Id, large: false);
        Assert.Equal(photo is not null, await viewer.MarkAsync(person.Id) is not null);   // a page and the address always say the same
        return photo is not null;
    }

    [Fact]
    public async Task Colleagues_of_one_city_see_each_other_and_a_resident_sees_only_their_own()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        foreach (var person in new[] { w.Member, w.Resident, w.Manager }) await GiveAsync(person);

        foreach (var colleague in new[] { w.Member, w.Leader, w.Supervisor, w.Reviewer, w.Manager }) Assert.True(await SeesAsync(As(colleague), w.Member));
        Assert.False(await SeesAsync(As(w.Resident), w.Member));      // a resident asking for a crew member's photo: not found
        Assert.False(await SeesAsync(As(w.Resident), w.Manager));
        Assert.True(await SeesAsync(As(w.Resident), w.Resident));
        Assert.False(await SeesAsync(As(other.Resident), w.Resident));
        Assert.False(await SeesAsync(As(w.Manager), w.Resident));     // nobody else, also not the city
        Assert.False(await SeesAsync(As(other.Manager), w.Member));   // another city
        Assert.False(await SeesAsync(Get<IPersonPhotoService>(), w.Member));   // not signed in

        var boss = SignedIn(admin).GetRequiredService<IPersonPhotoService>();
        Assert.True(await SeesAsync(boss, w.Member));
        Assert.False(await SeesAsync(boss, w.Resident));
    }

    [Fact]
    public async Task A_photo_is_removed_by_its_owner_or_the_super_admin_and_is_gone_at_once()
    {
        var w = await SetUpWorldAsync();
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        await GiveAsync(w.Member);
        await GiveAsync(w.Leader);

        Assert.False((await As(w.Manager).RemoveAsync(w.Manager.Id, w.Member.Id)).Succeeded);
        Assert.True((await As(w.Member).RemoveAsync(w.Member.Id, w.Member.Id)).Succeeded);
        Assert.True((await SignedIn(admin).GetRequiredService<IPersonPhotoService>().RemoveAsync(admin.Id, w.Leader.Id)).Succeeded);

        Assert.False(await SeesAsync(As(w.Manager), w.Member));
        Assert.False(await SeesAsync(As(w.Manager), w.Leader));
        Assert.Empty(Directory.GetFiles(Path.Combine(folder, "people")));
        Assert.Equal(4, Directory.GetFiles(Path.Combine(folder, "people", "removed")).Length);
    }

    [Fact]
    public async Task The_photo_stays_when_the_account_is_turned_off()
    {
        var w = await SetUpWorldAsync();
        await GiveAsync(w.Member);
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Member.Id).IsActive = false);
        Assert.True(await SeesAsync(As(w.Leader), w.Member));
    }

    [Fact]
    public async Task Only_two_small_squares_without_a_place_are_kept()
    {
        var w = await SetUpWorldAsync();
        var place = TestPhoto.Part(0xE1, [.. "Exif\0\0GPS 32.55 35.84"u8]);
        Assert.True((await As(w.Member).SetAsync(w.Member.Id, new MemoryStream(Square(PersonPhotoFiles.Small, null, place)), new MemoryStream(Square(PersonPhotoFiles.Large, null, place)))).Succeeded);
        foreach (var file in Directory.GetFiles(Path.Combine(folder, "people"))) Assert.False(TestPhoto.Has(await File.ReadAllBytesAsync(file), "GPS"));

        async Task RefusedAsync(byte[] small, byte[] large) => Assert.False((await As(w.Member).SetAsync(w.Member.Id, new MemoryStream(small), new MemoryStream(large))).Succeeded);
        await RefusedAsync(Square(PersonPhotoFiles.Small), Square(4000));                                  // an original
        await RefusedAsync(Square(PersonPhotoFiles.Small), Square(PersonPhotoFiles.Large, 200));           // not a square
        await RefusedAsync(TestPhoto.Png(), Square(PersonPhotoFiles.Large));
        await RefusedAsync([], []);
        Assert.Equal(2, Directory.GetFiles(Path.Combine(folder, "people")).Length);                        // the photo from before stays
    }

    [Fact]
    public async Task The_address_of_report_photos_never_opens_a_personal_photo()
    {
        var w = await SetUpWorldAsync();
        await GiveAsync(w.Member);
        var name = Path.GetFileName(Directory.GetFiles(Path.Combine(folder, "people"))[0]);
        var storage = new PhotoStorage(Microsoft.Extensions.Options.Options.Create(uploads), new HostingEnvironment { ContentRootPath = folder });
        foreach (var guess in new[] { name, $"people/{name}", $@"people\{name}", $"..%2Fpeople%2F{name}", name[..32] + ".jpg" }) Assert.Null(storage.Open(guess));
    }
}
