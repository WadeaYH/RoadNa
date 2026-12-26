namespace RoadNa.Web.Data.Entities;

/// <summary>
/// One time a resident is free: some dates, a period, or days that come back every week. It belongs to their profile ("My days")
/// or to one offer of help, never to both. The hours are only a hint for suggestions: they never stop anybody from joining.
/// Days and hours are Jordan time. The rules and the words are in Services/Volunteers/FreeTimes.cs.
/// Mirrors the <c>free_time</c> table in DataBase/database-data.js.
/// </summary>
public class FreeTime
{
    public int Id { get; set; }
    /// <summary>The profile it belongs to (the resident's own id), or null for the time of an offer.</summary>
    public int? UserId { get; set; }
    public int? OfferId { get; set; }
    /// <summary>One of: dates, period, repeat (see Infrastructure/Statuses.Values.cs).</summary>
    public string Kind { get; set; } = "";
    /// <summary>The first day. For <c>repeat</c>, the first day it happens: "every second week" counts from that week.</summary>
    public DateOnly StartsOn { get; set; }
    /// <summary>The last day, or null for a repeat that goes on.</summary>
    public DateOnly? EndsOn { get; set; }
    /// <summary>Only for <c>repeat</c>: the days of the week as bits, Sunday = 1, Monday = 2, ... Saturday = 64. Otherwise 0.</summary>
    public byte Weekdays { get; set; }
    /// <summary>Only for <c>repeat</c>: 1 = every week, 2 = every second week. Otherwise 1.</summary>
    public byte EveryWeeks { get; set; } = 1;
    /// <summary>Minutes after midnight, or null (both) for any time. The end is at most 1440, midnight of the same day.</summary>
    public short? FromMinute { get; set; }
    public short? ToMinute { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public VolunteerProfile? Profile { get; set; }
    public VolunteerOffer? Offer { get; set; }
    /// <summary>Only for <c>dates</c>.</summary>
    public List<FreeTimeDate> Dates { get; set; } = [];
}

/// <summary>One picked date. Mirrors the <c>free_time_date</c> table.</summary>
public class FreeTimeDate
{
    public int FreeTimeId { get; set; }
    public DateOnly Day { get; set; }

    public FreeTime FreeTime { get; set; } = null!;
}
