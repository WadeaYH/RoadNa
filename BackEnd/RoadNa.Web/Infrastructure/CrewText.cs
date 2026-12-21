namespace RoadNa.Web.Infrastructure;

/// <summary>Words and class names of the crew screens (RoadNa-redesign/mockups), so every crew view says a state the same way.</summary>
public static class CrewText
{
    /// <summary>The account role in plain words.</summary>
    public static string Role(string? role) => role switch
    {
        Statuses.AppUserRole.TeamLeader => "Team leader",
        Statuses.AppUserRole.TeamMember => "Team member",
        Statuses.AppUserRole.Supervisor => "Supervisor",
        Statuses.AppUserRole.Manager => "City manager",
        Statuses.AppUserRole.Reviewer => "Report reviewer",
        Statuses.AppUserRole.Admin => "Super admin",
        Statuses.AppUserRole.Resident => "Resident",
        _ => "Staff",
    };

    /// <summary>A job's status on a crew chip.</summary>
    public static string Status(string status) => status switch
    {
        Statuses.WorkOrderStatus.Assigned => "Assigned",
        Statuses.WorkOrderStatus.OnWay => "On the way",
        Statuses.WorkOrderStatus.Arrived => "On site",
        Statuses.WorkOrderStatus.InProgress => "In progress",
        Statuses.WorkOrderStatus.SentBack => "Sent back",
        Statuses.WorkOrderStatus.Checking => "Waiting for check",
        Statuses.WorkOrderStatus.Approved => "Approved",
        Statuses.WorkOrderStatus.Returned => "Returned",
        _ => status,
    };

    /// <summary>The chip class suffix in crew.css: <c>chip--{Chip(status)}</c>.</summary>
    public static string Chip(string status) => status switch
    {
        Statuses.WorkOrderStatus.Assigned => "assigned",
        Statuses.WorkOrderStatus.OnWay => "on-the-way",
        Statuses.WorkOrderStatus.Arrived => "arrived",
        Statuses.WorkOrderStatus.InProgress => "in-progress",
        Statuses.WorkOrderStatus.SentBack => "sent-back",
        Statuses.WorkOrderStatus.Checking => "waiting",
        Statuses.WorkOrderStatus.Approved => "approved",
        _ => "returned",
    };

    /// <summary>Priority as a word ("Medium"); the class is <c>prio--{priority}</c>.</summary>
    public static string Priority(string priority) => string.IsNullOrEmpty(priority) ? "Medium" : char.ToUpperInvariant(priority[0]) + priority[1..];

    /// <summary>Two letters for an avatar: the first name and the next name, titles such as "Eng." skipped and "Al-" dropped
    /// ("Eng. Rana Al-Khatib" gives "RK", "Yousef Bani Hani" gives "YB").</summary>
    public static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !w.EndsWith('.') && char.IsLetter(w[0])).ToList();
        if (words.Count == 0) return "";
        if (words.Count == 1) return char.ToUpperInvariant(words[0][0]).ToString();
        var second = words[1].Split('-', StringSplitOptions.RemoveEmptyEntries)[^1];
        return $"{char.ToUpperInvariant(words[0][0])}{char.ToUpperInvariant(second[0])}";
    }

    /// <summary>The first name, titles skipped ("Eng. Rana Al-Khatib" gives "Rana").</summary>
    public static string FirstName(string name) =>
        name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(w => !w.EndsWith('.')) ?? name;

    /// <summary>Turn-by-turn directions in the phone's maps app.</summary>
    public static string Directions(decimal lat, decimal lng) =>
        $"https://www.google.com/maps/dir/?api=1&destination={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)},{lng.ToString(System.Globalization.CultureInfo.InvariantCulture)}&travelmode=driving";

    /// <summary>The short place on a route stop: the first part of the address ("University St"), or the area when there is none.</summary>
    public static string ShortPlace(string? address, string area) =>
        !string.IsNullOrWhiteSpace(address) ? address.Split(',')[0].Trim() : string.IsNullOrWhiteSpace(area) ? "No place given" : area;

    /// <summary>A job title stored as a role code (old seed data) is not a trade, so it is not shown.</summary>
    public static string? JobTitle(string? title) =>
        string.IsNullOrWhiteSpace(title) || Statuses.AppUserRole.All.Contains(title) ? null : title.Trim();
}
