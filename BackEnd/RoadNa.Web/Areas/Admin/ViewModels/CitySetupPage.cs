using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Cities;

namespace RoadNa.Web.Areas.Admin.ViewModels;

public sealed record SetupStep(int Number, string Name, string About, bool Done);
/// <summary>One line of the last look. <paramref name="Step"/> is where it is put right.</summary>
public sealed record SetupCheck(bool Ok, string Name, string About, int Step);

/// <summary>
/// "Open a new city": five steps, one shown at a time (?step=). <see cref="City"/> is null on the first page, where a city is chosen or added.
/// </summary>
public sealed record CitySetupPage(CitySetup? City, IReadOnlyList<WaitingCity> Waiting, int Step, bool EmailOn, bool IsDevelopment)
{
    public const int Last = 5;

    public string Title => City is { Live: true } ? $"Set up {City.ShortName}" : "Open a new city";
    public string Intro => City is { Live: true }
        ? "This city is open. What you change here counts at once."
        : "Five steps. You can stop and come back, nothing is open until the last one.";

    public IReadOnlyList<SetupStep> Steps =>
    [
        new(1, "The city", "Name and code", City is not null),
        new(2, "Border and areas", "Where reports are accepted", City?.Check.PlaceReady == true),
        new(3, "Departments", "Who fixes what", City?.Check.KindsLeft.Count == 0),
        new(4, "The first people", "A manager to start", City?.Check.HasManager == true),
        new(5, "Check and open", "One last look", City?.Live == true),
    ];

    /// <summary>The first step that still needs something.</summary>
    public static int NextStep(CitySetup city) =>
        !city.Check.PlaceReady ? 2 : city.Check.KindsLeft.Count > 0 ? 3 : !city.Check.HasManager ? 4 : 5;

    public string Link(int step) => $"/admin/municipalities/setup/{City!.Id}?step={step}";

    public IReadOnlyList<SetupCheck> Checks
    {
        get
        {
            var check = City!.Check;
            var inside = check.AreasInside.Count;
            return
            [
                new(check.HasBorder, "Border", check.HasBorder ? "Reports are accepted only inside it" : "It has no border yet", 2),
                new(inside > 0, "Areas", inside > 0 ? $"{Count(inside, "area", "areas")} to choose from at sign up" : "At least one area must be inside the border", 2),
                new(check.KindsLeft.Count == 0, "Departments", check.KindsLeft.Count == 0 ? "Every kind of problem has one" : $"Nobody fixes: {string.Join(", ", check.KindsLeft)}", 3),
                new(!check.Live || check.DeadlinesLeft.Count == 0, "Deadlines", check.DeadlinesLeft.Count == 0 ? "Every priority has its hours"
                    : check.Live ? $"No hours for: {string.Join(", ", check.DeadlinesLeft)}" : "The usual hours are saved when the city opens", 3),
                new(check.ManagerSignedIn, "Manager", check.ManagerSignedIn ? "Has signed in" : check.HasManager ? "Has not signed in yet" : "The city needs a manager", 4),
            ];
        }
    }

    public static string RoleName(string role) => role switch
    {
        Statuses.AppUserRole.Manager => "Manager",
        Statuses.AppUserRole.Reviewer => "Reviewer",
        Statuses.AppUserRole.Supervisor => "Supervisor",
        Statuses.AppUserRole.TeamLeader => "Team leader",
        Statuses.AppUserRole.TeamMember => "Team member",
        _ => role,
    };

    public static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

    /// <summary>What the map script reads.</summary>
    public object MapData => new { city = City!.Id, name = City.ShortName, live = City.Live, center = City.Center, known = City.Border is not null || City.Areas.Count > 0 || CityCenters.Find(City.Code) is not null, border = City.Border, areas = City.Areas };
}
