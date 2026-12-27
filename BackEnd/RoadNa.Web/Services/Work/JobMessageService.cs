using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Live;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Work;

/// <summary>One message as the reader sees it. <see cref="ReadBy"/> has the short names of the others who have seen it.</summary>
public sealed record JobTalkLine(int Id, int ById, string By, string Role, string Body, string? PhotoUrl, DateTime At, bool Mine, bool New, IReadOnlyList<string> ReadBy, DateTime? PhotoRemovedAt = null);

/// <summary>The messages of one job, oldest first. <see cref="CanWrite"/> is false once the job is closed: they stay readable.</summary>
public sealed record JobTalk(int OrderId, bool CanWrite, bool IsCrew, IReadOnlyList<JobTalkLine> Lines)
{
    public int LastId => Lines.Count == 0 ? 0 : Lines[^1].Id;
    public int NewCount => Lines.Count(l => l.New);
}

/// <summary>
/// The messages about a job. Only its crew, the supervisor of that crew and the city's reviewers read and write them:
/// not the manager, not another supervisor, never a resident.
/// </summary>
public interface IJobMessageService
{
    /// <summary>The messages, or null when they are not for this person.</summary>
    Task<JobTalk?> GetAsync(int orderId, int userId);
    Task<Result> SendAsync(int orderId, int userId, string? body, string? photoUrl = null);
    /// <summary>The person who sent a photo takes it out again while the job is open. The message stays. The value is the photo's old address.</summary>
    Task<Result<string?>> RemovePhotoAsync(int orderId, int messageId, int userId);
    /// <summary>The person has seen the messages up to this one. Also marks their notification about them read.</summary>
    Task<Result> MarkReadAsync(int orderId, int userId, int lastMessageId);
}

