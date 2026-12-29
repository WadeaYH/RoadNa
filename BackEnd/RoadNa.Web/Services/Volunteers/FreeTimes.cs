using System.Globalization;
using System.Text.Json;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>
/// One time as the page sends it (js/time-pick.js). <see cref="Id"/> alone means a time of "My days" that is already saved.
/// <see cref="Days"/> are days of the week, Sunday = 0. <see cref="From"/> and <see cref="Until"/> are dates, the minutes are after midnight.
/// </summary>
public sealed record FreeTimeInput(int? Id = null, string? Kind = null, IReadOnlyList<DateOnly>? Dates = null, DateOnly? From = null, DateOnly? Until = null,
    IReadOnlyList<int>? Days = null, int EveryWeeks = 1, int? FromMinute = null, int? ToMinute = null);

/// <summary>A saved time as the resident's page shows it. <see cref="Days"/> is empty for dates and periods.</summary>
public sealed record FreeTimeCard(int Id, string Words, bool Over, IReadOnlyList<int> Days, int? FromMinute, int? ToMinute);

/// <summary>
/// The rules and the words of "when are you free", for "My days" and for an offer of help. Days are Jordan days and the week starts on Sunday.
/// The hours are a hint: nothing here, or anywhere else, stops a person because of them. A time never goes past midnight:
/// somebody who helps from 10 pm to 2 am adds two times.
/// </summary>
public static class FreeTimes
{
    public const int MaxTimes = 10;
    public const int MaxDates = 31;
    /// <summary>How far ahead a date can be.</summary>
    public const int MaxDaysAhead = 366;
    private const int MaxJson = 20_000;
    private const int Weekend = 0b1100000, Workdays = 0b0011111, EveryDay = 0b1111111;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The times of a form field, or null when it cannot be read.</summary>
    public static IReadOnlyList<FreeTimeInput>? Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        if (json.Length > MaxJson) return null;
        try { return JsonSerializer.Deserialize<List<FreeTimeInput>>(json, Json) is { } list && list.All(t => t is not null) ? list : null; }
        catch (JsonException) { return null; }
    }

    /// <summary>Checks the times and turns them into rows. A time with an id is taken from <paramref name="saved"/> as it is, also when it has started.</summary>
    public static Result<List<FreeTime>> Make(IReadOnlyCollection<FreeTimeInput> inputs, IReadOnlyCollection<FreeTime> saved, DateTime nowUtc)
    {
        if (inputs.Count > MaxTimes) return Result<List<FreeTime>>.Fail($"You can add up to {MaxTimes} times. Remove one first.");
        var today = AmmanTime.Today(nowUtc);
        var made = new List<FreeTime>();
        foreach (var input in inputs)
        {
            var one = input.Id is int id
                ? saved.FirstOrDefault(t => t.Id == id) is { } known ? Result<FreeTime>.Ok(known) : Result<FreeTime>.Fail("One of your times is not there any more. Load the page again.")
                : New(input, today);
            if (!one.Succeeded) return Result<List<FreeTime>>.Fail(one.Error);
            if (made.Any(t => Same(t, one.Value))) return Result<List<FreeTime>>.Fail("You already added this time.");
            one.Value.CreatedAt = input.Id is null ? nowUtc : one.Value.CreatedAt;
            made.Add(one.Value);
        }
        return Result<List<FreeTime>>.Ok(made);
    }

    /// <summary>The same time as a new row, for an offer that uses a time of "My days".</summary>
    public static FreeTime Copy(FreeTime t, DateTime nowUtc) => new()
    {
        Kind = t.Kind, StartsOn = t.StartsOn, EndsOn = t.EndsOn, Weekdays = t.Weekdays, EveryWeeks = t.EveryWeeks, FromMinute = t.FromMinute, ToMinute = t.ToMinute,
        CreatedAt = nowUtc, Dates = t.Dates.Select(d => new FreeTimeDate { Day = d.Day }).ToList(),
    };

    public static bool Over(FreeTime t, DateOnly today) => t.EndsOn < today;

    /// <summary>Is the person free on this day? The hours do not count.</summary>
    public static bool Covers(FreeTime t, DateOnly day)
    {
        if (day < t.StartsOn || day > t.EndsOn) return false;
        return t.Kind switch
        {
            Statuses.FreeTimeKind.Dates => t.Dates.Any(d => d.Day == day),
            Statuses.FreeTimeKind.Period => true,
            _ => (t.Weekdays & Bit((int)day.DayOfWeek)) != 0 && (SundayOf(day).DayNumber - SundayOf(t.StartsOn).DayNumber) / 7 % t.EveryWeeks == 0,
        };
    }

    public static FreeTimeCard Card(FreeTime t, DateOnly today) => new(t.Id, Words(t, today), Over(t, today), Days(t.Weekdays), t.FromMinute, t.ToMinute);

    /// <summary>For other people: the times that are not over yet, in words.</summary>
    public static List<string> Lines(IEnumerable<FreeTime> times, DateOnly today) =>
        times.Where(t => !Over(t, today)).OrderBy(t => t.Id).Select(t => Words(t, today)).ToList();

    /// <summary>"Every Sunday and Monday, until 31 January, about 4:00 pm to 7:00 pm". js/time-pick.js says the same while the person chooses.</summary>
    public static string Words(FreeTime t, DateOnly today)
    {
        var days = t.Kind switch
        {
            Statuses.FreeTimeKind.Dates => DateWords(t.Dates.Select(d => d.Day).Order().ToList(), today),
            Statuses.FreeTimeKind.Period => t.StartsOn == t.EndsOn ? DateWords([t.StartsOn], today) : $"From {Date(t.StartsOn, today)} to {Date(t.EndsOn!.Value, today)}",
            _ => RepeatWords(t.Weekdays, t.EveryWeeks) + (t.EveryWeeks == 2 && Next(t, today) is DateOnly next ? $", next on {Date(next, today)}" : "") + (t.EndsOn is DateOnly end ? $", until {Date(end, today)}" : ""),
        };
        return $"{days}, {(t.FromMinute is short from && t.ToMinute is short to ? $"about {Clock(from)} to {Clock(to)}" : "any time")}";
    }

    // "Every second week" says which week only together with a date.
    private static DateOnly? Next(FreeTime t, DateOnly today)
    {
        var from = t.StartsOn > today ? t.StartsOn : today;
        for (var day = from; day <= from.AddDays(14); day = day.AddDays(1)) if (Covers(t, day)) return day;
        return null;
    }

    private static string DateWords(List<DateOnly> days, DateOnly today)
    {
        if (days.Count == 1) return $"On {days[0].ToString("dddd", CultureInfo.InvariantCulture)} {Date(days[0], today)}";
        const int shown = 4;
        if (days.Count <= shown) return $"On {Join(days.Select(d => Date(d, today)).ToList())}";
        return $"On {string.Join(", ", days.Take(shown - 1).Select(d => Date(d, today)))} and {days.Count - shown + 1} more days";
    }

    private static string RepeatWords(byte weekdays, byte everyWeeks) => (weekdays, everyWeeks) switch
    {
        (EveryDay, 1) => "Every day",
        (EveryDay, _) => "Every day of every second week",
        (Weekend, 1) => "Every weekend",
        (Weekend, _) => "Every second weekend",
        (Workdays, 1) => "Every weekday",
        (Workdays, _) => "Every weekday of every second week",
        (_, 1) => $"Every {Join(Names(weekdays))}",
        _ => $"Every second week on {Join(Names(weekdays))}",
    };

    private static Result<FreeTime> New(FreeTimeInput input, DateOnly today)
    {
        var last = today.AddDays(MaxDaysAhead);
        var (from, to) = (input.FromMinute, input.ToMinute);
        if (from is null != to is null) return Fail("Choose both hours, or any time.");
        if (from is int a && to is int b && (a < 0 || b > 1440 || a % 30 != 0 || b % 30 != 0 || b <= a)) return Fail("The end must be later than the start, on the same day.");

        var time = new FreeTime { Kind = input.Kind ?? "", FromMinute = (short?)from, ToMinute = (short?)to };
        switch (input.Kind)
        {
            case Statuses.FreeTimeKind.Dates:
                var dates = (input.Dates ?? []).Distinct().Order().ToList();
                if (dates.Count == 0) return Fail("Pick at least one day on the calendar.");
                if (dates.Count > MaxDates) return Fail($"Pick up to {MaxDates} days. For more, choose a period or days that repeat.");
                if (dates[0] < today) return Fail("Pick a day that is not over yet.");
                if (dates[^1] > last) return Fail("Pick days in the next 12 months.");
                (time.StartsOn, time.EndsOn) = (dates[0], dates[^1]);
                time.Dates = dates.Select(d => new FreeTimeDate { Day = d }).ToList();
                return Result<FreeTime>.Ok(time);

            case Statuses.FreeTimeKind.Period:
                if (input.From is not DateOnly first || input.Until is not DateOnly end) return Fail("Choose the first and the last day.");
                if (first < today) return Fail("Pick a day that is not over yet.");
                if (end < first) return Fail("The last day is before the first day.");
                if (end > last) return Fail("Pick days in the next 12 months.");
                (time.StartsOn, time.EndsOn) = (first, end);
                return Result<FreeTime>.Ok(time);

            case Statuses.FreeTimeKind.Repeat:
                var days = input.Days ?? [];
                if (days.Count == 0 || days.Any(d => d is < 0 or > 6)) return Fail("Choose at least one day of the week.");
                if (input.EveryWeeks is not (1 or 2)) return Fail("Choose every week or every second week.");
                var wanted = input.EveryWeeks == 2 ? input.From ?? today : today;   // "every week" needs no first week
                if (wanted < today) return Fail("Pick a day that is not over yet.");
                if (wanted > last || input.Until > last) return Fail("Pick days in the next 12 months.");
                var bits = days.Aggregate(0, (sum, d) => sum | Bit(d));
                var start = wanted;
                while ((bits & Bit((int)start.DayOfWeek)) == 0) start = start.AddDays(1);
                if (input.Until < start) return Fail("The end date is before the first of these days.");
                (time.StartsOn, time.EndsOn, time.Weekdays, time.EveryWeeks) = (start, input.Until, (byte)bits, (byte)input.EveryWeeks);
                return Result<FreeTime>.Ok(time);

            default:
                return Fail("Choose days, a period or a repeat.");
        }
        static Result<FreeTime> Fail(string error) => Result<FreeTime>.Fail(error);
    }

    // The start of a weekly repeat says nothing by itself, so "every Monday" of today and of last month are the same time.
    private static bool Same(FreeTime a, FreeTime b) =>
        a.Kind == b.Kind && a.EndsOn == b.EndsOn && a.Weekdays == b.Weekdays && a.EveryWeeks == b.EveryWeeks && a.FromMinute == b.FromMinute && a.ToMinute == b.ToMinute
        && (a.StartsOn == b.StartsOn || a is { Kind: Statuses.FreeTimeKind.Repeat, EveryWeeks: 1 }) && a.Dates.Select(d => d.Day).Order().SequenceEqual(b.Dates.Select(d => d.Day).Order());

    private static int Bit(int day) => 1 << day;
    private static DateOnly SundayOf(DateOnly day) => day.AddDays(-(int)day.DayOfWeek);
    private static List<int> Days(byte weekdays) => Enumerable.Range(0, 7).Where(d => (weekdays & Bit(d)) != 0).ToList();
    private static List<string> Names(byte weekdays) => Days(weekdays).Select(d => ((DayOfWeek)d).ToString()).ToList();
    private static string Join(List<string> words) => words.Count == 1 ? words[0] : $"{string.Join(", ", words.Take(words.Count - 1))} and {words[^1]}";

    /// <summary>"31 January", with the year only when it could be read as another one.</summary>
    /// <summary>"10 January", with the year when it is far away.</summary>
    public static string Date(DateOnly day, DateOnly today) =>
        day.ToString(Math.Abs(day.DayNumber - today.DayNumber) > 300 ? "d MMMM yyyy" : "d MMMM", CultureInfo.InvariantCulture);

    /// <summary>"9:30 am". Midnight has its own word.</summary>
    public static string Clock(int minutes) => minutes is 0 or 1440 ? "midnight" : DateTime.MinValue.AddMinutes(minutes).ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant();
}
