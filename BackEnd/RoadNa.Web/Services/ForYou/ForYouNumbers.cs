using System.Globalization;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Services.ForYou;

/// <summary>The number of a card at this moment and one line about it, from the same services as the page behind it.</summary>
public interface IForYouNumbers
{
    Task<(string Value, string Text)> ReadAsync(string card, int cityId);
}

public sealed class ForYouNumbers(
    IDashboardService dashboard, ITrendService trends, IFinanceService finance, IReportRepository reports, IStaffWorkRepository work,
    IProposalRepository proposals, IRepository<VolunteerOffer> offers, TimeProvider clock) : IForYouNumbers
{
    public async Task<(string Value, string Text)> ReadAsync(string card, int cityId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        switch (card)
        {
            case "late":
                var late = await dashboard.ListOverdueAsync();
                return (Number(late.Count), late.Count == 0 ? "Every open job still has time." : $"The oldest is {StaffBadgeService.Waited(now - late[0].DueAt)} late.");
            case "check":
                var toCheck = (await reports.CountByStageAsync()).GetValueOrDefault(Statuses.ReportStage.Checking);
                return (Number(toCheck), toCheck == 0 ? "No finished job waits for a check." : "Finished by the crews, not closed yet.");
            case "review":
                var toReview = (await reports.CountByStageAsync()).GetValueOrDefault(Statuses.ReportStage.Review);
                return (Number(toReview), toReview > 0 && (await work.GetReviewQueueAsync()).OldestAt is { } oldest ? $"The oldest has waited {StaffBadgeService.Waited(now - oldest)}." : "Nothing waits for a review.");
            case "money":
                var year = AmmanTime.ToLocal(now).Year;
                var money = (await finance.ListMoneyAsync(year)).Where(m => m.Budget is not null).Select(m => (m.Name, Remaining: m.Remaining ?? 0)).ToList();
                if (money.Count == 0) return ("No budget", $"No department has a budget for {year} yet.");
                var least = money.MinBy(m => m.Remaining);
                return ($"{Number(money.Sum(m => m.Remaining))} JOD", least.Remaining < 0 ? $"{least.Name} spent {Number(-least.Remaining)} JOD too much." : $"{least.Name} has the least left: {Number(least.Remaining)} JOD.");
            case "votes":
                var closed = (await proposals.ListUndecidedAsync()).Where(p => p.ClosesAt <= now).OrderBy(p => p.ClosesAt).ToList();
                return (Number(closed.Count), closed.Count == 0 ? "Every closed vote has its decision." : closed.Count == 1 ? $"It closed on {AmmanTime.Day(closed[0].ClosesAt)}." : $"The oldest closed on {AmmanTime.Day(closed[0].ClosesAt)}.");
            case "offers":
                var fresh = await offers.CountAsync(o => o.MunicipalityId == cityId && o.Status == Statuses.VolunteerOfferStatus.New);
                return (Number(fresh), fresh == 0 ? "Every offer has its answer." : "People who offered to help and wait for an answer.");
            case "crews":
                var crews = await dashboard.ListTeamsAsync();
                var free = crews.Count(c => c.Status == "free");
                return (Number(free), crews.Count == 0 ? "This city has no crews yet." : $"{Number(crews.Count(c => c.Status == "busy"))} of {Number(crews.Count)} are out on a job.");
            case "fixed":
                var week = (await trends.GetAsync()).Fixed;
                var change = week.ThisWeek - week.LastWeek;
                return (Number(week.ThisWeek), change == 0 ? "The same as last week." : $"{Number(Math.Abs(change))} {(change > 0 ? "more" : "fewer")} than last week.");
            case "areas":
                var top = (await dashboard.GetHeatmapAsync()).FirstOrDefault(a => a.AreaName is not null);
                return top is null ? ("0", "No reports with an area in the last 30 days.") : (Number(top.Reports), $"{top.AreaName}, in the last 30 days.");
            default: throw new ArgumentOutOfRangeException(nameof(card), card, "There is no such card.");
        }
    }

    private static string Number(decimal n) => n.ToString("N0", CultureInfo.InvariantCulture);
}
