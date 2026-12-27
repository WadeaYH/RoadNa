using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Fleet;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>/admin/vehicles.</summary>
public sealed record VehiclesPage(VehiclesBoard Board, string? Words, bool? Works)
{
    public string Summary()
    {
        if (Board.Total == 0) return Board.Everything ? "Every vehicle the city has." : "The vehicles of your department.";
        var count = Board.Total == 1 ? "1 vehicle" : $"{Board.Total} vehicles";
        var text = $"{count} in {(Board.Everything ? "this city" : "your department")}.";
        return text + (Board.OutOfWork == 0 ? (Board.Total == 1 ? " It works." : " All of them work.") : $" {Board.OutOfWork} out of work.");
    }
}

/// <summary>One line of a vehicle's history. The crew pages say the same changes from the crew's side (<see cref="CrewWords"/>).</summary>
public static class VehicleWords
{
    public static string History(CrewHistoryLine line) => line.What switch
    {
        Statuses.CrewChange.VehicleAdded => "Vehicle added",
        Statuses.CrewChange.VehicleGiven => $"Given to {line.Crew}",
        Statuses.CrewChange.VehicleTaken => $"Left {line.Crew}",
        Statuses.CrewChange.OutOfWork => $"Out of work: {line.NewValue}",
        Statuses.CrewChange.Fixed => $"Fixed, after: {line.OldValue}",
        Statuses.CrewChange.PlateChanged => $"Plate changed from {line.OldValue} to {line.NewValue}",
        Statuses.CrewChange.KindChanged => $"Kind changed from {line.OldValue} to {line.NewValue}",
        Statuses.CrewChange.DepartmentChanged => $"Moved from {line.OldValue} to {line.NewValue}",
        Statuses.CrewChange.PhotoAdded => line.NewValue == "1" ? "Photo added" : $"{line.NewValue} photos added",
        Statuses.CrewChange.PhotoRemoved => "Photo removed",
        Statuses.CrewChange.PlatePhoto => $"Photo of the plate {line.NewValue}",
        _ => line.What,
    };
}
