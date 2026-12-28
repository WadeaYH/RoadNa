using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Work;

/// <summary>One day of one crew. <see cref="Plan"/> is null when the day is not planned, which is not the same as "off".
/// <see cref="Closed"/>: the crew was closed before this day.</summary>
public sealed record ShiftDay(DateOnly Day, ShiftData? Plan, bool CanChange, bool Closed);

/// <summary>A crew's week. <see cref="Hours"/> is the sum of its planned times; on call has no times, so it is counted apart.</summary>
public sealed record ShiftCrew(int Id, string Name, int LeaderId, string Leader, bool Closed, IReadOnlyList<ShiftDay> Days, double Hours, int OnCall);

/// <summary><see cref="CanCopy"/>: how many days "Copy last week" would fill.</summary>
public sealed record ShiftWeek(DateOnly Start, DateOnly Today, DateOnly First, DateOnly Last, bool Everything, IReadOnlyList<ShiftCrew> Crews, int CanCopy)
{
    public DateOnly ThisWeek => ShiftTimes.WeekOf(Today);
    /// <summary>The week still has a day that can be changed.</summary>
    public bool IsOpen => Start.AddDays(6) >= Today;
}

/// <summary>What a save gives back. <see cref="Stale"/>: someone else changed this day first, and nothing was saved.</summary>
public sealed class ShiftResult : Result
{
    public bool Stale { get; private init; }
    public int Days { get; private init; }

    public static ShiftResult Saved(int days = 1) => new() { Succeeded = true, Days = days };
    public new static ShiftResult Fail(string error) => new() { Error = error, Stale = error == CrewChanges.Stale };
    public static ShiftResult Changed(string error) => new() { Error = error, Stale = true };
}

/// <summary>
/// The week plan of a city's crews. The city manager and the super admin change it; a supervisor reads the crews they check.
/// It is only a plan: no other service asks it, so it can never stop a crew from being sent.
/// </summary>
public interface IShiftService
{
    /// <summary>The week of this day (none: this week). Null for anyone who may not see it.</summary>
    Task<ShiftWeek?> GetWeekAsync(int actorId, DateOnly? day);
    /// <param name="kind">One of the four choices, or empty: the day is not planned any more.</param>
    /// <param name="seen">What the page showed for this day, empty for not planned. If it is something else now, nothing is saved.</param>
    Task<ShiftResult> SaveAsync(int actorId, int teamId, DateOnly day, string? kind, string? seen);
    /// <summary>Fills the days of this week that are not planned yet with the same day of the week before.</summary>
    Task<ShiftResult> CopyLastWeekAsync(int actorId, DateOnly week);
}

public sealed class ShiftService(IShiftRepository shifts, ICrewAdminRepository crews, ICrewChanges changes, IUnitOfWork unitOfWork, TimeProvider clock) : IShiftService
{
    /// <summary>How far the arrows go.</summary>
    public const int WeeksAhead = 8, WeeksBack = 104;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateOnly Today => AmmanTime.Today(Now);

    public async Task<ShiftWeek?> GetWeekAsync(int actorId, DateOnly? day)
    {
        if (await changes.WhoAsync(actorId) is not { } me) return null;
        var today = Today;
        var now = ShiftTimes.WeekOf(today);
        var (first, last) = (now.AddDays(-7 * WeeksBack), now.AddDays(7 * WeeksAhead));
        var asked = day ?? today;
        var start = asked < first ? first : asked > last ? last : ShiftTimes.WeekOf(asked);

        var only = me.Everything ? (int?)null : me.Id;
        var open = await crews.ListAsync(me.CityId, supervisorId: only);
        var plans = await shifts.ListAsync(me.CityId, start.AddDays(-7), start.AddDays(6));
        var byDay = plans.ToDictionary(p => (p.TeamId, p.Day));

        // A crew that was closed stays in the weeks it had a plan in, up to the day it closed. It is never in a week after that.
        var closed = (await crews.ListAsync(me.CityId, closed: true, supervisorId: only))
            .Where(c => plans.Any(p => p.TeamId == c.Id && p.Day >= start && p.Day <= ClosedOn(c)));

        var rows = open.Concat(closed).Select(c => Row(c, start, today, me.Everything, byDay)).OrderBy(r => r.Closed).ThenBy(r => r.Name).ThenBy(r => r.Id).ToList();
        var canCopy = me.Everything ? open.Sum(c => ToFill(c.Id, start, today, byDay).Count()) : 0;
        return new ShiftWeek(start, today, first, last, me.Everything, rows, canCopy);
    }

    private static DateOnly ClosedOn(CrewData crew) => crew.ClosedAt is DateTime at ? DateOnly.FromDateTime(AmmanTime.ToLocal(at)) : DateOnly.MaxValue;

