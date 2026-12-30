using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>The rules of an invitation to an ad. The numbers and the sentences stand only here.</summary>
public static class InviteRules
{
    /// <summary>So many questions of all cities together, for ads and for reports, may wait for one person.</summary>
    public const int MostOpenQuestions = 3;
    /// <summary>An invitation without an answer ends after so many days.</summary>
    public const int DaysToAnswer = 7;
    /// <summary>The first invitation, and one more by hand.</summary>
    public const int MostInvitations = 2;

    /// <summary>The manager never reads which city asked, or for what: that is another city's business.</summary>
    public const string Busy = "They have enough open questions now. Try again later.";
    public const string Full = "All places are taken, thank you.";
    public const string Over = "This invitation is over.";
    public const string SignFirst = "Read and sign the volunteer rules first.";

    // How an invitation stands. "Over" is worked out, never saved.
    public const string Waiting = "waiting", Ended = "over", NoPlace = "full", No = "no", TakenBack = "back", Left = "left";

    /// <summary>Nobody new is invited once the work has started.</summary>
    public static bool Invites(VolunteerAd ad, DateTime now) => ad.ClosedAt is null && ad.StartsAt > now;

    /// <summary>
    /// How the invitation stands, or null when there is none to speak of: never invited, accepted, answered by the city, or they joined by themselves later.
    /// The query "open questions" in VolunteerRepository says the same as <see cref="Waiting"/> here.
    /// </summary>
    public static string? State(string status, int userId, int? decidedById, int invitedTimes, DateTime invitedAt, VolunteerAd ad, DateTime now)
    {
        if (invitedTimes == 0) return null;
        return status switch
        {
            Statuses.VolunteerApplicationStatus.Invited => Invites(ad, now) && invitedAt.AddDays(DaysToAnswer) > now ? Waiting : Ended,
            Statuses.VolunteerApplicationStatus.Ended => Invites(ad, now) ? NoPlace : Ended,
            Statuses.VolunteerApplicationStatus.Declined when decidedById == userId => No,
            Statuses.VolunteerApplicationStatus.Withdrawn => decidedById == userId ? Left : TakenBack,
            _ => null,
        };
    }

    public static string? State(VolunteerApplication a, VolunteerAd ad, DateTime now) => State(a.Status, a.UserId, a.DecidedById, a.InvitedTimes, a.AppliedAt, ad, now);

    /// <summary>May the manager invite them once more, by hand? Never after a no.</summary>
    public static bool Again(string? state, int invitedTimes) => state is Ended or NoPlace or TakenBack or Left && invitedTimes < MostInvitations;

    /// <summary>Must a lent thing go back before the ad starts? Then it is of no use for it.</summary>
    public static bool BackTooEarly(DateOnly? backBy, VolunteerAd ad, DateTime now) => backBy is DateOnly back && back < FirstDay(ad, now);

    /// <summary>The day the ad starts, or today when it goes on already.</summary>
    public static DateOnly FirstDay(VolunteerAd ad, DateTime now) => DateOnly.FromDateTime(AmmanTime.ToLocal(ad.StartsAt)) is var day && day < AmmanTime.Today(now) ? AmmanTime.Today(now) : day;
}
