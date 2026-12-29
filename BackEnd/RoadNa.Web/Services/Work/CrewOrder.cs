using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Work;

/// <summary>Why a job stands where it stands. One reason for a job, never two. Null: only its deadline, which every page shows anyway.</summary>
public enum CrewReason { Emergency, SentBack, Late, Soon, Paused, Close }

/// <summary>The place of one job in its crew's order. <see cref="Number"/> starts at 1. <see cref="Group"/> (see <see cref="CrewOrder"/>) only sorts the jobs of several crews beside each other.</summary>
public sealed record CrewTurn(int OrderId, int TeamId, int Number, int Group, CrewReason? Reason, DateTime DueAt)
{
    /// <summary>"Emergency", "Sent back", "Late", "2 h left", "Paused for an emergency" or "Close to you". On a staff page, where "you" is somebody else: "Close to the crew".</summary>
    public string? Words(DateTime now, bool forStaff = false) => Reason switch
    {
        CrewReason.Emergency => "Emergency",
        CrewReason.SentBack => "Sent back",
        CrewReason.Late => "Late",
        CrewReason.Soon => Left(DueAt - now),
        CrewReason.Paused => "Paused for an emergency",
        CrewReason.Close => forStaff ? "Close to the crew" : "Close to you",
        _ => null,
    };

    private static string Left(TimeSpan left) => left.TotalMinutes >= 60
        ? $"{((int)left.TotalHours).ToString(CultureInfo.InvariantCulture)} h left"
        : $"{Math.Max(1, (int)left.TotalMinutes).ToString(CultureInfo.InvariantCulture)} min left";
}

/// <summary>
/// The order in which a crew does its jobs. This is the only place where it is decided: Today, My tasks, the chat, the maps and the staff pages all ask here,
/// and no AI has a say in it.
/// <para>The job they are on, an emergency, a job that was sent back. Then what is late or has less than <see cref="SoonHours"/> hours left, the nearest deadline first.
/// Then a job that was stopped for an emergency. Then day by day: on the same day a job within <see cref="CloseMeters"/> metres goes before the others.</para>
/// </summary>
public static class CrewOrder
{
    public const int SoonHours = 3;
    /// <summary>In a straight line from where the crew is, or from the job it is on. Never from one job to the next.</summary>
    public const double CloseMeters = 1000;
    /// <summary>An older place of the vehicle says nothing about where the crew is.</summary>
    public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);

    internal const int OnIt = 0, Emergency = 1, SentBack = 2, Soon = 3, Paused = 4, Later = 5;
    private static readonly string[] Active = [Statuses.WorkOrderStatus.InProgress, Statuses.WorkOrderStatus.Arrived, Statuses.WorkOrderStatus.OnWay];

    public static IReadOnlyList<CrewTurn> Sort(IReadOnlyCollection<CrewJobPoint> jobs, CrewPlace? vehicle, DateTime now)
    {
        var place = PlaceOfJob(jobs) ?? vehicle;
        bool Close(CrewJobPoint j) => GroupOf(j, now) == Later && place is not null && Meters(place, j) <= CloseMeters;
        // "Close to you" is a reason only when the nearness really moved the job up: another one of that day has an earlier deadline and stands behind it.
        bool Moved(CrewJobPoint j) => jobs.Any(o => GroupOf(o, now) == Later && DayOf(o) == DayOf(j) && !Close(o) && (o.DueAt, o.OrderId).CompareTo((j.DueAt, j.OrderId)) < 0);

        return jobs.OrderBy(j => GroupOf(j, now))
            .ThenBy(j => GroupOf(j, now) == OnIt ? Array.IndexOf(Active, j.Status) : 0)
            .ThenBy(j => GroupOf(j, now) == Later ? DayOf(j) : DateOnly.MinValue)
            .ThenBy(j => Close(j) ? 0 : 1)
            .ThenBy(j => j.DueAt).ThenBy(j => j.OrderId)
            .Select((j, i) => new CrewTurn(j.OrderId, j.TeamId, i + 1, GroupOf(j, now), GroupOf(j, now) switch
            {
                OnIt => null,
                Emergency => CrewReason.Emergency,
                SentBack => CrewReason.SentBack,
                Soon => j.DueAt < now ? CrewReason.Late : CrewReason.Soon,
                Paused => CrewReason.Paused,
                _ => Close(j) && Moved(j) ? CrewReason.Close : null,
            }, j.DueAt)).ToList();
    }

    /// <summary>True when the place of the vehicle can change the order: the crew is on no job, and two jobs that can wait have their deadline on the same day.</summary>
    public static bool NeedsVehicle(IReadOnlyCollection<CrewJobPoint> jobs, DateTime now) =>
        PlaceOfJob(jobs) is null && jobs.Where(j => GroupOf(j, now) == Later).GroupBy(DayOf).Any(d => d.Count() > 1);

    /// <summary>
    /// The moment the order was last worked out: the last thing that happened to the crew's jobs, or a job that came under <see cref="SoonHours"/> hours.
    /// The vehicle's place at that moment counts, not its place now, so the list does not jump while the crew drives.
    /// </summary>
    public static DateTime? WorkedOutAt(IReadOnlyCollection<CrewJobPoint> jobs, DateTime? lastChange, DateTime now) =>
        jobs.Select(j => j.DueAt.AddHours(-SoonHours)).Where(at => at <= now).Select(at => (DateTime?)at).Append(lastChange).Max();

    private static int GroupOf(CrewJobPoint j, DateTime now) =>
        Active.Contains(j.Status) ? OnIt
        : j.Priority == Statuses.ReportPriority.Critical ? Emergency
        : j.Status == Statuses.WorkOrderStatus.SentBack ? SentBack
        : j.DueAt < now.AddHours(SoonHours) ? Soon
        : j.Paused ? Paused : Later;

    private static CrewPlace? PlaceOfJob(IEnumerable<CrewJobPoint> jobs) =>
        jobs.Where(j => Active.Contains(j.Status)).OrderBy(j => Array.IndexOf(Active, j.Status)).Select(j => new CrewPlace(j.Lat, j.Lng)).FirstOrDefault();

    private static double Meters(CrewPlace from, CrewJobPoint to)
    {
        double x = (double)(to.Lng - from.Lng) * Math.Cos((double)from.Lat * Math.PI / 180), y = (double)(to.Lat - from.Lat);
        return Math.Sqrt(x * x + y * y) * 111_320;
    }

    private static DateOnly DayOf(CrewJobPoint j) => AmmanTime.Today(j.DueAt);
}