    private static ShiftCrew Row(CrewData crew, DateOnly start, DateOnly today, bool everything, Dictionary<(int, DateOnly), ShiftData> plans)
    {
        var closedOn = ClosedOn(crew);
        var days = Enumerable.Range(0, 7).Select(i =>
        {
            var day = start.AddDays(i);
            var gone = day > closedOn;
            return new ShiftDay(day, gone ? null : plans.GetValueOrDefault((crew.Id, day)), everything && crew.ClosedAt is null && day >= today, gone);
        }).ToList();
        var planned = days.Select(d => d.Plan).OfType<ShiftData>().ToList();
        return new ShiftCrew(crew.Id, crew.Name, crew.LeaderId, crew.Leader, crew.ClosedAt is not null, days,
            planned.Sum(p => p is { StartsAt: DateTime from, EndsAt: DateTime to } ? (to - from).TotalHours : 0),
            planned.Count(p => p.Kind == Statuses.ShiftKind.OnCall));
    }

    // The days of the week from today on that have no plan, where the same day of the week before has one.
    private static IEnumerable<(DateOnly Day, string Kind)> ToFill(int teamId, DateOnly start, DateOnly today, Dictionary<(int, DateOnly), ShiftData> plans)
    {
        for (var day = start; day < start.AddDays(7); day = day.AddDays(1))
            if (day >= today && !plans.ContainsKey((teamId, day)) && plans.TryGetValue((teamId, day.AddDays(-7)), out var before)) yield return (day, before.Kind);
    }

    public Task<ShiftResult> SaveAsync(int actorId, int teamId, DateOnly day, string? kind, string? seen) => changes.InCityAsync(actorId, ShiftResult.Fail, async actor =>
    {
        if (!actor.Everything) return ShiftResult.Fail(CrewChanges.ManagerOnly);
        var choice = ShiftTimes.Find(kind);
        if (choice is null && !string.IsNullOrEmpty(kind)) return ShiftResult.Fail("Choose day, evening, on call or off.");
        if (DayError(day) is string error) return ShiftResult.Fail(error);
        if (await crews.FindAsync(actor.CityId, teamId) is not { } crew) return ShiftResult.Fail("This crew does not exist any more.");
        if (crew.ClosedAt is not null) return ShiftResult.Changed($"{crew.Name} was closed, so it cannot be planned.");

        // The page says what it showed. If the day is different now, the second person decides again with the new plan in front of them.
        var row = await shifts.FindAsync(actor.CityId, teamId, day);
        if ((row?.Kind ?? "") != (seen ?? "")) return ShiftResult.Changed(await WhatChangedAsync(actor, teamId, day));

        if (choice is null)
        {
            if (row is not null) shifts.Remove(row);
        }
        else if (row is null) shifts.Add(New(teamId, day, choice, actor.Id));
        else if (row.Kind != choice.Kind) Put(row, choice, actor.Id);
        await unitOfWork.SaveChangesAsync();
        return ShiftResult.Saved();
    });

    public Task<ShiftResult> CopyLastWeekAsync(int actorId, DateOnly week) => changes.InCityAsync(actorId, ShiftResult.Fail, async actor =>
    {
        if (!actor.Everything) return ShiftResult.Fail(CrewChanges.ManagerOnly);
        // Any day of the week may be sent; a week is open until its Saturday is past.
        if (DayError(week < Today ? week.AddDays(6 - (int)week.DayOfWeek) : week) is string error) return ShiftResult.Fail(error);
        var start = ShiftTimes.WeekOf(week);

        var plans = (await shifts.ListAsync(actor.CityId, start.AddDays(-7), start.AddDays(6))).ToDictionary(p => (p.TeamId, p.Day));
        var filled = 0;
        foreach (var crew in await crews.ListAsync(actor.CityId))
            foreach (var (day, kind) in ToFill(crew.Id, start, Today, plans))
            {
                shifts.Add(New(crew.Id, day, ShiftTimes.Find(kind)!, actor.Id));
                filled++;
            }
        if (filled == 0) return ShiftResult.Changed("There is nothing to copy: no day without a plan has one in the week before.");
        await unitOfWork.SaveChangesAsync();
        return ShiftResult.Saved(filled);
    });

    private string? DayError(DateOnly day) =>
        day < Today ? "Past days can be read, but not changed."
        : ShiftTimes.WeekOf(day) > ShiftTimes.WeekOf(Today).AddDays(7 * WeeksAhead) ? $"You can plan up to {WeeksAhead} weeks ahead."
        : null;

    private async Task<string> WhatChangedAsync(CrewActor actor, int teamId, DateOnly day)
    {
        var now = (await shifts.ListAsync(actor.CityId, day, day)).FirstOrDefault(p => p.TeamId == teamId);
        return now is null ? "Someone else cleared this day a moment ago. Nothing was saved."
            : $"{now.ChangedBy ?? "Someone else"} changed this day to {ShiftTimes.Name(now.Kind)}{(now.ChangedAt is DateTime at ? $" ({AmmanTime.Label(at, Now)})" : "")}. Nothing was saved.";
    }

    private TeamShift New(int teamId, DateOnly day, ShiftChoice choice, int actorId)
    {
        var row = new TeamShift { TeamId = teamId, Day = day };
        Put(row, choice, actorId);
        return row;
    }

    private void Put(TeamShift row, ShiftChoice choice, int actorId)
    {
        row.Kind = choice.Kind;
        (row.StartsAt, row.EndsAt) = ShiftTimes.On(row.Day, choice);
        row.ChangedById = actorId;
        row.ChangedAt = Now;
    }
}
