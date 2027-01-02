using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>Is somebody, or a thing, free when the ad happens? In the order of the list, the best first.</summary>
public enum FreeThen { Yes, OtherHours, NotThatDay, NotSaid }

/// <summary>One person or offer beside one ad. <see cref="Answer"/> is what the AI said, or null when it has not answered yet.</summary>
public sealed record MatchFacts(bool Thing, bool Kind, FreeThen When, string? Answer, bool SharesWord)
{
    /// <summary>Without an answer of the AI, a word that is in both counts.</summary>
    public bool Helps => Answer is null ? SharesWord : AdMatching.Useful(Answer);
}

/// <summary>
/// The rules of the suggestions, in plain code: they work the same when the AI is off. Days and hours only decide the order and the words.
/// Age, gender, where somebody comes from and how often they helped before count for nothing here.
/// </summary>
public static class AdMatching
{
    /// <summary>How many suggestions an ad shows.</summary>
    public const int Shown = 6;
    /// <summary>An ad that goes on for months is compared day by day only this far.</summary>
    private const int MaxDays = 62;
    /// <summary>So many minutes together are enough to say "free then".</summary>
    private const int Enough = 120;

    /// <summary>The skill or thing is of use for the work, also when the manager has to check it first.</summary>
    public static bool Useful(string answer) => answer is Statuses.VolunteerFit.Helps or Statuses.VolunteerFit.Check;

    /// <summary>The best time of this list for the ad, and how well it fits. Times that are over say nothing.</summary>
    public static (FreeThen When, FreeTime? Time) Compare(IEnumerable<FreeTime> times, DateTime startsAt, DateTime? endsAt, DateTime now)
    {
        var today = AmmanTime.Today(now);
        var open = times.Where(t => !FreeTimes.Over(t, today)).OrderBy(t => t.Id).ToList();
        if (open.Count == 0) return (FreeThen.NotSaid, null);

        var start = AmmanTime.ToLocal(startsAt);
        // Without an end an hour counts. An end at midnight belongs to the day before.
        var end = endsAt is DateTime until && until > startsAt ? AmmanTime.ToLocal(until).AddTicks(-1) : start.AddHours(1).AddTicks(-1);
        var (first, last) = (DateOnly.FromDateTime(start), DateOnly.FromDateTime(end));
        FreeTime? thatDay = null;
        var from = first < today ? today : first;
        for (var day = from; day <= last && day.DayNumber - from.DayNumber < MaxDays; day = day.AddDays(1))
        {
            var begins = day == first ? start.TimeOfDay.TotalMinutes : 0;
            var finishes = day == last ? Math.Ceiling(end.TimeOfDay.TotalMinutes) : 1440;
            foreach (var time in open.Where(t => FreeTimes.Covers(t, day)))
            {
                var together = Math.Min(finishes, time.ToMinute ?? 1440) - Math.Max(begins, time.FromMinute ?? 0);
                if (together > 0 && together >= Math.Min((finishes - begins) / 2, Enough)) return (FreeThen.Yes, time);
                thatDay ??= time;
            }
        }
        return thatDay is null ? (FreeThen.NotThatDay, null) : (FreeThen.OtherHours, thatDay);
    }

    /// <summary>
    /// Is it worth showing? A skill the work does not need, or a thing it cannot use, is left out; so is somebody who is not free that day and has nothing that helps.
    /// Hours never leave anybody out. Everybody stays on the tabs Volunteers and Offers.
    /// </summary>
    public static bool Shows(MatchFacts f, bool adForThings)
    {
        if (f.Answer == Statuses.VolunteerFit.No) return false;
        if (f.Helps) return true;
        if (!f.Kind || f.When == FreeThen.NotThatDay) return false;
        return f.When != FreeThen.NotSaid || !(adForThings || f.Thing);
    }

    /// <summary>
    /// "Fits well", or else "Ask first". Nobody fits well before the AI has judged what they can do: "not an electrician" has the word "electrician" too.
    /// For work that needs a trained person the answer is "check" at best, so nobody fits well there and the group button leaves everybody out: only a person can check papers.
    /// Only for a thing that is offered to an ad for things is the shared word enough.
    /// </summary>
    public static bool FitsWell(MatchFacts f, bool adForThings) => f.Kind && f.When == FreeThen.Yes && f.Answer switch
    {
        null => adForThings && f.Thing && f.SharesWord,
        Statuses.VolunteerFit.Helps => true,
        Statuses.VolunteerFit.Anyone => !adForThings && !f.Thing,
        _ => false,
    };

    public static string When(FreeThen when, FreeTime? time, DateOnly today) => when switch
    {
        FreeThen.Yes => $"Free then: {Small(FreeTimes.Words(time!, today))}.",
        FreeThen.OtherHours => $"Free that day, at other hours: {Small(FreeTimes.Words(time!, today))}.",
        FreeThen.NotThatDay => "Not one of the days they chose.",
        _ => "Has not said yet when they are free.",
    };

    public static string? Helped(int times) => times switch { 0 => null, 1 => "Helped once this year.", 2 => "Helped twice this year.", _ => $"Helped {times} times this year." };

    private static string Small(string text) => char.ToLowerInvariant(text[0]) + text[1..];
}
