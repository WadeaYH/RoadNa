using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>/admin/crews.</summary>
public sealed record CrewsPage(CrewsBoard Board)
{
    /// <summary>The groups of the board, in the order a day goes. A group with no crew is not drawn.</summary>
    public IEnumerable<(string Key, string Name, IReadOnlyList<CrewCard> Cards)> Groups() =>
        new[] { (CrewState.Emergency, "urgent", CrewRules.EmergencyLabel), (CrewState.OnTheWay, "way", "On the way"), (CrewState.OnTheJob, "job", "On the job"), (CrewState.Checking, "check", "Waiting for check"), (CrewState.Free, "free", "Free") }
            .Select(g => (Key: g.Item2, Name: g.Item3, Cards: (IReadOnlyList<CrewCard>)Board.Crews.Where(c => c.State == g.Item1).ToList()))
            .Where(g => g.Cards.Count > 0);

    public string Summary()
    {
        var count = Board.Open == 1 ? "1 crew" : $"{Board.Open} crews";
        var text = Board.Everything ? $"{count} in this city." : $"You check {count}.";
        if (Board.Short > 0) text += Board.Short == 1 ? " 1 needs another member." : $" {Board.Short} need more members.";
        return text;
    }
}

/// <summary>/admin/crews/details/{id}. <see cref="Figures"/> is null for a closed crew.</summary>
public sealed record CrewDetailsPage(CrewSheet Sheet, bool IsAdmin, CrewFigures? Figures = null);

/// <summary>/admin/crews/new.</summary>
public sealed record NewCrewPage(NewCrewSheet Sheet, bool IsAdmin);

/// <summary>/admin/people. <see cref="Person"/> opens that person's move box when the page loads.</summary>
public sealed record PeoplePage(PeopleBoard Board, string? Words, bool Free, int? Person)
{
    public bool CanMove(PersonRow row) => Board.Everything || !row.IsLeader;
}

/// <summary>Words the crew pages share.</summary>
public static class CrewWords
{
    public static string Day(DateTime utc) => AmmanTime.ToLocal(utc).ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    public static string Moment(DateTime utc) => AmmanTime.ToLocal(utc).ToString("d MMM, h:mm tt", CultureInfo.InvariantCulture).Replace("AM", "am").Replace("PM", "pm");

    public static (string Text, string Chip) State(CrewState state) => state switch
    {
        CrewState.Emergency => (CrewRules.EmergencyLabel, "chip--critical"),
        CrewState.OnTheWay => ("On the way", "chip--validated"),
        CrewState.OnTheJob => ("On the job", "chip--progress"),
        CrewState.Checking => ("Waiting for check", "chip--check"),
        _ => ("Free", "chip--resolved"),
    };

    /// <summary>The line under a job: how long is left, or that the supervisor has it now.</summary>
    public static (string Text, bool Late) Due(CrewJob job)
    {
        if (job.Status == Statuses.WorkOrderStatus.Checking) return ("Waiting for the supervisor", false);
        var (amount, word) = CrewText.TimeLeft(job.DueAt, DateTime.UtcNow);
        return ($"{amount} {word}", word == "late");
    }

    /// <summary>Why the job stands there, when the chip and the time beside it do not say it already.</summary>
    public static string? Why(CrewTurn? turn) => turn?.Reason is CrewReason.Emergency or CrewReason.Paused or CrewReason.Close ? turn.Words(DateTime.UtcNow, forStaff: true) : null;

    public static string Kind(string kind) => CrewText.Vehicle(kind).Name;

    public static string History(CrewHistoryLine line) => line.What switch
    {
        Statuses.CrewChange.Created => "Crew made",
        Statuses.CrewChange.Closed => "Crew closed",
        Statuses.CrewChange.Renamed => $"Renamed from {line.OldValue} to {line.NewValue}",
        Statuses.CrewChange.LeaderChanged => $"{line.NewValue} became the leader, after {line.OldValue}",
        Statuses.CrewChange.SupervisorChanged => $"{line.NewValue} became the supervisor, after {line.OldValue}",
        Statuses.CrewChange.VehicleGiven => $"Got vehicle {line.NewValue}",
        Statuses.CrewChange.VehicleTaken => $"Vehicle {line.OldValue} left the crew",
        Statuses.CrewChange.MemberJoined => line.OldValue is null or "No crew" ? $"{line.Person} joined" : $"{line.Person} joined from {line.OldValue}",
        Statuses.CrewChange.MemberLeft => line.NewValue is null or "No crew" ? $"{line.Person} left" : $"{line.Person} moved to {line.NewValue}",
        Statuses.CrewChange.OutOfWork => $"Vehicle {line.Plate} out of work: {line.NewValue}",
        Statuses.CrewChange.Fixed => $"Vehicle {line.Plate} fixed",
        Statuses.CrewChange.PlateChanged => $"Vehicle plate changed from {line.OldValue} to {line.NewValue}",
        Statuses.CrewChange.KindChanged => $"Vehicle kind changed from {line.OldValue} to {line.NewValue}",
        _ => line.What,
    };
}
