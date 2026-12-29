using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.LiveRecords;

/// <summary>The words on a card, in the language of the question. Names of places, crews and people stay as they are written.</summary>
public sealed class LiveWords(bool arabic, DateTime now)
{
    public bool Arabic => arabic;
    public string Say(string english, string inArabic) => arabic ? inArabic : english;
    /// <summary>"Downtown, high priority, sent back". Empty parts are left out, and it starts with a capital letter.</summary>
    public string Join(params string?[] parts)
    {
        var text = string.Join(arabic ? "، " : ", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }

    public string Clock(DateTime utc) => arabic ? AmmanTime.ToLocal(utc).ToString("h:mm", CultureInfo.InvariantCulture) + (AmmanTime.ToLocal(utc).Hour < 12 ? " ص" : " م") : AmmanTime.Clock(utc);
    public string Foot(DateTime at) => Say($"Live records, {Clock(at)}", $"سجلات مباشرة، {Clock(at)}");

    public string Priority(string priority) => priority switch
    {
        Statuses.ReportPriority.Critical => Say("critical priority", "أولوية حرجة"),
        Statuses.ReportPriority.High => Say("high priority", "أولوية عالية"),
        Statuses.ReportPriority.Medium => Say("medium priority", "أولوية متوسطة"),
        _ => Say("low priority", "أولوية منخفضة"),
    };

    public string Step(string status) => status switch
    {
        Statuses.WorkOrderStatus.Assigned => Say("not started", "لم يبدأ بعد"),
        Statuses.WorkOrderStatus.OnWay => Say("crew on the way", "الفريق في الطريق"),
        Statuses.WorkOrderStatus.Arrived => Say("crew on site", "الفريق في الموقع"),
        Statuses.WorkOrderStatus.InProgress => Say("being fixed", "قيد الإصلاح"),
        Statuses.WorkOrderStatus.SentBack => Say("sent back", "أعيد إلى الفريق"),
        Statuses.WorkOrderStatus.Checking => Say("waiting for a check", "ينتظر الفحص"),
        _ => WorkStatusText.Label(status).ToLowerInvariant(),
    };

    public string Stage(string stage) => stage switch
    {
        Statuses.ReportStage.Review => Say("To review", "ينتظر المراجعة"),
        Statuses.ReportStage.Waiting => Say("Waiting for a crew", "ينتظر فريقا"),
        Statuses.ReportStage.Closed => Say("Fixed", "تم الإصلاح"),
        Statuses.ReportStage.Rejected => Say("Rejected", "مرفوض"),
        Statuses.ReportStage.Merged => Say("Joined another", "ضم إلى بلاغ آخر"),
        Statuses.ReportStage.Withdrawn => Say("Taken back", "سحبه المواطن"),
        _ => Say("With a crew", "مع فريق"),
    };

    /// <summary>The time against a deadline: "19 days late" or "3 h left".</summary>
    public string Against(DateTime due) => due < now ? Say($"{DurationText.Of(now - due)} late", $"متأخر {Span(now - due)}") : Say($"{DurationText.Of(due - now)} left", $"بقي {Span(due - now)}");
    public string Waits(DateTime since) => Say($"waiting {DurationText.Of(now - since)}", $"ينتظر منذ {Span(now - since)}");
    public string Ago(DateTime at) => Say($"{DurationText.Of(now - at)} ago", $"منذ {Span(now - at)}");
    public string Jobs(int n) => n == 0 ? Say("no jobs left", "لا أعمال متبقية") : Say($"{n} {(n == 1 ? "job" : "jobs")} left", $"بقي {Count(n, "عمل واحد", "عملان", "أعمال", "عملا")}");
    public string Date(DateTime utc) => AmmanTime.ToLocal(utc).ToString("d MMMM", CultureInfo.GetCultureInfo(arabic ? "ar-JO" : "en-US"));

    public string Shift(string? kind) => kind switch
    {
        Statuses.ShiftKind.Day => Say("Day", "صباحي"),
        Statuses.ShiftKind.Evening => Say("Evening", "مسائي"),
        Statuses.ShiftKind.OnCall => Say("On call", "تحت الطلب"),
        Statuses.ShiftKind.Off => Say("Off", "عطلة"),
        _ => Say("Not planned", "غير مخطط"),
    };

    /// <summary>"7 am to 3 pm" as the shift page says it, or null without times.</summary>
    public string? Hours(DateTime? from, DateTime? to)
    {
        if (!arabic || from is not { } start || to is not { } end) return ShiftTimes.Words(from, to);
        return $"{Short(start)} إلى {Short(end)}";
        string Short(DateTime at) => Clock(at).Replace(":00", "");
    }

    /// <summary>"today", "tomorrow", then the name of the day.</summary>
    public string Day(DateOnly day)
    {
        var from = day.DayNumber - AmmanTime.Today(now).DayNumber;
        return from switch { 0 => Say("today", "اليوم"), 1 => Say("tomorrow", "غدا"), _ => day.ToString("dddd", CultureInfo.GetCultureInfo(arabic ? "ar-JO" : "en-US")) };
    }

    private static string Span(TimeSpan span)
    {
        var minutes = (int)Math.Max(1, Math.Abs(span.TotalMinutes));
        int days = minutes / (24 * 60), hours = minutes / 60 % 24, rest = minutes % 60;
        string Days(int n) => Count(n, "يوما واحدا", "يومين", "أيام", "يوما");
        string Hours(int n) => Count(n, "ساعة", "ساعتين", "ساعات", "ساعة");
        string Minutes(int n) => Count(n, "دقيقة", "دقيقتين", "دقائق", "دقيقة");
        if (days > 0) return hours == 0 || days >= 7 ? Days(days) : $"{Days(days)} و{Hours(hours)}";
        return hours == 0 ? Minutes(rest) : rest == 0 ? Hours(hours) : $"{Hours(hours)} و{Minutes(rest)}";
    }

    private static string Count(int n, string one, string two, string few, string many) =>
        n == 1 ? one : n == 2 ? two : $"{n} {(n % 100 is >= 3 and <= 10 ? few : many)}";
}
