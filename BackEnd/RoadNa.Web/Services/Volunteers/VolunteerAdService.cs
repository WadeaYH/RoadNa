using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Volunteers;

public sealed record NewAd(string Kind, string Title, string Place, DateTime StartsAt, int Spots, string? Details = null, DateTime? EndsAt = null, int? ReportId = null,
    string? PhotoUrl = null);

/// <summary>
/// Help a city asks for. Every city's ads are visible to residents of every city; the city that posted an ad
/// accepts or declines the people who apply. Volunteering never involves money.
/// </summary>
public interface IVolunteerAdService
{
    Task<Result<VolunteerAd>> PostAsync(int managerId, NewAd request);
    Task<List<VolunteerAd>> ListOpenAsync();
    Task<Result> CloseAsync(int adId, int managerId);
    /// <summary>Puts another picture on an open ad, or (null) none. The value is the old picture.</summary>
    Task<Result<string?>> SetPictureAsync(int adId, int managerId, string? photoUrl);
    Task<int> SpotsLeftAsync(int adId);
    Task<Result<VolunteerApplication>> ApplyAsync(int userId, int adId, string? note);
    Task<Result> AcceptAsync(int applicationId, int managerId);
    Task<Result> DeclineAsync(int applicationId, int managerId);
    Task<Result> WithdrawAsync(int applicationId, int userId);
    /// <summary>After the job: the hours the person gave, the items they brought, or both.</summary>
    Task<Result> RecordHelpAsync(int applicationId, int managerId, decimal? hours, string? items = null);
}

