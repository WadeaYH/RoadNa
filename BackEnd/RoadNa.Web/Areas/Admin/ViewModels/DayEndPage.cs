using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>/admin/day-end.</summary>
public sealed record DayEndPage(DayEnd Data, string CityName, DateTime Now)
{
    public const string DateFormat = "yyyy-MM-dd";
    private static readonly string[] Words =
        ["No", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen", "Twenty"];

    public DayRoad Road { get; } = new(Data.Jobs.Count);

    /// <summary>"Fourteen jobs finished today", "No jobs finished on 22 December".</summary>
    public string Title => $"{(Data.Total < Words.Length ? Words[Data.Total] : Data.Total.ToString("N0", CultureInfo.InvariantCulture))} {(Data.Total == 1 ? "job" : "jobs")} finished {When}";
    private string When => (AmmanTime.Today(Now).DayNumber - Data.Day.DayNumber) switch { 0 => "today", 1 => "yesterday", _ => "on " + Data.Day.ToString("d MMMM", CultureInfo.InvariantCulture) };
    public string Date => Data.Day.ToString("dddd d MMMM yyyy", CultureInfo.InvariantCulture);
    public string Who => Data.OwnCrews ? "Your crews" : CityName;

    public string? Before => Data.Day > DayEnd.Earliest ? Link(Data.Day.AddDays(-1)) : null;
    public string? After => Data.IsToday ? null : Link(Data.Day.AddDays(1));
    private static string Link(DateOnly day) => $"/admin/day-end?date={day.ToString(DateFormat, CultureInfo.InvariantCulture)}";

    /// <summary>The Archive with the shortest of its periods that holds this day.</summary>
    public string Archive
    {
        get
        {
            var days = Data.IsToday ? $"&days={ArchivePage.Today}" : (AmmanTime.Today(Now).DayNumber - Data.Day.DayNumber) switch { < 30 => "&days=30", < 90 => "&days=90", _ => "" };
            return $"/admin/archive?outcome=fixed{days}{(Data.OwnCrews ? "&crews=mine" : "")}";
        }
    }

    /// <summary>"31 min before its deadline".</summary>
    public static string Spare(FinishedJob job) => $"{DurationText.Of(job.DueAt - job.At)} before its deadline";

    /// <summary>"First thing tomorrow", unless one of these jobs is still due later today. A late job does not change it.</summary>
    public string NextTitle =>
        Data.Tomorrow.Any(j => j.DueAt >= Now && AmmanTime.Today(j.DueAt) == AmmanTime.Today(Now)) ? "Next deadlines" : "First thing tomorrow";

    /// <summary>The deadline of one of the next jobs, in two short parts: ("Late", "by 2 h 10 min"), ("9:30 am", "tomorrow"), ("4:00 pm", "30 December").</summary>
    public (string Time, string Day, bool Late) Due(OrderRow job)
    {
        if (job.DueAt < Now) return ("Late", $"by {DurationText.Of(Now - job.DueAt)}", true);
        var day = AmmanTime.Label(job.DueAt, Now).Split(',')[0];
        return (AmmanTime.Clock(job.DueAt), day, false);
    }
}

/// <summary>
/// The road of a day on a wide screen: five jobs in a row, and every second row goes back. The places of the jobs are in css/admin/day-end.css
/// (the same numbers); a narrow screen has a straight road instead.
/// </summary>
public sealed record DayRoad(int Jobs)
{
    public const int InRow = 5, Width = 1290;
    private const int First = 76, Step = 150, Under = 104, Bend = Step / 2, Left = 150, Right = 1130;

    private int Rows => Math.Max(1, (Jobs + InRow - 1) / InRow);
    public int Height => First + (Rows - 1) * Step + Under;

    /// <summary>Until the last job.</summary>
    public string Done => To(LastX);
    /// <summary>A little further: the day goes on.</summary>
    public string Whole => To(Math.Clamp(LastX + (GoesRight(Rows - 1) ? 150 : -150), 84, 1206));

    private static bool GoesRight(int row) => row % 2 == 0;

    private double LastX
    {
        get
        {
            var place = Math.Max(0, Jobs - 1) % InRow;
            return Width * (.065 + .17 * ((GoesRight(Rows - 1) ? place : InRow - 1 - place) + .5));
        }
    }

    private string To(double end)
    {
        var road = $"M-30 {First}";
        for (var row = 0; row < Rows - 1; row++)
            road += GoesRight(row) ? $"H{Right}A{Bend} {Bend} 0 0 1 {Right} {First + (row + 1) * Step}" : $"H{Left}A{Bend} {Bend} 0 0 0 {Left} {First + (row + 1) * Step}";
        return road + "H" + end.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
