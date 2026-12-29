using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>One line of the list of chats.</summary>
public sealed record ChatLine(int Id, string Title, DateTime LastMessageAt);

/// <summary>Everything the AI needs to answer one saved question.</summary>
public sealed record ChatJob(int MessageId, DateTime AskedAt, int UserId, int MunicipalityId, string Role, string Question, List<ChatJobTurn> Earlier);

public sealed record ChatJobTurn(string Question, string Answer);

/// <summary>Where a report stands now, and who checks its newest job: enough to find its page.</summary>
public sealed record ReportStand(string Reference, string Stage, int? SupervisorId);

/// <summary>
/// The saved chats with the AI. Every read and change names the person and the city itself; the filter on the tables does the same again
/// (ApplicationDbContext), so a mistake in one of the two still shows nobody else's chat. A chat waiting for Undo is in no list.
/// </summary>
public interface IAiChatRepository : IRepository<AiChat>
{
    /// <summary>The newest chats first. <paramref name="words"/> are looked for in the name, the questions and the answers.</summary>
    Task<List<ChatLine>> ListAsync(int userId, int cityId, string? words, int skip, int take);
    /// <summary>One chat to change, without its messages.</summary>
    Task<AiChat?> FindMineAsync(int id, int userId, int cityId);
    /// <summary>One chat to read, with its messages (oldest first) and the names of their sources.</summary>
    Task<AiChat?> ReadMineAsync(int id, int userId, int cityId);
    Task<AiChatMessage?> FindMessageAsync(int messageId, int userId, int cityId);
    Task<AiChatSource?> FindSourceAsync(int messageId, int number, int userId, int cityId);
    Task<List<ReportStand>> ListPlacesAsync(IReadOnlyCollection<string> references, int cityId);
    /// <summary>True while an answer of this person is being written, in any of their chats here, asked after <paramref name="since"/>.</summary>
    Task<bool> IsWritingAsync(int userId, DateTime since);
    /// <summary>The questions of this person that are still being answered.</summary>
    Task<List<int>> ListWritingAsync(int userId, int cityId, int? chatId = null);
    /// <summary>The question and the last answered ones before it, for the AI. Null when it is no longer waiting for an answer.</summary>
    Task<ChatJob?> GetJobAsync(int messageId, int turns);
    /// <summary>Ends a question that is still being answered, and only then: the first of "answered" and "stopped" wins.
    /// <paramref name="askedAt"/> tells a question from the same one asked again.</summary>
    Task<bool> FinishAsync(int messageId, DateTime askedAt, string state, string? answer, DateTime now);
    /// <summary>The same for a question the server lost (it was restarted while the answer was written).</summary>
    Task<int> FailOldAsync(DateTime before);
    void AddSources(IEnumerable<AiChatSource> sources);
    /// <summary>Takes the sources of a question that is asked again.</summary>
    Task RemoveSourcesAsync(int messageId);
    /// <summary>Really deletes every chat of this person in this city.</summary>
    Task<int> DeleteAllAsync(int userId, int cityId);
    /// <summary>Really deletes the chats whose Undo is over.</summary>
    Task<int> PurgeAsync(DateTime deletedBefore);
}

public sealed class AiChatRepository(ApplicationDbContext db) : Repository<AiChat>(db), IAiChatRepository
{
    private IQueryable<AiChat> Mine(int userId, int cityId) => Set.Where(c => c.UserId == userId && c.MunicipalityId == cityId && c.DeletedAt == null);

    private IQueryable<AiChatMessage> Messages(int userId, int cityId) =>
        Db.AiChatMessages.Where(m => m.Chat.UserId == userId && m.Chat.MunicipalityId == cityId && m.Chat.DeletedAt == null);

    public Task<List<ChatLine>> ListAsync(int userId, int cityId, string? words, int skip, int take)
    {
        var chats = Mine(userId, cityId);
        if (words is not null)
            chats = chats.Where(c => c.Title.Contains(words) || c.Messages.Any(m => m.Question.Contains(words) || (m.Answer != null && m.Answer.Contains(words))));
        return chats.OrderByDescending(c => c.LastMessageAt).ThenByDescending(c => c.Id).Skip(skip).Take(take)
            .Select(c => new ChatLine(c.Id, c.Title, c.LastMessageAt)).ToListAsync();
    }

