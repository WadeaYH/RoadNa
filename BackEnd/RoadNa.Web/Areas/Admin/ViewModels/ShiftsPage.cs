using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>/admin/shifts: the words of the week plan.</summary>
public sealed record ShiftsPage(ShiftWeek Week)
{
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    public IEnumerable<DateOnly> Days => Enumerable.Range(0, 7).Select(Week.Start.AddDays);

    /// <summary>A phone shows one day at a time: today, or the Sunday of another week.</summary>
    public int FirstShown => Week.Start == Week.ThisWeek ? Week.Today.DayNumber - Week.Start.DayNumber : 0;

    /// <summary>"20 to 26 December", "27 December to 2 January", and with the year when the week ends in another one than today.</summary>
    public string Title
    {
        get
        {
            var end = Week.Start.AddDays(6);
            var from = Week.Start.ToString(Week.Start.Month == end.Month ? "%d" : "d MMMM", En);
            return $"{from} to {end.ToString(Week.Start.Year == Week.Today.Year ? "d MMMM" : "d MMMM yyyy", En)}";
        }
    }

    public string Lead => Week.Everything
        ? "Press a day to plan it. It is only a plan: you can still send any crew at any time."
        : "The plan of the crews you check. Only the city manager can change it.";

    public string? Before => Week.Start > Week.First ? Link(Week.Start.AddDays(-7)) : null;
    public string? After => Week.Start < Week.Last ? Link(Week.Start.AddDays(7)) : null;

    private string Link(DateOnly start) => start == Week.ThisWeek ? "/admin/shifts" : $"/admin/shifts?week={start:yyyy-MM-dd}";

    public static string LongDay(DateOnly day) => day.ToString("dddd d MMMM", En);

    /// <summary>The colour of a day in shifts.css.</summary>
    public static string Look(ShiftDay day) => day.Closed ? "closed" : day.Plan?.Kind.Replace('_', '-') ?? "none";

    /// <summary>The two lines of a day: the choice, and its times as they were saved.</summary>
    public static (string Name, string? Times) Words(ShiftDay day) => day.Closed ? ("Closed", null)
        : (ShiftTimes.Name(day.Plan?.Kind), ShiftTimes.Words(day.Plan?.StartsAt, day.Plan?.EndsAt));

    /// <summary>"Changed by Rana Al-Khatib, 28 Dec, 9:12 am", for the box of one day.</summary>
    public static string? Changed(ShiftDay day) => day.Plan is not { } plan ? null
        : plan.ChangedAt is not DateTime at ? "It is not known who planned this day."
        : $"Changed {(plan.ChangedBy is null ? "" : $"by {plan.ChangedBy}, ")}{CrewWords.Moment(at)}";

    public static string Hours(ShiftCrew crew) => $"{crew.Hours.ToString("0.#", En)} h";

    /// <summary>The times of a choice today, for the box where a day is chosen.</summary>
    public string? TimesOf(ShiftChoice choice)
    {
        var (start, end) = ShiftTimes.On(Week.Today, choice);
        return ShiftTimes.Words(start, end);
    }
}
