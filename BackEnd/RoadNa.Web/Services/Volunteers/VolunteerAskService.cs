using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>What the manager asks for: one open report, the help, one day and the hours (minutes after midnight, Jordan time).</summary>
public sealed record AskInput(int? ReportId, string? What, DateOnly? Day, int? FromMinute, int? ToMinute);

/// <summary>
/// The city asks one volunteer for one report, and only the volunteer decides. It is a row of volunteer_offer that starts as "asked".
/// After a yes the crew sees the person in "Volunteers on this report"; after a no, or no answer, the crew sees nothing.
/// The volunteer never sees who reported it, a crew name, or when the repair will be done.
/// </summary>
public interface IVolunteerAskService
{
    Task<Result<VolunteerOffer>> AskAsync(int managerId, int userId, AskInput input);
    Task<Result> AnswerAsync(int offerId, int userId, bool yes);
    /// <summary>Only while there is no answer.</summary>
    Task<Result> TakeBackAsync(int offerId, int managerId);
}

public sealed class VolunteerAskService(
    IRepository<VolunteerOffer> offers,
    IVolunteerRepository volunteers,
    IVolunteerProfileService profiles,
    IReportRepository reports,
    IRepository<AppUser> users,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IVolunteerAskService
{
    private const string Over = "This question is not open any more.";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<Result<VolunteerOffer>> AskAsync(int managerId, int userId, AskInput input) => AloneAsync(userId, async () =>
    {
        static Result<VolunteerOffer> Fail(string error) => Result<VolunteerOffer>.Fail(error);
        if (input.ReportId is not int reportId) return Fail("Choose the report.");
        var report = await reports.FindAsync(reportId);
        if (report is null || !CityManagers.Manages(await users.FindAsync(managerId), report.MunicipalityId)) return Fail("Only the manager of the city can ask for its reports.");
        if (!Statuses.OpenReportStages.Contains(report.Stage)) return Fail("That report is finished, so it cannot get volunteers. Choose another one.");

        var person = (await profiles.ListForCityAsync(report.MunicipalityId)).FirstOrDefault(v => v.UserId == userId);
        if (person is null or { Available: false }) return Fail("This person is not available for your city now.");
        if (person.FromOtherCity) return Fail("You can ask only volunteers of your own city.");
        if (person is { HasProfile: true, CanWork: false }) return Fail("This person only lends things, so you cannot ask them for work.");

        var what = input.What?.Trim() ?? "";
        if (what.Length is < 5 or > 400) return Fail("Say what help you need (5 to 400 characters).");
        if (input.Day is not DateOnly day) return Fail("Choose the day.");
        if (input.FromMinute is null || input.ToMinute is null) return Fail("Choose from when until when.");
        var now = Now;
        var made = FreeTimes.Make([new FreeTimeInput(Kind: Statuses.FreeTimeKind.Dates, Dates: [day], FromMinute: input.FromMinute, ToMinute: input.ToMinute)], [], now);
        if (!made.Succeeded) return Fail(made.Error);
        if (day == AmmanTime.Today(now) && input.FromMinute <= AmmanTime.ToLocal(now).TimeOfDay.TotalMinutes) return Fail("This time has started already. Choose a later one.");

        switch (await volunteers.AskBeforeAsync(userId, reportId, now))
        {
            case Statuses.VolunteerOfferStatus.Asked: return Fail("You already asked them for this report. They did not answer yet.");
            case Statuses.VolunteerOfferStatus.Declined: return Fail("They said no for this report, so you cannot ask them again.");
        }
        if ((await volunteers.ListReportHelpersAsync(reportId)).Any(h => h.UserId == userId)) return Fail("They already help with this report.");
        if ((await volunteers.CountOpenQuestionsAsync([userId], now)).GetValueOrDefault(userId) >= InviteRules.MostOpenQuestions) return Fail(InviteRules.Busy);

        var ask = new VolunteerOffer
        {
            UserId = userId, MunicipalityId = report.MunicipalityId, Kind = Statuses.VolunteerOfferKind.Work, What = what, ReportId = reportId,
            Status = Statuses.VolunteerOfferStatus.Asked, DecidedById = managerId, CreatedAt = now, FreeTimes = made.Value,
        };
        offers.Add(ask);
        // Without the report itself: a message that carries one would open the page of another person's report.
        notifications.Send(userId, null, NotificationKinds.VolunteerAsked, $"Can you help with \"{report.Title}\"? {FreeTimes.Words(made.Value[0], AmmanTime.Today(now))}. Say yes or no.", "on the Volunteer page");
        await unitOfWork.SaveChangesAsync();
        return Result<VolunteerOffer>.Ok(ask);
    }, Result<VolunteerOffer>.Fail);

    public Task<Result> AnswerAsync(int offerId, int userId, bool yes) => AloneAsync(userId, async () =>
    {
        var ask = await offers.FindAsync(offerId);
        if (ask is null || ask.UserId != userId || !ask.FromCity) return Result.Fail("We could not find this question.");
        if (ask.Status != Statuses.VolunteerOfferStatus.Asked) return Result.Fail("You already answered this.");
        if (!await volunteers.IsAskOpenAsync(offerId, Now)) return Result.Fail(Over);
        var person = (await users.FindAsync(userId))!;
        if (yes && !person.VolunteerAvailable) return Result.Fail("Read and sign the volunteer rules first.");

        var askedBy = ask.DecidedById;
        ask.Status = yes ? Statuses.VolunteerOfferStatus.Accepted : Statuses.VolunteerOfferStatus.Declined;
        ask.DecidedById = userId;
        ask.DecidedAt = Now;
        var title = (await reports.FindAsync(ask.ReportId!.Value))!.Title;
        // The manager who asked hears it. When that account is off, the managers the city has now.
        var asker = await users.ListAsync(u => u.Id == askedBy && u.IsActive);
        foreach (var manager in asker.Count > 0 ? asker : await users.ListAsync(u => u.MunicipalityId == ask.MunicipalityId && u.Role == Statuses.AppUserRole.Manager && u.IsActive))
            notifications.Send(manager.Id, null, NotificationKinds.VolunteerAnswered, $"{person.FullName} said {(yes ? "yes" : "no")} to help with \"{title}\".", "on the Volunteer work page");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }, Result.Fail);

    public async Task<Result> TakeBackAsync(int offerId, int managerId)
    {
        if (await offers.FirstOrDefaultAsync(o => o.Id == offerId) is not { FromCity: true, UserId: var userId }) return Result.Fail("We could not find this question.");
        return await AloneAsync(userId, async () =>
        {
            var ask = (await offers.FindAsync(offerId))!;
            if (!CityManagers.Manages(await users.FindAsync(managerId), ask.MunicipalityId)) return Result.Fail("Only the manager of the city can take a question back.");
            if (ask.Status != Statuses.VolunteerOfferStatus.Asked) return Result.Fail("They answered already. Load the page again.");
            if (!await volunteers.IsAskOpenAsync(offerId, Now)) return Result.Fail(Over);
            ask.Status = Statuses.VolunteerOfferStatus.Withdrawn;
            ask.DecidedAt = Now;
            var title = (await reports.FindAsync(ask.ReportId!.Value))!.Title;
            notifications.Send(userId, null, NotificationKinds.VolunteerAskEnded, $"You do not need to answer for \"{title}\" any more. Thank you.");
            await unitOfWork.SaveChangesAsync();
            return Result.Ok();
        }, Result.Fail);
    }

    /// <summary>Everybody who asks this person something waits here, also for an ad and also from another city: so four questions never pass the limit of three.</summary>
    public static string Lock(int userId) => $"volunteer-ask-{userId}";

    // One at a time for each volunteer: two questions, two answers, or an answer while the city takes the question back.
    private async Task<T> AloneAsync<T>(int userId, Func<Task<T>> work, Func<string, T> fail)
    {
        try { return await unitOfWork.LockedAsync(Lock(userId), work); }
        catch (BusyException) { return fail("Please try again in a moment."); }
    }
}
