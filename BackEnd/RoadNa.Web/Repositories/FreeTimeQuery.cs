using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>"Who is free then?" as a database question. The hours are left out on purpose: they never hide anybody.</summary>
public static class FreeTimeQuery
{
    private static readonly DateOnly Sunday = new(2023, 1, 1);

    /// <summary>Free on this date. The same rule as <c>FreeTimes.Covers</c>.</summary>
    public static Expression<Func<FreeTime, bool>> On(DateOnly day)
    {
        var bit = 1 << (int)day.DayOfWeek;
        // SQL Server counts a new week at every Sunday, whatever the settings of the server are.
        return t => t.StartsOn <= day && (t.EndsOn == null || t.EndsOn >= day)
            && (t.Kind == Statuses.FreeTimeKind.Period
                || (t.Kind == Statuses.FreeTimeKind.Dates && t.Dates.Any(d => d.Day == day))
                || (t.Kind == Statuses.FreeTimeKind.Repeat && (t.Weekdays & bit) != 0 && EF.Functions.DateDiffWeek(t.StartsOn, day) % t.EveryWeeks == 0));
    }

    /// <summary>Free on at least one such day of the week (Sunday = 0) from today on.</summary>
    public static Expression<Func<FreeTime, bool>> OnWeekday(int weekday, DateOnly today)
    {
        var bit = 1 << weekday;
        var next = today.AddDays((weekday - (int)today.DayOfWeek + 7) % 7);   // the first such day from today on
        return t => (t.EndsOn == null || t.EndsOn >= today)
            && ((t.Kind == Statuses.FreeTimeKind.Repeat && (t.Weekdays & bit) != 0)
                || (t.Kind == Statuses.FreeTimeKind.Dates && t.Dates.Any(d => d.Day >= today && EF.Functions.DateDiffDay(Sunday, d.Day) % 7 == weekday))
                // A period that has started counts from today, one that starts later from its first day.
                || (t.Kind == Statuses.FreeTimeKind.Period
                    && (t.StartsOn <= next ? t.EndsOn >= next : (weekday - EF.Functions.DateDiffDay(Sunday, t.StartsOn) % 7 + 7) % 7 <= EF.Functions.DateDiffDay(t.StartsOn, t.EndsOn!.Value))));
    }
}
