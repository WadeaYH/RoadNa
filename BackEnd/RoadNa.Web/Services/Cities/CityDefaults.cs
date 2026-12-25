using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Cities;

/// <summary>
/// What a city starts with when it has nothing of its own: five departments, which kinds of problem each fixes, and the hours
/// promised for each priority. The super admin changes all of it before the city opens; the manager changes the hours later.
/// </summary>
public static class CityDefaults
{
    // Department name -> the categories it fixes.
    public static readonly IReadOnlyList<(string Department, string[] Categories)> Departments =
    [
        ("Roads Department", ["Roads & Potholes", "Sidewalks & Signs"]),
        ("Lighting Division", ["Lights & Signals"]),
        ("Sanitation Department", ["Rubbish & Debris"]),
        ("Parks Department", ["Parks & Trees"]),
        ("Drainage & Water Authority", ["Water & Drains"]),
    ];

    // Priority -> (hours to respond, hours to fix).
    public static readonly IReadOnlyList<(string Priority, short Respond, short Fix)> Deadlines =
    [
        (Statuses.SlaTargetPriority.Critical, 1, 4),
        (Statuses.SlaTargetPriority.High, 4, 72),
        (Statuses.SlaTargetPriority.Medium, 24, 168),
        (Statuses.SlaTargetPriority.Low, 48, 336),
    ];
}
