using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Tests.Services;

public class PhotoStorageTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "roadna-test-" + Guid.NewGuid().ToString("N"));
    private readonly PhotoStorage storage;

    public PhotoStorageTests() =>
        storage = new PhotoStorage(Microsoft.Extensions.Options.Options.Create(new UploadOptions { RootPath = folder, MaxMb = 1 }), new HostingEnvironment { ContentRootPath = folder });

    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private static MemoryStream Jpeg(int size = 100) => new([0xFF, 0xD8, 0xFF, .. new byte[size]]);
    private static MemoryStream Png() => new([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0]);

    [Fact]
    public async Task A_real_photo_is_saved_under_a_random_name_and_can_be_opened()
    {
        var saved = await storage.SaveAsync(Jpeg(), "my pothole.JPEG");

        Assert.True(saved.Succeeded, saved.Error);
        Assert.Matches(@"^/uploads/[0-9a-f]{32}\.jpg$", saved.Value);
        var opened = storage.Open(saved.Value["/uploads/".Length..]);
        Assert.NotNull(opened);
        Assert.Equal("image/jpeg", opened!.Value.ContentType);
        opened.Value.Content.Dispose();
    }

    [Fact]
    public async Task Png_is_kept_as_png()
    {
        var saved = await storage.SaveAsync(Png(), "a.png");
        Assert.EndsWith(".png", saved.Value);
    }

    [Fact]
    public async Task Wrong_type_fake_image_empty_and_big_files_are_refused()
    {
        Assert.False((await storage.SaveAsync(Jpeg(), "virus.exe")).Succeeded);
        Assert.False((await storage.SaveAsync(new MemoryStream("<script>alert(1)</script>"u8.ToArray()), "fake.jpg")).Succeeded); // not really an image
        Assert.False((await storage.SaveAsync(new MemoryStream(), "empty.jpg")).Succeeded);
        Assert.False((await storage.SaveAsync(Jpeg(2 * 1024 * 1024), "big.jpg")).Succeeded);
    }

    [Theory]
    [InlineData("../secret.jpg")]
    [InlineData("sub/a.jpg")]
    [InlineData("a.jpg")]
    [InlineData("")]
    public void Names_we_did_not_create_cannot_be_opened(string name) => Assert.Null(storage.Open(name));

    [Fact]
    public async Task Delete_removes_the_file()
    {
        var saved = await storage.SaveAsync(Jpeg(), "a.jpg");
        storage.Delete([saved.Value]);
        Assert.Null(storage.Open(saved.Value["/uploads/".Length..]));
    }
}
