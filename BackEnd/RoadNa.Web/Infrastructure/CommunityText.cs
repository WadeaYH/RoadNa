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

    /// <summary>"Closes Oct 31 · 16 days left" or "Closed Oct 12 · 2,310 votes".</summary>
    public static string When(ProposalCard card, DateTime nowUtc)
    {
        var day = AmmanTime.ToLocal(card.ClosesAt).ToString("MMM d", CultureInfo.InvariantCulture);
        if (card.State != ProposalState.Open) return $"Closed {day} · {card.TotalVotes:N0} votes";
        var left = (int)Math.Ceiling((card.ClosesAt - nowUtc).TotalDays);
        return $"Closes {day} · {left} day{(left == 1 ? "" : "s")} left";
    }

    public static string ClosesDay(ProposalCard card) => AmmanTime.ToLocal(card.ClosesAt).ToString("MMM d", CultureInfo.InvariantCulture);
}
