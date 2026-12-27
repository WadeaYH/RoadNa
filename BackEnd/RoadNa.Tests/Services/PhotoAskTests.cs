using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Tests.Services;

/// <summary>"Ask for a photo": who may, how often, what the resident reads, and what the reviewers see when the photo comes.</summary>
public class PhotoAskTests : ServiceTest
{
    private async Task<Report> NewAsync(World w, string title = "Hole by the school gate") =>
        (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, "It grows every day.", 32.55m, 35.85m, w.Category.Id))).Value;

    private Task<Web.Services.Common.Result<string>> AskAsync(Report r, AppUser by, string? reason = null) =>
        SignedIn(by).GetRequiredService<IPhotoAskService>().AskAsync(r.Id, by.Id, reason);

    private Task<List<Notification>> NotesAsync(int reportId, string kind) =>
        Fresh().Notifications.Where(n => n.ReportId == reportId && n.Kind == kind).ToListAsync();

    private async Task<ReviewItem> InQueueAsync(AppUser reviewer, int reportId) =>
        (await SignedIn(reviewer).GetRequiredService<IReviewBoardService>().GetAsync()).Items.Single(i => i.Report.Id == reportId);

    private Task<Web.Services.Common.Result> AddPhotoAsync(World w, int reportId, string url = "/uploads/new.jpg") =>
        SignedIn(w.Resident).GetRequiredService<IReportService>().AddPhotoAsync(reportId, w.Resident.Id, url);

    [Fact]
    public async Task Only_the_resident_who_sent_it_is_asked_and_every_reviewer_sees_it_on_both_pages()
    {
        var w = await SetUpWorldAsync();
        var second = await AddUserAsync(w.City, Statuses.AppUserRole.Reviewer);
        var neighbour = await AddUserAsync(w.City, Statuses.AppUserRole.Resident);
        var report = await NewAsync(w);
        await SignedIn(neighbour).GetRequiredService<IReportActivityService>().FollowAsync(report.Id, neighbour.Id);

        var asked = await AskAsync(report, w.Reviewer, "dark");

        Assert.StartsWith("Asked today, ", asked.Value);
        var note = Assert.Single(await NotesAsync(report.Id, NotificationKinds.PhotoAsked));
        Assert.Equal((w.Resident.Id, $"The city asks for another photo of {report.Reference}. The photo is too dark."), (note.UserId, note.Body));
        var item = await InQueueAsync(second, report.Id);
        Assert.Equal(new PhotoAskNote(asked.Value, CanAsk: false, New: null), item.PhotoAsk);
        var pin = (await SignedIn(second).GetRequiredService<ILiveMapService>().ListPinsAsync()).Items.Single(p => p.Id == report.Id);
        Assert.Equal(item.PhotoAsk, pin.PhotoAsk);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("close", " The photo is too close.")]
    [InlineData("street", " Please show the whole street.")]
    public async Task The_reason_is_one_of_the_list_or_none(string? reason, string says)
    {
        var w = await SetUpWorldAsync();
        var report = await NewAsync(w);
        Assert.False((await AskAsync(report, w.Reviewer, "Call me at home")).Succeeded);
        Assert.Empty(await NotesAsync(report.Id, NotificationKinds.PhotoAsked));

        Assert.True((await AskAsync(report, w.Reviewer, reason)).Succeeded);
        Assert.Equal($"The city asks for another photo of {report.Reference}.{says}", (await NotesAsync(report.Id, NotificationKinds.PhotoAsked)).Single().Body);
    }

    [Fact]
    public async Task Once_a_day_by_the_calendar_in_Jordan_for_all_reviewers_together()
    {
        var w = await SetUpWorldAsync();
        var second = await AddUserAsync(w.City, Statuses.AppUserRole.Reviewer);
        var report = await NewAsync(w);
        Assert.True((await AskAsync(report, w.Reviewer)).Succeeded);

        Assert.StartsWith("Asked today, ", (await AskAsync(report, second)).Error);
        Assert.Single(await NotesAsync(report.Id, NotificationKinds.PhotoAsked));

        await ChangeAsync(db => { foreach (var n in db.Notifications.Where(n => n.ReportId == report.Id)) n.CreatedAt = AmmanTime.DayStart(Clock.GetUtcNow().UtcDateTime).AddMinutes(-1); });
        Assert.True((await InQueueAsync(second, report.Id)).PhotoAsk!.CanAsk);
        Assert.True((await AskAsync(report, second)).Succeeded);
    }

    [Fact]
    public async Task Only_a_reviewer_of_that_city_and_only_while_it_is_to_review()
    {
        var w = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        var report = await NewAsync(w);
        foreach (var person in new[] { w.Manager, w.Supervisor, w.Leader, w.Resident, other.Reviewer })
            Assert.False((await AskAsync(report, person)).Succeeded);

        Assert.True((await Get<IReviewService>().AssignAsync(report.Id, w.Reviewer.Id)).Succeeded);
        Assert.Equal("This report was already reviewed, so its photos stay.", (await AskAsync(report, w.Reviewer)).Error);
        Assert.Empty(await NotesAsync(report.Id, NotificationKinds.PhotoAsked));
    }

    [Fact]
    public async Task The_first_new_photo_tells_every_reviewer_once_under_Needs_you_and_marks_the_queue()
    {
        var w = await SetUpWorldAsync();
        var second = await AddUserAsync(w.City, Statuses.AppUserRole.Reviewer);
        var report = await NewAsync(w);
        Assert.True((await AddPhotoAsync(w, report.Id, "/uploads/early.jpg")).Succeeded);
        Assert.Empty(await NotesAsync(report.Id, NotificationKinds.PhotoAdded));      // nobody asked for that one

        Assert.True((await AskAsync(report, w.Reviewer)).Succeeded);
        Assert.True((await AddPhotoAsync(w, report.Id, "/uploads/one.jpg")).Succeeded);
        Assert.True((await AddPhotoAsync(w, report.Id, "/uploads/two.jpg")).Succeeded);

        var told = await NotesAsync(report.Id, NotificationKinds.PhotoAdded);
        Assert.Equal(new[] { w.Reviewer.Id, second.Id }.Order(), told.Select(n => n.UserId).Order());
        Assert.StartsWith($"A new photo for {report.Reference}", told[0].Body);
        Assert.StartsWith("New photo today, ", (await InQueueAsync(second, report.Id)).PhotoAsk!.New);
        var messages = await SignedIn(second).GetRequiredService<INotificationService>().StaffPageAsync(second.Id, 1);
        Assert.Contains(told.Single(n => n.UserId == second.Id).Id, messages.Asking);

        Assert.True((await Get<IReviewService>().AssignAsync(report.Id, w.Reviewer.Id)).Succeeded);
        messages = await SignedIn(second).GetRequiredService<INotificationService>().StaffPageAsync(second.Id, 1);
        Assert.DoesNotContain(told.Single(n => n.UserId == second.Id).Id, messages.Asking);
    }

    [Fact]
    public async Task With_five_photos_the_message_says_that_one_must_be_replaced()
    {
        var w = await SetUpWorldAsync();
        var report = await NewAsync(w);
        while (await Fresh().ReportPhotos.CountAsync(p => p.ReportId == report.Id) < ReportService.MaxPhotos)
            Assert.True((await AddPhotoAsync(w, report.Id, $"/uploads/{Guid.NewGuid():N}.jpg")).Succeeded);

        Assert.True((await AskAsync(report, w.Reviewer, "close")).Succeeded);
        Assert.EndsWith("The photo is too close. Your report has 5 photos already, so one must be replaced.", (await NotesAsync(report.Id, NotificationKinds.PhotoAsked)).Single().Body);
    }

    [Fact]
    public async Task The_message_opens_the_photos_and_after_a_decision_nothing_breaks()
    {
        var w = await SetUpWorldAsync();
        var report = await NewAsync(w);
        Assert.True((await AskAsync(report, w.Reviewer, "street")).Succeeded);
        var row = NoteRow.From((await NotesAsync(report.Id, NotificationKinds.PhotoAsked)).Single());
        Assert.Equal(("The city asks for a photo", $"/resident/report-details/{report.Id}?photo=asked#report-photos"), (row.Title, row.Link));
        var details = SignedIn(w.Resident).GetRequiredService<IReportDetailsService>();
        Assert.Contains("whole street", (await details.GetAsync(report.Id, w.Resident.Id))!.PhotoAsked);

        // No answer: it waits in the queue as before.
        Assert.Equal(Statuses.ReportStage.Review, (await Fresh().Reports.SingleAsync(r => r.Id == report.Id)).Stage);

        Assert.True((await Get<IReviewService>().AssignAsync(report.Id, w.Reviewer.Id)).Succeeded);
        var after = (await SignedIn(w.Resident).GetRequiredService<IReportDetailsService>().GetAsync(report.Id, w.Resident.Id))!;
        Assert.False(after.CanChange);
        Assert.Equal(ReportPhotos.Decided, (await AddPhotoAsync(w, report.Id)).Error);
        Assert.Empty(await NotesAsync(report.Id, NotificationKinds.PhotoAdded));
    }

    [Fact]
    public async Task Only_the_person_who_sent_the_report_reads_the_question_on_it()
    {
        var w = await SetUpWorldAsync();
        var neighbour = await AddUserAsync(w.City, Statuses.AppUserRole.Resident);
        var report = await NewAsync(w);
        Assert.True((await AskAsync(report, w.Reviewer, "dark")).Succeeded);
        Assert.Null((await SignedIn(neighbour).GetRequiredService<IReportDetailsService>().GetAsync(report.Id, neighbour.Id))!.PhotoAsked);
    }

    // The deadline "More time" on the Live map counts from is the one on Deadlines, also after it moved.
    [Fact]
    public async Task A_job_with_a_crew_has_its_deadline_on_the_map()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        async Task<DateTime?> DueAsync() => (await SignedIn(w.Manager).GetRequiredService<ILiveMapService>().ListPinsAsync()).Items.Single(p => p.Id == reportId).DueAt;
        var first = await DueAsync();
        Assert.NotNull(first);
        Assert.True((await Get<Web.Services.Work.IEscalationService>().ExtendDeadlineAsync(orderId, w.Manager.Id, first.Value.AddHours(24), Statuses.DeadlineExtensionReason.Weather)).Succeeded);
        Assert.Equal(first.Value.AddHours(24), await DueAsync());
    }
}
