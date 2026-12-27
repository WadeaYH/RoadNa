using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Work;

/// <summary>Which photos of a job may still be removed. The page asks here to draw the button, and the service asks again before it removes one.</summary>
public static class CrewPhotoRules
{
    public const string ShowsBefore = "This photo shows the place before the work, so it stays.";
    public const string AlreadySeen = "Your supervisor already looked at this photo, so it stays.";

    /// <summary>Why this photo must stay, or null when it may go. A before photo taken after the work started does not show the place as it was, so it does not count.</summary>
    public static string? WhyItStays(WorkPhoto photo, IEnumerable<WorkPhoto> all, DateTime? startedAt, DateTime? lastCheckAt)
    {
        if (lastCheckAt is not null && photo.TakenAt <= lastCheckAt) return AlreadySeen;
        bool ShowsThePlace(WorkPhoto p) => p.Kind == Statuses.WorkPhotoKind.Before && p.TakenAt <= startedAt;
        return ShowsThePlace(photo) && !all.Any(p => p.Id != photo.Id && ShowsThePlace(p)) ? ShowsBefore : null;
    }

    /// <summary>The first time the crew pressed "Start work" on this job.</summary>
    public static DateTime? StartedAt(IEnumerable<WorkOrderEvent> events) =>
        events.Where(e => e.Step == Statuses.WorkOrderEventStep.InProgress).Select(e => (DateTime?)e.CreatedAt).Min();
}
