using System.Globalization;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Work;

/// <summary>One of the four choices for a day. The hours are Jordan time; on call and off have none.</summary>
public sealed record ShiftChoice(string Kind, string Name, int? FromHour = null, int? ToHour = null);

/// <summary>The four choices and their times, the same for every city. This is the only place they stand: a changed time counts for days
/// that are planned from then on, because each saved day keeps its own times.</summary>
public static class ShiftTimes
{
    public static readonly IReadOnlyList<ShiftChoice> All =
    [
        new(Statuses.ShiftKind.Day, "Day", 7, 15),
        new(Statuses.ShiftKind.Evening, "Evening", 15, 23),
        new(Statuses.ShiftKind.OnCall, "On call"),
        new(Statuses.ShiftKind.Off, "Off"),
    ];

    public static ShiftChoice? Find(string? kind) => All.FirstOrDefault(c => c.Kind == kind);

    /// <summary>"Day", "Evening", "On call" or "Off"; without a choice "Not planned".</summary>
    public static string Name(string? kind) => Find(kind)?.Name ?? "Not planned";

    /// <summary>When this choice starts and ends on that day, as the UTC times we store.</summary>
    public static (DateTime? Start, DateTime? End) On(DateOnly day, ShiftChoice choice)
    {
        if (choice is not { FromHour: int from, ToHour: int to }) return (null, null);
        var midnight = AmmanTime.ToUtc(day.ToDateTime(TimeOnly.MinValue));
        return (midnight.AddHours(from), midnight.AddHours(to));
    }

    /// <summary>"7 am to 3 pm" or "3 to 11 pm", from the times a day was saved with. Null without times.</summary>
    public static string? Words(DateTime? startUtc, DateTime? endUtc)
    {
        if (startUtc is not DateTime start || endUtc is not DateTime end) return null;
        var (from, to) = (AmmanTime.ToLocal(start), AmmanTime.ToLocal(end));
        var half = (from.Hour < 12) == (to.Hour < 12);   // both am or both pm: said once
        return $"{Clock(from)}{(half ? "" : Half(from))} to {Clock(to)}{Half(to)}";
    }

    private static string Clock(DateTime at) => at.ToString(at.Minute == 0 ? "%h" : "h:mm", CultureInfo.InvariantCulture);
    private static string Half(DateTime at) => at.Hour < 12 ? " am" : " pm";

    /// <summary>The Sunday of that day's week. A week is Sunday to Saturday.</summary>
    public static DateOnly WeekOf(DateOnly day) => day.AddDays(-(int)day.DayOfWeek);
}
