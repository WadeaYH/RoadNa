using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

public class ReportServiceTests : ServiceTest
{
    private NewReport Valid(int? categoryId, params string[] flags) =>
        Spot("Deep pothole on Al-Nuzha street", "The hole is growing every week.", 32.5568m, 35.8469m, categoryId, flags: flags);

    [Fact]
    public async Task Create_saves_the_report_with_its_history_flags_photo_and_a_message()
    {
        var w = await SetUpWorldAsync();

        var result = await Get<IReportService>().CreateAsync(w.Resident.Id, Valid(w.Category.Id, "traffic", "school"));

        Assert.True(result.Succeeded, result.Error);
        await using var db = Fresh();
        var report = await db.Reports.SingleAsync(r => r.Id == result.Value.Id);
        Assert.Equal("RN-2098-0001", report.Reference);
        Assert.Equal(Statuses.ReportStage.Review, report.Stage);
        Assert.Equal(Statuses.ReportPriority.High, report.Priority); // near a school
        Assert.Equal(w.City.Id, report.MunicipalityId);
        Assert.Equal([Statuses.ReportEventEventType.Received], await db.ReportEvents.Where(e => e.ReportId == report.Id).Select(e => e.EventType).ToListAsync());
        Assert.Equal(2, await db.ReportFlags.CountAsync(f => f.ReportId == report.Id));
        Assert.Equal(1, await db.ReportPhotos.CountAsync(p => p.ReportId == report.Id));
        var messages = await db.Notifications.Where(n => n.ReportId == report.Id).ToListAsync();
        Assert.Equal(NotificationKinds.Received, messages.Single(n => n.UserId == w.Resident.Id).Kind);
        Assert.Equal(NotificationKinds.NewReport, messages.Single(n => n.UserId == w.Reviewer.Id).Kind);
    }

    [Fact]
    public async Task Create_numbers_reports_one_after_another()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IReportService>();

        await service.CreateAsync(w.Resident.Id, Valid(w.Category.Id));
        var second = await service.CreateAsync(w.Resident.Id, Valid(w.Category.Id));

