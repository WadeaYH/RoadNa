using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting.Internal;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

/// <summary>The one optional picture of a vote question and of a volunteer ad.</summary>
public class PictureTests : ServiceTest
{
    private NewProposal Question() => new("Should we plant trees along Al-Nuzha street?", null, Clock.GetUtcNow().UtcDateTime.AddDays(7), ["Yes", "No"]);
    private NewAd Ad() => new(Statuses.VolunteerAdKind.Work, "Plant 30 trees", "School road", Clock.GetUtcNow().UtcDateTime.AddDays(3), 10);

    [Fact]
    public async Task A_vote_shows_its_picture_to_residents_and_works_without_one()
    {
        var w = await SetUpWorldAsync();
        var with = (await Get<IProposalService>().PublishAsync(w.Manager.Id, Question() with { PhotoUrl = "/uploads/street.jpg" })).Value.Id;
        var without = (await Get<IProposalService>().PublishAsync(w.Manager.Id, Question())).Value.Id;

        var board = await Get<IProposalBoardService>().GetBoardAsync(w.Resident.Id);

        Assert.Equal("/uploads/street.jpg", board.Single(p => p.Id == with).PhotoUrl);
        Assert.Null(board.Single(p => p.Id == without).PhotoUrl);
    }

    [Fact]
    public async Task An_ad_shows_its_picture_to_residents_of_every_city()
    {
        var home = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        var id = (await Get<IVolunteerAdService>().PostAsync(home.Manager.Id, Ad() with { PhotoUrl = "/uploads/school.jpg" })).Value.Id;

        Assert.Equal("/uploads/school.jpg", (await Get<IVolunteerBoardService>().GetResidentBoardAsync(other.Resident.Id))!.Ads.Single(a => a.Id == id).PhotoUrl);
        Assert.Equal("/uploads/school.jpg", (await Get<IVolunteerBoardService>().GetManagerBoardAsync(home.City.Id, new VolunteerPages())).Ads.Single(a => a.Ad.Id == id).Ad.PhotoUrl);
    }

    [Fact]
    public async Task A_refused_question_leaves_no_picture_behind_and_a_wrong_file_saves_no_question()
    {
        var w = await SetUpWorldAsync();
        var folder = Path.Combine(Path.GetTempPath(), "roadna-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var storage = new PhotoStorage(Microsoft.Extensions.Options.Options.Create(new UploadOptions { RootPath = folder }), new HostingEnvironment { ContentRootPath = folder });
            Task<Web.Services.Common.Result> Send(byte[] bytes, NewProposal question) => storage.AttachAsync(
                new FormFile(new MemoryStream(bytes), 0, bytes.Length, "photo", "a.jpg"),
                async url => await Get<IProposalService>().PublishAsync(w.Manager.Id, question with { PhotoUrl = url }), default);
            byte[] jpeg = TestPhoto.Jpeg();

            Assert.False((await Send(jpeg, Question() with { Options = ["Only one"] })).Succeeded);
            Assert.Empty(Directory.GetFiles(folder));
            Assert.False((await Send([1, 2, 3, 4], Question())).Succeeded);
            Assert.Empty(await Fresh().Proposals.Where(p => p.MunicipalityId == w.City.Id).ToListAsync());

            Assert.True((await Send(jpeg, Question())).Succeeded);
            var saved = await Fresh().Proposals.SingleAsync(p => p.MunicipalityId == w.City.Id);
            Assert.Equal(saved.PhotoUrl, "/uploads/" + Path.GetFileName(Assert.Single(Directory.GetFiles(folder))));
        }
        finally { Directory.Delete(folder, true); }
    }
}