public sealed class VolunteerAdService(
    IVolunteerRepository ads,
    IReportRepository reports,
    IRepository<VolunteerApplication> applications,
    IRepository<AppUser> users,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock, ICurrentUser current) : IVolunteerAdService
{
    public async Task<Result<VolunteerAd>> PostAsync(int managerId, NewAd request)
    {
        var manager = await users.FindAsync(managerId);
        if (CityManagers.CityOf(manager, current.MunicipalityId) is not int cityId) return Result<VolunteerAd>.Fail("Only a city manager can post an ad.");

        var title = request.Title.Trim();
        var place = request.Place.Trim();
        var now = clock.GetUtcNow().UtcDateTime;
        if (!Statuses.VolunteerAdKind.All.Contains(request.Kind)) return Result<VolunteerAd>.Fail("An ad asks for \"work\" or \"resources\".");
        if (title.Length is < 5 or > 160) return Result<VolunteerAd>.Fail("The title must be 5 to 160 characters.");
        if (place.Length is 0 or > 200) return Result<VolunteerAd>.Fail("Say where it is (up to 200 characters).");
        if (request.Details is { Length: > 600 }) return Result<VolunteerAd>.Fail("The details are too long (up to 600 characters).");
        if (request.Spots is < 1 or > 500) return Result<VolunteerAd>.Fail("Ask for 1 to 500 people.");
        if (request.StartsAt <= now) return Result<VolunteerAd>.Fail("The start must be in the future.");
        if (request.EndsAt is DateTime ends && ends < request.StartsAt) return Result<VolunteerAd>.Fail("The end cannot be before the start.");
        if (request.ReportId is int reportId)
        {
            var linked = await reports.FindAsync(reportId);
            if (linked?.MunicipalityId != cityId) return Result<VolunteerAd>.Fail("That report does not belong to your city.");
            if (!Statuses.OpenReportStages.Contains(linked.Stage)) return Result<VolunteerAd>.Fail("That report is finished, so it cannot get volunteers. Choose another one.");
        }

        var ad = new VolunteerAd
        {
            Code = await ads.NextCodeAsync(now.Year), MunicipalityId = cityId, PostedById = managerId, Kind = request.Kind,
            Title = title, Details = request.Details?.Trim(), Place = place, StartsAt = request.StartsAt, EndsAt = request.EndsAt,
            Spots = request.Spots, ReportId = request.ReportId, PhotoUrl = request.PhotoUrl, CreatedAt = now,
        };
        ads.Add(ad);
        await unitOfWork.SaveChangesAsync();
        return Result<VolunteerAd>.Ok(ad);
    }

    public Task<List<VolunteerAd>> ListOpenAsync() => ads.ListOpenAsync(clock.GetUtcNow().UtcDateTime);

    public async Task<Result> CloseAsync(int adId, int managerId)
    {
        var (ad, error) = await LoadAdForManagerAsync(adId, managerId);
        if (ad is null) return Result.Fail(error);
        if (ad.ClosedAt is not null) return Result.Ok();
        ad.ClosedAt = clock.GetUtcNow().UtcDateTime;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result<string?>> SetPictureAsync(int adId, int managerId, string? photoUrl)
    {
        var (ad, error) = await LoadAdForManagerAsync(adId, managerId);
        if (ad is null) return Result<string?>.Fail(error);
        if (!IsOpen(ad)) return Result<string?>.Fail("This ad is closed, so its picture stays.");
        var old = ad.PhotoUrl;
        ad.PhotoUrl = photoUrl;
        await unitOfWork.SaveChangesAsync();
        return Result<string?>.Ok(old);
    }

    private bool IsOpen(VolunteerAd ad) => ad.ClosedAt is null && (ad.EndsAt ?? ad.StartsAt) >= clock.GetUtcNow().UtcDateTime;

    public async Task<int> SpotsLeftAsync(int adId)
    {
        var places = await ads.GetPlacesAsync(adId);
        return places is null ? 0 : Math.Max(0, places.Spots - places.Filled);
    }

    public async Task<Result<VolunteerApplication>> ApplyAsync(int userId, int adId, string? note)
    {
        var user = await users.FindAsync(userId);
        var ad = await ads.FindAsync(adId);
        if (user is null || ad is null) return Result<VolunteerApplication>.Fail("Ad not found.");
        if (user.Role != Statuses.AppUserRole.Resident) return Result<VolunteerApplication>.Fail("Only residents can volunteer.");
        // Available = the person signed the newest volunteer policy of their own city.
        if (!user.VolunteerAvailable) return Result<VolunteerApplication>.Fail("Read and sign the volunteer rules first.");
        if (!IsOpen(ad)) return Result<VolunteerApplication>.Fail("This ad is closed.");
        if (note is { Length: > 300 }) return Result<VolunteerApplication>.Fail("The note is too long (up to 300 characters).");
        // One row per person and ad: whoever withdrew may apply again on the same row, a declined person may not.
        var application = await applications.FirstOrDefaultAsync(a => a.AdId == adId && a.UserId == userId);
        if (application?.Status == Statuses.VolunteerApplicationStatus.Declined) return Result<VolunteerApplication>.Fail("The municipality already answered you for this ad.");
        if (application is not null && application.Status != Statuses.VolunteerApplicationStatus.Withdrawn) return Result<VolunteerApplication>.Fail("You already applied to this ad.");
        if (application is null) applications.Add(application = new VolunteerApplication { AdId = adId, UserId = userId });
        application.Note = note?.Trim();
        application.Status = Statuses.VolunteerApplicationStatus.Pending;
        application.AppliedAt = clock.GetUtcNow().UtcDateTime;
        application.DecidedById = null;
        application.DecidedAt = null;
        application.HoursGiven = null;
        application.ItemsGiven = null;
        await unitOfWork.SaveChangesAsync();
        return Result<VolunteerApplication>.Ok(application);
    }

    public async Task<Result> AcceptAsync(int applicationId, int managerId)
    {
        var (application, ad, error) = await LoadForManagerAsync(applicationId, managerId);
        if (application is null || ad is null) return Result.Fail(error);
        if (application.Status != Statuses.VolunteerApplicationStatus.Pending) return Result.Fail("This application was already answered.");
        if (await SpotsLeftAsync(ad.Id) < 1) return Result.Fail("All places are taken.");

        Decide(application, managerId, Statuses.VolunteerApplicationStatus.Accepted);
        notifications.Send(application.UserId, null, NotificationKinds.VolunteerAnswer, $"You are in: {ad.Title} ({ad.Place}).");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> DeclineAsync(int applicationId, int managerId)
    {
        var (application, ad, error) = await LoadForManagerAsync(applicationId, managerId);
        if (application is null || ad is null) return Result.Fail(error);
        if (application.Status != Statuses.VolunteerApplicationStatus.Pending) return Result.Fail("This application was already answered.");

        Decide(application, managerId, Statuses.VolunteerApplicationStatus.Declined);
        notifications.Send(application.UserId, null, NotificationKinds.VolunteerAnswer, $"Thank you for offering. We could not take you for: {ad.Title}.");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> WithdrawAsync(int applicationId, int userId)
    {
        var application = await applications.FindAsync(applicationId);
        if (application is null || application.UserId != userId) return Result.Fail("Application not found.");
        if (application.Status is not (Statuses.VolunteerApplicationStatus.Pending or Statuses.VolunteerApplicationStatus.Accepted)) return Result.Fail("This application is already finished.");
        if (application.HoursGiven is not null || application.ItemsGiven is not null) return Result.Fail("Your help is already recorded, so there is nothing to withdraw.");

        application.Status = Statuses.VolunteerApplicationStatus.Withdrawn;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> RecordHelpAsync(int applicationId, int managerId, decimal? hours, string? items = null)
    {
        var (application, ad, error) = await LoadForManagerAsync(applicationId, managerId);
        if (application is null || ad is null) return Result.Fail(error);
        if (application.Status != Statuses.VolunteerApplicationStatus.Accepted) return Result.Fail("Only accepted volunteers have recorded help.");
        if (ad.StartsAt > clock.GetUtcNow().UtcDateTime) return Result.Fail("The job has not started yet.");
        if (HelpGiven.Problem(hours, items, maxHours: 24) is { } problem) return Result.Fail(problem);

        application.HoursGiven = hours;
        application.ItemsGiven = HelpGiven.Clean(items);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    private void Decide(VolunteerApplication application, int managerId, string status)
    {
        application.Status = status;
        application.DecidedById = managerId;
        application.DecidedAt = clock.GetUtcNow().UtcDateTime;
    }

    // Only the manager of the city that posted the ad may answer its applicants.
    private async Task<(VolunteerAd? Ad, string Error)> LoadAdForManagerAsync(int adId, int managerId)
    {
        var manager = await users.FindAsync(managerId);
        var ad = await ads.FindAsync(adId);
        if (ad is null) return (null, "Ad not found.");
        if (!CityManagers.Manages(manager, ad.MunicipalityId)) return (null, "Only the manager of the city that posted the ad can do this.");
        return (ad, "");
    }

    private async Task<(VolunteerApplication? Application, VolunteerAd? Ad, string Error)> LoadForManagerAsync(int applicationId, int managerId)
    {
        var application = await applications.FindAsync(applicationId);
        if (application is null) return (null, null, "Application not found.");
        var (ad, error) = await LoadAdForManagerAsync(application.AdId, managerId);
        return ad is null ? (null, null, error) : (application, ad, "");
    }
}
