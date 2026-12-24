using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>Free help a resident offers on their own. It always goes to the resident's own city, and that city's manager answers it.</summary>
public interface IVolunteerOfferService
{
    Task<Result<VolunteerOffer>> OfferAsync(int userId, string kind, string what, string availability);
    /// <summary>The new offers of the manager's city, oldest first.</summary>
    Task<List<VolunteerOffer>> ListNewAsync();
    /// <summary>Accepting links the offer to an ad or to a report of the city (one of them is needed).</summary>
    Task<Result> AcceptAsync(int offerId, int managerId, int? adId, int? reportId);
    /// <summary>After an accepted offer was used: the hours of work, the items, or both.</summary>
    Task<Result> RecordReceivedAsync(int offerId, int managerId, decimal? hours, string? items);
    Task<Result> DeclineAsync(int offerId, int managerId, string reason);
    Task<Result> WithdrawAsync(int offerId, int userId);
}

public sealed class VolunteerOfferService(
    IRepository<VolunteerOffer> offers,
    IRepository<VolunteerAd> ads,
    IReportRepository reports,
    IRepository<AppUser> users,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IVolunteerOfferService
{
    public async Task<Result<VolunteerOffer>> OfferAsync(int userId, string kind, string what, string availability)
    {
        var user = await users.FindAsync(userId);
        if (user is not { Role: Statuses.AppUserRole.Resident, MunicipalityId: int cityId }) return Result<VolunteerOffer>.Fail("Only residents of a city can offer help.");
        if (!user.VolunteerAvailable) return Result<VolunteerOffer>.Fail("Read and sign the volunteer policy first.");
        what = what.Trim();
        availability = availability.Trim();
        if (!Statuses.VolunteerOfferKind.All.Contains(kind)) return Result<VolunteerOffer>.Fail("An offer is \"work\" or \"resources\".");
        if (what.Length is < 5 or > 400) return Result<VolunteerOffer>.Fail("Say what you can give (5 to 400 characters).");
        if (availability.Length is < 2 or > 200) return Result<VolunteerOffer>.Fail("Say when you are free (up to 200 characters).");

        var offer = new VolunteerOffer
        {
            UserId = userId, MunicipalityId = cityId, Kind = kind, What = what, Availability = availability,
            Status = Statuses.VolunteerOfferStatus.New, CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        offers.Add(offer);
        await unitOfWork.SaveChangesAsync();
        return Result<VolunteerOffer>.Ok(offer);
    }

    public async Task<List<VolunteerOffer>> ListNewAsync() =>
        (await offers.ListAsync(o => o.Status == Statuses.VolunteerOfferStatus.New)).OrderBy(o => o.CreatedAt).ToList();

    public async Task<Result> AcceptAsync(int offerId, int managerId, int? adId, int? reportId)
    {
        var (offer, error) = await LoadNewOfferAsync(offerId, managerId);
        if (offer is null) return Result.Fail(error);
        if (adId is null && reportId is null) return Result.Fail("Link the offer to an ad or to a report.");
        if (adId is int ad && (await ads.FindAsync(ad))?.MunicipalityId != offer.MunicipalityId) return Result.Fail("That ad is not from your city.");
        if (reportId is int report)
        {
            var linked = await reports.FindAsync(report);
            if (linked?.MunicipalityId != offer.MunicipalityId) return Result.Fail("That report is not from your city.");
            if (!Statuses.OpenReportStages.Contains(linked.Stage)) return Result.Fail("That report is finished, so it cannot get volunteers. Choose another one.");
        }

        offer.AdId = adId;
        offer.ReportId = reportId;
        Decide(offer, managerId, Statuses.VolunteerOfferStatus.Accepted);
        notifications.Send(offer.UserId, null, NotificationKinds.VolunteerAnswer, "Your offer of help was accepted. Thank you.");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> RecordReceivedAsync(int offerId, int managerId, decimal? hours, string? items)
    {
        var (offer, error) = await LoadOfferAsync(offerId, managerId);
        if (offer is null) return Result.Fail(error);
        if (offer.Status != Statuses.VolunteerOfferStatus.Accepted) return Result.Fail("Only an accepted offer can be received.");
        if (HelpGiven.Problem(hours, items, maxHours: 200) is { } problem) return Result.Fail(problem);

        // Saving again corrects the numbers; the resident is thanked once.
        if (offer.ReceivedAt is null) notifications.Send(offer.UserId, null, NotificationKinds.VolunteerAnswer, "Your help was received and recorded. Thank you.");
        offer.ReceivedAt ??= clock.GetUtcNow().UtcDateTime;
        offer.HoursGiven = hours;
        offer.ItemsGiven = HelpGiven.Clean(items);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> DeclineAsync(int offerId, int managerId, string reason)
    {
        var (offer, error) = await LoadNewOfferAsync(offerId, managerId);
        if (offer is null) return Result.Fail(error);
        reason = reason.Trim();
        if (reason.Length is < 5 or > 300) return Result.Fail("Write the reason the resident will read (5 to 300 characters).");

        offer.DeclineReason = reason;
        Decide(offer, managerId, Statuses.VolunteerOfferStatus.Declined);
        notifications.Send(offer.UserId, null, NotificationKinds.VolunteerAnswer, $"We could not use your offer now. {reason}");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> WithdrawAsync(int offerId, int userId)
    {
        var offer = await offers.FindAsync(offerId);
        if (offer is null || offer.UserId != userId) return Result.Fail("Offer not found.");
        if (offer.Status != Statuses.VolunteerOfferStatus.New) return Result.Fail("This offer was already answered.");

        offer.Status = Statuses.VolunteerOfferStatus.Withdrawn;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    private void Decide(VolunteerOffer offer, int managerId, string status)
    {
        offer.Status = status;
        offer.DecidedById = managerId;
        offer.DecidedAt = clock.GetUtcNow().UtcDateTime;
    }

    private async Task<(VolunteerOffer? Offer, string Error)> LoadNewOfferAsync(int offerId, int managerId)
    {
        var (offer, error) = await LoadOfferAsync(offerId, managerId);
        return offer is { Status: not Statuses.VolunteerOfferStatus.New } ? (null, "This offer was already answered.") : (offer, error);
    }

    private async Task<(VolunteerOffer? Offer, string Error)> LoadOfferAsync(int offerId, int managerId)
    {
        var offer = await offers.FindAsync(offerId);
        var manager = await users.FindAsync(managerId);
        if (offer is null) return (null, "Offer not found.");
        if (!CityManagers.Manages(manager, offer.MunicipalityId)) return (null, "Only the manager of the resident's city can answer this offer.");
        return (offer, "");
    }
}