public sealed class JobMessageService(
    IRepository<JobMessage> messages,
    IRepository<JobMessageRead> reads,
    IWorkOrderRepository workOrders,
    IReportRepository reports,
    ITeamRepository teams,
    IRepository<TeamMember> members,
    IRepository<AppUser> users,
    INotificationRepository bell,
    INotificationService notifications,
    ILiveSignals live,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IJobMessageService
{
    public const int MaxLength = 500;
    private const string NotYours = "Only the crew of this job, their supervisor and the reviewer can use these messages.";

    private sealed record Place(WorkOrder Order, Report Report, Team Team, AppUser Me);

    public async Task<JobTalk?> GetAsync(int orderId, int userId)
    {
        if (await FindAsync(orderId, userId) is not { } place) return null;
        var list = (await messages.ListAsync(m => m.WorkOrderId == orderId)).OrderBy(m => m.Id).ToList();
        var seen = await reads.ListAsync(r => r.WorkOrderId == orderId);
        var mine = seen.FirstOrDefault(r => r.UserId == userId)?.LastMessageId ?? 0;

        var ids = list.Select(m => m.AuthorId).Concat(seen.Select(r => r.UserId)).Distinct().ToList();
        var people = (await users.ListAsync(u => ids.Contains(u.Id))).ToDictionary(u => u.Id);
        string Name(int id) => people.GetValueOrDefault(id)?.FullName ?? "A colleague";

        return new JobTalk(orderId, IsOpen(place.Order), CrewService.IsCrew(place.Me.Role), list.Select(m => new JobTalkLine(
            m.Id, m.AuthorId, Name(m.AuthorId), CrewText.Role(people.GetValueOrDefault(m.AuthorId)?.Role), m.Body, m.PhotoUrl, m.CreatedAt,
            Mine: m.AuthorId == userId, New: m.AuthorId != userId && m.Id > mine,
            ReadBy: seen.Where(r => r.UserId != m.AuthorId && r.LastMessageId >= m.Id).Select(r => CrewText.ShortName(Name(r.UserId))).Order().ToList(),
            PhotoRemovedAt: m.PhotoRemovedAt)).ToList());
    }

    public async Task<Result> SendAsync(int orderId, int userId, string? body, string? photoUrl = null)
    {
        if (await FindAsync(orderId, userId) is not { } place) return Result.Fail(NotYours);
        if (!IsOpen(place.Order)) return Result.Fail("This job is closed. Its messages can still be read.");
        body = (body ?? "").Trim();
        if (body.Length == 0 && photoUrl is null) return Result.Fail("Write a message or add a photo.");
        if (body.Length > MaxLength) return Result.Fail($"A message is up to {MaxLength} characters.");

        var now = clock.GetUtcNow().UtcDateTime;
        messages.Add(new JobMessage { WorkOrderId = orderId, AuthorId = userId, Body = body, PhotoUrl = photoUrl, CreatedAt = now });

        // One notification for each job, until the person reads it: a new message changes its words instead of adding a line.
        var text = $"{CrewText.ShortName(place.Me.FullName)}, {place.Report.Reference}: {(body.Length == 0 ? "sent a photo" : body)}";
        if (text.Length > 300) text = text[..300];
        var people = await PeopleAsync(place);
        var waiting = (await bell.ListAsync(n => n.ReportId == place.Report.Id && n.Kind == NotificationKinds.JobMessage && !n.IsRead)).ToLookup(n => n.UserId);
        foreach (var id in people.Where(id => id != userId))
        {
            if (waiting[id].FirstOrDefault() is { } old) (old.Body, old.CreatedAt) = (text, now);
            else notifications.Send(id, place.Report, NotificationKinds.JobMessage, text);
        }
        await unitOfWork.SaveChangesAsync();
        live.Job(orderId, await ReadersAsync(place));
        return Result.Ok();
    }

    public async Task<Result<string?>> RemovePhotoAsync(int orderId, int messageId, int userId)
    {
        if (await FindAsync(orderId, userId) is not { } place) return Result<string?>.Fail(NotYours);
        var message = await messages.FirstOrDefaultAsync(m => m.Id == messageId && m.WorkOrderId == orderId);
        if (message is null) return Result<string?>.Fail("Message not found.");
        if (message.AuthorId != userId) return Result<string?>.Fail("Only the person who sent a photo can remove it.");
        if (!IsOpen(place.Order)) return Result<string?>.Fail("This job is closed, so its messages stay as they are.");
        if (message.PhotoUrl is not { } url) return Result<string?>.Fail("This photo was already removed.");
        (message.PhotoUrl, message.PhotoRemovedAt) = (null, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync();
        live.Job(orderId, await ReadersAsync(place));
        return Result<string?>.Ok(url);
    }

    public async Task<Result> MarkReadAsync(int orderId, int userId, int lastMessageId)
    {
        if (await FindAsync(orderId, userId) is not { } place) return Result.Fail(NotYours);
        if (!await messages.AnyAsync(m => m.Id == lastMessageId && m.WorkOrderId == orderId)) return Result.Fail("Message not found.");

        var row = await reads.FirstOrDefaultAsync(r => r.WorkOrderId == orderId && r.UserId == userId);
        var before = row?.LastMessageId ?? 0;
        if (row is null) reads.Add(new JobMessageRead { WorkOrderId = orderId, UserId = userId, LastMessageId = lastMessageId });
        else if (row.LastMessageId < lastMessageId) row.LastMessageId = lastMessageId;

        // The notification goes only when nothing newer waits, so a message that came in meanwhile is not lost.
        if (!await messages.AnyAsync(m => m.WorkOrderId == orderId && m.Id > lastMessageId && m.AuthorId != userId))
            foreach (var note in await bell.ListAsync(n => n.UserId == userId && n.ReportId == place.Report.Id && n.Kind == NotificationKinds.JobMessage && !n.IsRead))
                note.IsRead = true;
        try { await unitOfWork.SaveChangesAsync(); }
        catch (DuplicateKeyException) { return Result.Ok(); /* the same person has the job open twice, and the other page saved first */ }
        // "Read by" changes only when somebody else's message was read.
        if (await messages.AnyAsync(m => m.WorkOrderId == orderId && m.Id > before && m.Id <= lastMessageId && m.AuthorId != userId))
            live.Job(orderId, await ReadersAsync(place));
        return Result.Ok();
    }

    private static bool IsOpen(WorkOrder order) => Statuses.OpenWorkOrderStatuses.Contains(order.Status);

    // The job with everything needed to answer, or null when its messages are not for this person.
    private async Task<Place?> FindAsync(int orderId, int userId)
    {
        var order = await workOrders.FindAsync(orderId);
        var report = order is null ? null : await reports.FindAsync(order.ReportId);
        var team = order is null ? null : await teams.FindAsync(order.TeamId);
        var me = await users.FindAsync(userId);
        if (order is null || report is null || team is null || me is null) return null;
        var allowed = me.Role switch
        {
            Statuses.AppUserRole.Reviewer => me.MunicipalityId == report.MunicipalityId,
            Statuses.AppUserRole.Supervisor => team.SupervisorId == userId,
            Statuses.AppUserRole.TeamLeader or Statuses.AppUserRole.TeamMember => (await teams.FindForMemberAsync(userId))?.Id == team.Id,
            _ => false,
        };
        return allowed ? new Place(order, report, team, me) : null;
    }

    // The crew, their supervisor, and the reviewer who gave the job out (every reviewer of the city when that one has left).
    private async Task<IReadOnlyList<int>> PeopleAsync(Place place)
    {
        var reviewers = await ReviewersAsync(place);
        var gave = reviewers.Where(id => id == place.Order.AssignedById).ToList();
        return (await CrewAndSupervisorAsync(place)).Concat(gave.Count > 0 ? gave : reviewers).Distinct().ToList();
    }

    // Everybody who may read these messages now, the same people as in FindAsync: an open page of theirs hears that something is new.
    private async Task<IReadOnlyList<int>> ReadersAsync(Place place) => (await CrewAndSupervisorAsync(place)).Concat(await ReviewersAsync(place)).Distinct().ToList();

    private async Task<List<int>> CrewAndSupervisorAsync(Place place) =>
        (await members.ListAsync(m => m.TeamId == place.Team.Id)).Select(m => m.UserId).Append(place.Team.LeaderId).Append(place.Team.SupervisorId).ToList();

    private async Task<List<int>> ReviewersAsync(Place place) =>
        (await users.ListAsync(u => u.MunicipalityId == place.Report.MunicipalityId && u.Role == Statuses.AppUserRole.Reviewer && u.IsActive)).Select(u => u.Id).ToList();
}