/// <summary>The turns of a page, by the number of the job.</summary>
public sealed class CrewTurns(IReadOnlyDictionary<int, CrewTurn> turns)
{
    public CrewTurn? Of(int orderId) => turns.GetValueOrDefault(orderId);

    /// <summary>The numbers of all the jobs, in order.</summary>
    public IReadOnlyList<int> Ids => InOrder(turns.Keys, id => id);

    /// <summary>One crew: its order. Several crews: what they are on, then every emergency and so on by deadline, with each crew's jobs still in its own order.
    /// Jobs that wait for a check have no turn and come last.</summary>
    public IReadOnlyList<T> InOrder<T>(IEnumerable<T> items, Func<T, int> orderId) =>
        items.Select(i => (Item: i, Turn: Of(orderId(i)))).OrderBy(x => x.Turn is null).ThenBy(x => x.Turn?.Group)
            .ThenBy(x => x.Turn is null or { Group: CrewOrder.OnIt } ? DateOnly.MinValue : AmmanTime.Today(x.Turn.DueAt))
            .ThenBy(x => x.Turn is null or { Group: CrewOrder.OnIt or CrewOrder.Later } ? DateTime.MinValue : x.Turn.DueAt)
            .ThenBy(x => x.Turn?.Number).ThenBy(x => x.Turn?.DueAt).ThenBy(x => orderId(x.Item)).Select(x => x.Item).ToList();
}

public interface ICrewOrderService
{
    /// <summary>The order of these crews' jobs, or of every crew of the city.</summary>
    Task<CrewTurns> GetAsync(IReadOnlyCollection<int>? teamIds = null);
}

public sealed class CrewOrderService(ICrewOrderRepository jobs, TimeProvider clock) : ICrewOrderService
{
    public async Task<CrewTurns> GetAsync(IReadOnlyCollection<int>? teamIds = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var crews = (await jobs.ListJobsAsync(teamIds)).GroupBy(j => j.TeamId).ToDictionary(g => g.Key, g => g.ToList());
        var asked = crews.Where(c => CrewOrder.NeedsVehicle(c.Value, now)).Select(c => c.Key).ToList();
        if (asked.Count > 0) asked = await jobs.ListTrackedAsync(asked);   // the vehicles that never sent a place cannot help
        var changes = asked.Count == 0 ? [] : await jobs.LastChangesAsync(asked);

        var turns = new Dictionary<int, CrewTurn>();
        foreach (var (team, own) in crews)
        {
            CrewPlace? place = null;
            if (asked.Contains(team) && CrewOrder.WorkedOutAt(own, changes.TryGetValue(team, out var last) ? last : null, now) is { } at)
                place = await jobs.FindPlaceAsync(team, at - CrewOrder.Fresh, at);
            foreach (var turn in CrewOrder.Sort(own, place, now)) turns[turn.OrderId] = turn;
        }
        return new CrewTurns(turns);
    }
}
