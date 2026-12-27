using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Community;

/// <summary>The one rule about changing a vote, and the words for it: at most once every 24 hours, until the vote closes.</summary>
public static class VoteRules
{
    public static readonly TimeSpan ChangeEvery = TimeSpan.FromHours(24);

    /// <summary>The first moment this vote can be changed. A whole minute, never before the 24 hours are over, because the page shows minutes.</summary>
    public static DateTime NextChange(ProposalVote vote) => NextChange(vote.ChangedAt ?? vote.VotedAt);

    public static DateTime NextChange(DateTime votedAt)
    {
        var next = votedAt + ChangeEvery;
        var rest = next.Ticks % TimeSpan.TicksPerMinute;
        return rest == 0 ? next : next.AddTicks(TimeSpan.TicksPerMinute - rest);
    }

    /// <summary>Said before a vote is saved, behind "You vote for X.".</summary>
    public static string Before(DateTime closesAt, DateTime now) => NextChange(now) >= closesAt
        ? $"Voting closes {At(closesAt, now)}, so you cannot change it after this. This vote is final."
        : $"You can change it once every 24 hours, until {AmmanTime.Day(closesAt)}.";

    /// <summary>Said after a vote is saved, and when somebody wants to change it too early.</summary>
    public static string After(DateTime nextChangeAt, DateTime closesAt, DateTime now) =>
        nextChangeAt >= closesAt ? $"Voting closes {At(closesAt, now)}, so this vote is final."
        : now < nextChangeAt ? $"You can change it again {At(nextChangeAt, now)}."
        : $"You can change it now, once every 24 hours, until {AmmanTime.Day(closesAt)}.";

    // "tomorrow at 3:10 pm"
    private static string At(DateTime utc, DateTime now) => AmmanTime.Label(utc, now).Replace(", ", " at ");
}
