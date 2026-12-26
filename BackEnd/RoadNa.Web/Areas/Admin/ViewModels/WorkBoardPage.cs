using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>One card as the page draws it. <paramref name="Late"/>: past its deadline, or without a crew past the time to answer.</summary>
public sealed record BoardCard(BoardRow Row, string Column, string Href, string Time, bool Late)
{
    public string Priority => char.ToUpperInvariant(Row.Priority[0]) + Row.Priority[1..];
    /// <summary>A report that waits has no crew, also when a crew gave it back.</summary>
    public string? Crew => WorkColumn.HasNoCrew(Column) ? null : Row.Team;

    public static BoardCard From(BoardRow r, string column, string role, DateTime now)
    {
        var late = column != WorkColumn.Done && r.Limit < now;
        return new BoardCard(r, column, WorkBoardLinks.ForCard(column, r.Reference, r.OrderId, role), TimeOf(r, column, late, now), late);
    }

    // Two words for two rules, as on the maps: a job is "late", a report without a crew waits "too long".
    private static string TimeOf(BoardRow r, string column, bool late, DateTime now) => column switch
    {
        WorkColumn.Review or WorkColumn.Waiting => $"Waiting {DurationText.Of(now - r.CreatedAt)}{(late ? ", too long" : "")}",
        WorkColumn.Done => $"Closed at {AmmanTime.Clock(r.ClosedAt ?? now)}",
        _ when late => $"{DurationText.Of(now - r.Limit!.Value)} late",
        WorkColumn.Check when r.SentAt is DateTime sent => $"Sent {AmmanTime.Label(sent, now)}",
        _ when r.Limit is DateTime due => $"Due {AmmanTime.Label(due, now)}",
        _ => $"Reported {AmmanTime.Label(r.CreatedAt, now)}",
    };
}

/// <summary>One column. <paramref name="More"/>: the list with everything the column does not show.</summary>
public sealed record BoardColumn(string Key, string Name, string Line, string Empty, int Count, IReadOnlyList<BoardCard> Cards, IReadOnlyList<(string Text, string Href)> More);

/// <summary>The Work board. <paramref name="Open"/> is the column a phone shows first.</summary>
public sealed record WorkBoardPage(IReadOnlyList<BoardColumn> Columns, bool OnlyTheirCrews, string Open)
{
    public static WorkBoardPage From(WorkBoard board, string role, string? asked, DateTime now)
    {
        var columns = WorkColumn.All.Select(key =>
        {
            var count = board.Counts.Of(key);
            var cards = board.Cards[key].Select(r => BoardCard.From(r, key, role, now)).ToList();
            var (name, line, empty) = Words(key, board.OnlyTheirCrews);
            return new BoardColumn(key, name, line, empty, count, cards, WorkBoardLinks.ForMore(key, count - cards.Count, count, board.GivenBack, role));
        }).ToList();
        // Without a choice, a phone opens the step this person works on.
        var open = WorkColumn.All.Contains(asked) ? asked! : role == Statuses.AppUserRole.Supervisor ? WorkColumn.Check : WorkColumn.Review;
        return new WorkBoardPage(columns, board.OnlyTheirCrews, open);
    }

    private static (string Name, string Line, string Empty) Words(string key, bool theirs) => key switch
    {
        WorkColumn.Review => ("To review", "The reviewer looks first", "Nothing waits for a review"),
        WorkColumn.Waiting => ("Waiting for a crew", "Accepted, no crew yet", "Nothing waits for a crew"),
        WorkColumn.Fixing => ("Being fixed", theirs ? "Your crews" : "A crew has it", theirs ? "Your crews have no jobs" : "No crew has a job"),
        WorkColumn.Check => ("To check", theirs ? "Your crews" : "The supervisor checks it", "Nothing waits for a check"),
        _ => ("Done today", theirs ? "Your crews" : "Closed since midnight", "Nothing was closed today"),
    };
}
