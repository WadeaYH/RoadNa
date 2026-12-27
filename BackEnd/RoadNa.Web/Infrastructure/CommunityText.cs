using System.Globalization;
using RoadNa.Web.Services.Community;

namespace RoadNa.Web.Infrastructure;

/// <summary>The words the community screens use for a proposal, so the resident and manager pages say the same thing.</summary>
public static class CommunityText
{
    public static string ChoiceLabel(string choice) => choice switch
    {
        Statuses.ProposalDecisionChoice.GoAhead => "Going ahead",
        Statuses.ProposalDecisionChoice.NotNow => "Not now",
        _ => "Changing the plan",
    };

    public static int Percent(int? votes, int? total) => total is > 0 && votes is int v ? (int)Math.Round(v * 100.0 / total.Value) : 0;

    /// <summary>"Closes 31 October, 16 days left" or "Closed 12 October, 2,310 votes" or, for a cancelled vote, "3 October, no result".</summary>
    public static string When(ProposalCard card, DateTime nowUtc) => card is { State: ProposalState.Cancelled, End: { } end }
        ? $"{Day(end.At)}, no result"
        : card.State == ProposalState.Open
        ? $"Closes {ClosesDay(card)}, {TimeLeft(card, nowUtc)}"
        : $"Closed {ClosesDay(card)}, {Votes(card)}";

    /// <summary>The answers in one line. An answer may hold a comma ("Yes, do it"), so a stroke stands between them.</summary>
    public static string Answers(ProposalCard card) => string.Join(" / ", card.Choices.Select(c => c.Label));

    public static string Votes(ProposalCard card) => card.TotalVotes is 1 ? "1 vote" : $"{card.TotalVotes ?? 0:N0} votes";

    /// <summary>"16 days left", or "last day" when it closes within a day.</summary>
    public static string TimeLeft(ProposalCard card, DateTime nowUtc) =>
        (card.ClosesAt - nowUtc).TotalDays <= 1 ? "last day" : $"{(int)Math.Ceiling((card.ClosesAt - nowUtc).TotalDays)} days left";

    /// <summary>How much of the voting time has passed, 0 to 100.</summary>
    public static int TimePassed(ProposalCard card, DateTime nowUtc)
    {
        var whole = (card.ClosesAt - card.OpenedAt).TotalMinutes;
        return whole <= 0 ? 100 : (int)Math.Round(Math.Clamp((nowUtc - card.OpenedAt).TotalMinutes / whole, 0, 1) * 100);
    }

    public static string ClosesDay(ProposalCard card) => Day(card.ClosesAt);

    public static string Day(DateTime utc) => AmmanTime.ToLocal(utc).ToString("d MMMM", CultureInfo.InvariantCulture);
}
