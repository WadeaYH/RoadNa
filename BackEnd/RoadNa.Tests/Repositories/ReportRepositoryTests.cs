using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Tests.Repositories;

public class ReportRepositoryTests : RepositoryTest
{
    [Fact]
    public async Task NextReference_starts_at_0001_for_a_year_with_no_reports()
    {
        await using var db = As();
        Assert.Equal("RN-2098-0001", await new ReportRepository(db).NextReferenceAsync(2098));
    }

    [Fact]
    public async Task NextReference_continues_after_the_highest_number_of_every_city()
    {
        var a = await AddCityAsync("TA");
        var b = await AddCityAsync("TB");
        var user = await AddUserAsync(a);
        var category = await AddCategoryAsync();
        await AddReportAsync(a, user, category, reference: "RN-2097-0007");
        await AddReportAsync(b, user, category, reference: "RN-2097-0012");

        // Asked as a person from city A: the filter hides city B's 0012, but the number must still go on from it.
        await using var db = AsCity(a.Id);
        Assert.Equal("RN-2097-0013", await new ReportRepository(db).NextReferenceAsync(2097));
    }

    [Fact]
    public async Task ListForReporter_returns_only_that_persons_reports_newest_first()
    {
        var city = await AddCityAsync("TA");
        var me = await AddUserAsync(city);
        var other = await AddUserAsync(city);
        var category = await AddCategoryAsync();
        var old = await AddReportAsync(city, me, category, createdAt: DateTime.UtcNow.AddDays(-2));
        var recent = await AddReportAsync(city, me, category, createdAt: DateTime.UtcNow);
        await AddReportAsync(city, other, category);

        await using var db = As();
        var list = await new ReportRepository(db).ListForReporterAsync(me.Id);

        Assert.Equal([recent.Id, old.Id], list.Select(r => r.Id));
    }

    [Fact]
    public async Task ListByStage_returns_the_review_queue_oldest_first()
    {
        var city = await AddCityAsync("TA");
        var user = await AddUserAsync(city);
        var category = await AddCategoryAsync();
        var newer = await AddReportAsync(city, user, category, Statuses.ReportStage.Review, createdAt: DateTime.UtcNow);
        var older = await AddReportAsync(city, user, category, Statuses.ReportStage.Review, createdAt: DateTime.UtcNow.AddHours(-5));
        await AddReportAsync(city, user, category, Statuses.ReportStage.Closed);

        await using var db = AsCity(city.Id);
        var queue = await new ReportRepository(db).ListByStageAsync(Statuses.ReportStage.Review);

        Assert.Equal([older.Id, newer.Id], queue.Select(r => r.Id));
    }

    [Fact]
    public async Task CountByStage_counts_each_stage()
    {
        var city = await AddCityAsync("TA");
        var user = await AddUserAsync(city);
        var category = await AddCategoryAsync();
        await AddReportAsync(city, user, category, Statuses.ReportStage.Review);
        await AddReportAsync(city, user, category, Statuses.ReportStage.Review);
        await AddReportAsync(city, user, category, Statuses.ReportStage.Closed);

        await using var db = AsCity(city.Id);
        var counts = await new ReportRepository(db).CountByStageAsync();

        Assert.Equal(2, counts[Statuses.ReportStage.Review]);
        Assert.Equal(1, counts[Statuses.ReportStage.Closed]);
        Assert.False(counts.ContainsKey(Statuses.ReportStage.Waiting));
    }

    [Fact]
    public async Task GetWithDetails_is_not_lost_when_the_reporter_lives_in_another_city()
    {
        var city = await AddCityAsync("TA");
        var user = await AddUserAsync(await AddCityAsync("TB"));
        var category = await AddCategoryAsync();
        var report = await AddReportAsync(city, user, category);

        await using var db = AsCity(city.Id);
        var found = await new ReportRepository(db).GetWithDetailsAsync(report.Id);

        Assert.NotNull(found);
        Assert.Equal(category.Name, found.Category.Name);
        Assert.Equal((user.Id, city.Name), (found.ReporterId, found.Municipality.Name));
    }

    [Fact]
    public async Task FindNearbyOpen_finds_same_category_open_reports_within_the_distance()
    {
        var city = await AddCityAsync("TA");
        var user = await AddUserAsync(city);
        var pothole = await AddCategoryAsync();
        var lamp = await AddCategoryAsync();
        var near = await AddReportAsync(city, user, pothole, lat: 32.5570m, lng: 35.8470m);   // about 25 m away
        await AddReportAsync(city, user, pothole, lat: 32.5700m, lng: 35.8469m);              // about 1.5 km away
        await AddReportAsync(city, user, lamp, lat: 32.5569m, lng: 35.8469m);                 // near but another category
        await AddReportAsync(city, user, pothole, Statuses.ReportStage.Closed, lat: 32.5568m, lng: 35.8469m); // near but already closed

        await using var db = As();
        var found = await new ReportRepository(db).FindNearbyOpenAsync(pothole.Id, 32.5568m, 35.8469m, 100);

        Assert.Equal([near.Id], found.Select(r => r.Id));
    }
}