        Assert.Equal("RN-2098-0002", second.Value.Reference);
    }

    [Fact]
    public async Task Create_suggests_the_category_from_the_words()
    {
        var w = await SetUpWorldAsync();
        await using (var db = Fresh())
        {
            (await db.Categories.SingleAsync(c => c.Id == w.Category.Id)).Keywords = "pothole,asphalt";
            await db.SaveChangesAsync();
        }

        var result = await Get<IReportService>().CreateAsync(w.Resident.Id, Valid(null));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(w.Category.Id, result.Value.CategoryId);
    }

    [Theory]
    [InlineData("ab", "Description", 32.5, 35.8, "title")]
    [InlineData("A good title here", "", 32.5, 35.8, "describe")]
    [InlineData("A good title here", "Description", 48.0, 2.3, "Jordan")]
    public async Task Create_refuses_bad_input(string title, string description, double lat, double lng, string errorContains)
    {
        var w = await SetUpWorldAsync();

        var result = await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, description, (decimal)lat, (decimal)lng, w.Category.Id));

        Assert.False(result.Succeeded);
        Assert.Contains(errorContains, result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_refuses_an_unknown_warning_and_a_missing_category()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IReportService>();

        Assert.False((await service.CreateAsync(w.Resident.Id, Valid(w.Category.Id, "volcano"))).Succeeded);
        Assert.False((await service.CreateAsync(w.Resident.Id, Valid(null))).Succeeded); // no keywords match, no category given
    }

    [Fact]
    public async Task A_person_without_a_city_cannot_report()
    {
        var w = await SetUpWorldAsync();
        var nobody = await AddUserAsync(null, Statuses.AppUserRole.Admin);

        Assert.False((await Get<IReportService>().CreateAsync(nobody.Id, Valid(w.Category.Id))).Succeeded);
    }

    [Fact]
    public async Task Edit_and_withdraw_work_only_for_the_owner_and_only_before_review()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IReportService>();
        var created = (await service.CreateAsync(w.Resident.Id, Valid(w.Category.Id))).Value;
        var stranger = await AddUserAsync(w.City);

        Assert.False((await service.EditAsync(created.Id, stranger.Id, "Changed title", "Changed")).Succeeded);
        Assert.True((await service.EditAsync(created.Id, w.Resident.Id, "Changed title", "Changed text")).Succeeded);
        Assert.True((await service.WithdrawAsync(created.Id, w.Resident.Id)).Succeeded);
        Assert.False((await service.EditAsync(created.Id, w.Resident.Id, "Changed again", "Again")).Succeeded);

        await using var db = Fresh();
        var report = await db.Reports.SingleAsync(r => r.Id == created.Id);
        Assert.Equal("Changed title", report.Title);
        Assert.Equal(Statuses.ReportStage.Withdrawn, report.Stage);
    }

    [Fact]
    public async Task Rate_works_once_and_only_for_a_fixed_report()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IReportService>();
        var report = (await service.CreateAsync(w.Resident.Id, Valid(w.Category.Id))).Value;

        Assert.False((await service.RateAsync(report.Id, w.Resident.Id, 5, null)).Succeeded); // not fixed yet

        await ChangeAsync(db => db.Reports.Single(r => r.Id == report.Id).Stage = Statuses.ReportStage.Closed);
        Assert.False((await service.RateAsync(report.Id, w.Resident.Id, 6, null)).Succeeded);
        Assert.True((await service.RateAsync(report.Id, w.Resident.Id, 4, "Good job")).Succeeded);
        Assert.False((await service.RateAsync(report.Id, w.Resident.Id, 5, null)).Succeeded);
    }

    [Fact]
    public async Task FindNearby_lists_open_reports_of_the_same_category_close_by()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IReportService>();
        var existing = (await service.CreateAsync(w.Resident.Id, Valid(w.Category.Id))).Value;

        var near = await service.FindNearbyAsync(w.Category.Id, 32.5569m, 35.8470m);
        var far = await service.FindNearbyAsync(w.Category.Id, 32.60m, 35.90m);

        Assert.Equal([existing.Id], near.Select(r => r.Id));
        Assert.Empty(far);
    }

    [Fact]
    public async Task Create_needs_a_photo_taken_at_the_problem()
    {
        var w = await SetUpWorldAsync();

        var result = await Get<IReportService>().CreateAsync(w.Resident.Id,
            Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id, photoUrls: []));

        Assert.False(result.Succeeded);
        Assert.Contains("photo", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_refuses_a_location_that_is_missing_vague_or_old()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IReportService>();
        var now = Clock.GetUtcNow().UtcDateTime;

        var noFix = Valid(w.Category.Id) with { LocationAccuracyMeters = null, LocationTakenAt = null };
        var vague = Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id, accuracy: 250);
        var old = Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id, takenAt: now.AddMinutes(-10));

        Assert.False((await service.CreateAsync(w.Resident.Id, noFix)).Succeeded);
        Assert.False((await service.CreateAsync(w.Resident.Id, vague)).Succeeded);
        Assert.False((await service.CreateAsync(w.Resident.Id, old)).Succeeded);
        Assert.True((await service.CreateAsync(w.Resident.Id, Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id, takenAt: now.AddMinutes(-2)))).Succeeded);
    }

    [Fact]
    public async Task Create_picks_the_nearest_area_of_the_city()
    {
        var w = await SetUpWorldAsync();
        int near, far;
        await using (var db = Fresh())
        {
            var a = new Area { MunicipalityId = w.City.Id, Name = "Al-Nuzha", CenterLat = 32.5570m, CenterLng = 35.8470m };
            var b = new Area { MunicipalityId = w.City.Id, Name = "Hakama", CenterLat = 32.6000m, CenterLng = 35.9000m };
            db.Areas.AddRange(a, b);
            await db.SaveChangesAsync();
            (near, far) = (a.Id, b.Id);
        }

        var result = await Get<IReportService>().CreateAsync(w.Resident.Id, Valid(w.Category.Id));

        Assert.True(result.Succeeded, result.Error);
        await using var check = Fresh();
        var report = await check.Reports.SingleAsync(r => r.Id == result.Value.Id);
        Assert.Equal(near, report.AreaId);
        Assert.NotEqual(far, report.AreaId);
        Assert.Equal("Near Al-Nuzha", report.Address);
    }

    [Fact]
    public async Task A_report_can_not_be_reopened_after_thirty_days()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        Clock.Advance(TimeSpan.FromDays(31));

        var result = await Get<IReportService>().ReopenAsync(reportId, w.Resident.Id, "The hole is back again.");

        Assert.False(result.Succeeded);
        Assert.Contains("30 days", result.Error);
    }

    [Fact]
    public async Task A_place_outside_the_border_is_refused_and_one_near_it_is_not()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => { var city = db.Municipalities.Single(m => m.Id == w.City.Id); city.Name = "Greater Irbid Municipality"; city.Boundary = Square(); });
        Task<Result<Report>> Send(decimal lng, int accuracy) => Get<IReportService>().CreateAsync(w.Resident.Id,
            Spot("Deep pothole on the road", "The hole is growing.", 32m, lng, w.Category.Id, accuracy: accuracy));

        Assert.True((await Send(36.05m, 12)).Succeeded);
        Assert.True((await Send(36.1005m, 60)).Succeeded);      // 47 m outside, but the phone is only sure to 60 m
        var refused = await Send(36.1005m, 20);
        Assert.Equal("This place is outside Greater Irbid. RoadNa is not open there yet.", refused.Error);
        Assert.Equal(2, await Fresh().Reports.CountAsync(r => r.MunicipalityId == w.City.Id));
    }

    [Fact]
    public async Task A_place_in_another_open_city_is_not_called_closed()
    {
        var w = await SetUpWorldAsync();
        var other = await AddCityAsync("TB", live: true);
        await ChangeAsync(db =>
        {
            db.Municipalities.Single(m => m.Id == w.City.Id).Boundary = Square();
            db.Municipalities.Single(m => m.Id == other.Id).Boundary = Square(lng: 36.5);
        });
        var refused = await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Deep pothole on the road", "The hole is growing.", 32m, 36.5m, w.Category.Id));
        Assert.Equal("This place is in Test city TB. For now you can only report in Test city TA.", refused.Error);
    }
}