    public Task<AiChat?> FindMineAsync(int id, int userId, int cityId) => Mine(userId, cityId).FirstOrDefaultAsync(c => c.Id == id);

    // Read fresh each time: the page asks again and again while an answer is written by another scope.
    public Task<AiChat?> ReadMineAsync(int id, int userId, int cityId) =>
        Mine(userId, cityId).AsNoTracking().Include(c => c.Messages.OrderBy(m => m.Id)).ThenInclude(m => m.Sources.OrderBy(s => s.Number)).FirstOrDefaultAsync(c => c.Id == id);

    public Task<AiChatMessage?> FindMessageAsync(int messageId, int userId, int cityId) =>
        Messages(userId, cityId).Include(m => m.Chat).FirstOrDefaultAsync(m => m.Id == messageId);

    public Task<AiChatSource?> FindSourceAsync(int messageId, int number, int userId, int cityId) =>
        Messages(userId, cityId).Where(m => m.Id == messageId).SelectMany(m => m.Sources).Include(s => s.Message).AsNoTracking().FirstOrDefaultAsync(s => s.Number == number);

    public Task<List<ReportStand>> ListPlacesAsync(IReadOnlyCollection<string> references, int cityId) =>
        Db.Reports.Where(r => r.MunicipalityId == cityId && references.Contains(r.Reference)).Select(r => new ReportStand(r.Reference, r.Stage,
            Db.WorkOrders.Where(w => w.ReportId == r.Id).OrderByDescending(w => w.Id).Select(w => (int?)w.Team.SupervisorId).FirstOrDefault())).ToListAsync();

    public Task<bool> IsWritingAsync(int userId, DateTime since) =>
        Db.AiChatMessages.AnyAsync(m => m.Chat.UserId == userId && m.Chat.DeletedAt == null && m.State == Statuses.AiChatMessageState.Writing && m.AskedAt > since);

    public Task<List<int>> ListWritingAsync(int userId, int cityId, int? chatId = null) =>
        Messages(userId, cityId).Where(m => m.State == Statuses.AiChatMessageState.Writing && (chatId == null || m.ChatId == chatId)).Select(m => m.Id).ToListAsync();

    public async Task<ChatJob?> GetJobAsync(int messageId, int turns)
    {
        var asked = await Db.AiChatMessages.AsNoTracking().Include(m => m.Chat).FirstOrDefaultAsync(m => m.Id == messageId && m.State == Statuses.AiChatMessageState.Writing);
        if (asked is null) return null;
        var earlier = await Db.AiChatMessages
            .Where(m => m.ChatId == asked.ChatId && m.Id < messageId && m.State == Statuses.AiChatMessageState.Done && m.Answer != null)
            .OrderByDescending(m => m.Id).Take(turns).Select(m => new ChatJobTurn(m.Question, m.Answer!)).ToListAsync();
        earlier.Reverse();
        return new ChatJob(asked.Id, asked.AskedAt, asked.Chat.UserId, asked.Chat.MunicipalityId, asked.Role, asked.Question, earlier);
    }

    public async Task<bool> FinishAsync(int messageId, DateTime askedAt, string state, string? answer, DateTime now) =>
        await Db.AiChatMessages.Where(m => m.Id == messageId && m.AskedAt == askedAt && m.State == Statuses.AiChatMessageState.Writing)
            .ExecuteUpdateAsync(m => m.SetProperty(x => x.State, state).SetProperty(x => x.Answer, answer).SetProperty(x => x.AnsweredAt, now)) > 0;

    public Task<int> FailOldAsync(DateTime before) =>
        Db.AiChatMessages.Where(m => m.State == Statuses.AiChatMessageState.Writing && m.AskedAt < before)
            .ExecuteUpdateAsync(m => m.SetProperty(x => x.State, Statuses.AiChatMessageState.Failed));

    public void AddSources(IEnumerable<AiChatSource> sources) => Db.AiChatSources.AddRange(sources);

    public Task RemoveSourcesAsync(int messageId) => Db.AiChatSources.Where(s => s.MessageId == messageId).ExecuteDeleteAsync();

    public Task<int> DeleteAllAsync(int userId, int cityId) => Set.Where(c => c.UserId == userId && c.MunicipalityId == cityId).ExecuteDeleteAsync();

    public Task<int> PurgeAsync(DateTime deletedBefore) => Set.Where(c => c.DeletedAt != null && c.DeletedAt < deletedBefore).ExecuteDeleteAsync();
}
