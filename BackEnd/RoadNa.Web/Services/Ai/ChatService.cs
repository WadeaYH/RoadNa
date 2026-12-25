using RoadNa.Web.Data.Configurations;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.ForYou;

namespace RoadNa.Web.Services.Ai;

/// <param name="Group">Today, Yesterday, Last week or Older, by the date in Jordan.</param>
public sealed record ChatRow(int Id, string Title, string Group);

/// <param name="More">There are older chats to load.</param>
public sealed record ChatList(IReadOnlyList<ChatRow> Chats, bool More);

public sealed record ChatSourceName(int Number, string Title);

/// <param name="State">writing, done, stopped or failed.</param>
public sealed record ChatEntry(int Id, string Question, string State, string? Answer, IReadOnlyList<ChatSourceName> Sources);

public sealed record ChatView(int Id, string Title, IReadOnlyList<ChatEntry> Messages);

public sealed record ChatAsked(int ChatId, string Title, int MessageId);

public sealed record ChatSourceText(string Title, string? Section, string Text);

/// <summary>
/// RoadNa AI for staff: saved chats. A chat belongs to one person and one city; nobody else opens it, not the manager and not the super admin.
/// The role and the city are read from the account here, never from the browser. Residents have no AI helper.
/// A question is saved first and answered by <see cref="ChatWorker"/>, so leaving the page loses nothing.
/// </summary>
public interface IChatService
{
    Task<Result<ChatList>> ListAsync(int userId, string? words = null, int skip = 0);
    /// <summary>Null when this person has no such chat here.</summary>
    Task<ChatView?> OpenAsync(int userId, int chatId);
    /// <summary>Saves the question, in a new chat when there is no <paramref name="chatId"/>, and gives it to the worker.</summary>
    Task<Result<ChatAsked>> AskAsync(int userId, int? chatId, string? question);
    /// <summary>The same question again, after it was stopped or the AI was off.</summary>
    Task<Result<ChatAsked>> AskAgainAsync(int userId, int messageId);
    /// <summary>Asks the AI and saves the answer. Called by the worker, for a question that is waiting.</summary>
    Task AnswerAsync(int messageId, CancellationToken stopped);
    Task<Result> StopAsync(int userId, int messageId);
    Task<Result<string>> RenameAsync(int userId, int chatId, string? title);
    /// <summary>Hides the chat; <see cref="UndoAsync"/> brings it back until it is really deleted.</summary>
    Task<Result> DeleteAsync(int userId, int chatId);
    Task<Result> UndoAsync(int userId, int chatId);
    /// <summary>Really deletes every chat of this person in this city, at once.</summary>
    Task<Result> DeleteAllAsync(int userId);
    /// <summary>The part of the document an answer used, when this person may still read it.</summary>
    Task<Result<ChatSourceText>> ReadSourceAsync(int userId, int messageId, int number);
    /// <summary>Really deletes what waits for Undo long enough, and ends questions the server lost.</summary>
    Task CleanUpAsync();
}

public sealed class ChatService(
    IAiClient ai, IAiChatRepository chats, IRepository<AppUser> users, IAiDocumentRepository documents, ICurrentUser current,
    IChatQueue queue, IActivityCounter counter, IUnitOfWork unitOfWork, TimeProvider clock) : IChatService
{
    public const int MaxQuestionLength = 500, PageSize = 20;
    /// <summary>The page shows Undo for 8 seconds; the server gives a slow connection some more.</summary>
    public static readonly TimeSpan UndoTime = TimeSpan.FromSeconds(30);
    /// <summary>Longer than the slowest answer: a question still waiting after this was lost.</summary>
    public static readonly TimeSpan LostAfter = TimeSpan.FromMinutes(3);
    private const int EarlierTurns = 3;
    /// <summary>The same words for a chat that is deleted and for one of somebody else: nobody learns that it exists.</summary>
    public const string Gone = "This chat is no longer here.";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Result<ChatList>> ListAsync(int userId, string? words = null, int skip = 0)
    {
        if (await WhoAsync(userId) is not { } who) return Result<ChatList>.Fail(NotForYou);
        var lines = await chats.ListAsync(userId, who.CityId, PagedQuery.Words(words), Math.Max(0, skip), PageSize + 1);
        var rows = lines.Take(PageSize).Select(l => new ChatRow(l.Id, l.Title, GroupOf(l.LastMessageAt))).ToList();
        return Result<ChatList>.Ok(new ChatList(rows, lines.Count > PageSize));
    }

    private string GroupOf(DateTime at) =>
        at >= AmmanTime.DayStart(Now) ? "Today"
        : at >= AmmanTime.DayStart(Now, 1) ? "Yesterday"
        : at >= AmmanTime.DayStart(Now, 7) ? "Last week" : "Older";

    public async Task<ChatView?> OpenAsync(int userId, int chatId)
    {
        if (await WhoAsync(userId) is not { } who || await chats.ReadMineAsync(chatId, userId, who.CityId) is not { } chat) return null;
        return new ChatView(chat.Id, chat.Title, chat.Messages.Select(m => new ChatEntry(m.Id, m.Question,
            m.State == Statuses.AiChatMessageState.Writing && m.AskedAt < Now - LostAfter ? Statuses.AiChatMessageState.Failed : m.State,
            m.Answer, m.Sources.Select(s => new ChatSourceName(s.Number, s.Title)).ToList())).ToList());
    }

    public async Task<Result<ChatAsked>> AskAsync(int userId, int? chatId, string? question)
    {
        question = (question ?? "").Trim();
        if (question.Length == 0) return Result<ChatAsked>.Fail("Write your question first.");
        if (question.Length > MaxQuestionLength) return Result<ChatAsked>.Fail($"Keep the question under {MaxQuestionLength} characters.");
        var asked = await OneAtATimeAsync(userId, async who =>
        {
            AiChat? chat;
            if (chatId is { } id)
            {
                chat = await chats.FindMineAsync(id, userId, who.CityId);
                if (chat is null) return Result<ChatAsked>.Fail(Gone);
            }
            else
            {
                chat = new AiChat { UserId = userId, MunicipalityId = who.CityId, Title = Cut(question), CreatedAt = Now };
                chats.Add(chat);
            }
            var message = new AiChatMessage { Question = question, Role = who.Role, AskedAt = Now };
            chat.Messages.Add(message);
            chat.LastMessageAt = Now;
            await unitOfWork.SaveChangesAsync();
            return Result<ChatAsked>.Ok(new ChatAsked(chat.Id, chat.Title, message.Id));
        });
        if (asked.Succeeded) await counter.CountQuestionAsync(question);   // only what it is about, for their own "For you" cards
        return asked;
    }

    public Task<Result<ChatAsked>> AskAgainAsync(int userId, int messageId) => OneAtATimeAsync(userId, async who =>
    {
        var message = await chats.FindMessageAsync(messageId, userId, who.CityId);
        if (message is null) return Result<ChatAsked>.Fail(Gone);
        if (message.State == Statuses.AiChatMessageState.Done) return Result<ChatAsked>.Fail("This question already has its answer.");
        await chats.RemoveSourcesAsync(messageId);
        message.State = Statuses.AiChatMessageState.Writing;
        message.Role = who.Role;
        message.Answer = null;
        message.AnsweredAt = null;
        message.AskedAt = message.Chat.LastMessageAt = Now;
        await unitOfWork.SaveChangesAsync();
        return Result<ChatAsked>.Ok(new ChatAsked(message.ChatId, message.Chat.Title, message.Id));
    });

    // One answer at a time for each person, also when they press Send in two tabs at the same moment.
    private async Task<Result<ChatAsked>> OneAtATimeAsync(int userId, Func<Who, Task<Result<ChatAsked>>> save)
    {
        if (await WhoAsync(userId) is not { } who) return Result<ChatAsked>.Fail(NotForYou);
        try
        {
            var asked = await unitOfWork.LockedAsync($"ai-chat:{userId}", async () =>
                await chats.IsWritingAsync(userId, Now - LostAfter)
                    ? Result<ChatAsked>.Fail("Your last question is still being answered. Wait for it, or stop it.")
                    : await save(who));
            if (asked.Succeeded) queue.Add(asked.Value.MessageId, who.CityId);
            return asked;
        }
        catch (BusyException)
        {
            return Result<ChatAsked>.Fail("Please try again in a moment.");
        }
    }

    public async Task AnswerAsync(int messageId, CancellationToken stopped)
    {
        if (await chats.GetJobAsync(messageId, EarlierTurns) is not { } job) return;
        AiChatReply? reply;
        try
        {
            reply = await ai.ChatAsync(new AiChatRequest(job.MunicipalityId, job.Role, job.Question,
                job.Earlier.Select(t => new AiChatTurn(t.Question, t.Answer.Length > 4000 ? t.Answer[..4000] : t.Answer)).ToList()), stopped);
        }
        catch (OperationCanceledException)
        {
            await chats.FinishAsync(messageId, job.AskedAt, Statuses.AiChatMessageState.Stopped, null, Now);
            return;
        }
        if (string.IsNullOrWhiteSpace(reply?.Text))
        {
            await chats.FinishAsync(messageId, job.AskedAt, Statuses.AiChatMessageState.Failed, null, Now);
            return;
        }
        // A document can be deleted while the answer is written: then only its name stays.
        var sources = (reply.Sources ?? []).Where(s => s.Number is > 0 and < 256).DistinctBy(s => s.Number).ToList();
        var known = new HashSet<int>();
        foreach (var id in sources.Select(s => s.DocumentId).OfType<int>().Distinct()) if (await documents.AnyAsync(d => d.Id == id)) known.Add(id);
        // One transaction: nobody sees the answer before its sources are there.
        await unitOfWork.LockedAsync($"ai-chat-answer:{messageId}", async () =>
        {
            if (!await chats.FinishAsync(messageId, job.AskedAt, Statuses.AiChatMessageState.Done, reply.Text.Trim(), Now)) return false;
            chats.AddSources(sources.Select(s => new AiChatSource
            {
                MessageId = messageId, Number = (byte)s.Number, Title = Cut(s.Title, 200), Section = string.IsNullOrWhiteSpace(s.Section) ? null : Cut(s.Section, 300),
                Passage = Cut(s.Passage, 2000), DocumentId = s.DocumentId is { } id && known.Contains(id) ? id : null, FileName = s.DocumentId is null ? Cut(s.FileName ?? "", 260) : null,
            }));
            await unitOfWork.SaveChangesAsync();
            return true;
        });
    }

    public async Task<Result> StopAsync(int userId, int messageId)
    {
        if (await WhoAsync(userId) is not { } who) return Result.Fail(NotForYou);
        if (await chats.FindMessageAsync(messageId, userId, who.CityId) is not { } message) return Result.Fail(Gone);
        await chats.FinishAsync(messageId, message.AskedAt, Statuses.AiChatMessageState.Stopped, null, Now);
        queue.Stop(messageId);
        return Result.Ok();
    }

    public async Task<Result<string>> RenameAsync(int userId, int chatId, string? title)
    {
        title = string.Join(' ', (title ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (title.Length == 0) return Result<string>.Fail("Write a name first.");
        if (title.Length > AiChatConfiguration.TitleLength) return Result<string>.Fail($"Keep the name under {AiChatConfiguration.TitleLength} characters.");
        if (await WhoAsync(userId) is not { } who) return Result<string>.Fail(NotForYou);
        if (await chats.FindMineAsync(chatId, userId, who.CityId) is not { } chat) return Result<string>.Fail(Gone);
        chat.Title = title;
        await unitOfWork.SaveChangesAsync();
        return Result<string>.Ok(title);
    }

    public async Task<Result> DeleteAsync(int userId, int chatId)
    {
        if (await WhoAsync(userId) is not { } who) return Result.Fail(NotForYou);
        if (await chats.FindMineAsync(chatId, userId, who.CityId) is not { } chat) return Result.Fail(Gone);
        foreach (var id in await chats.ListWritingAsync(userId, who.CityId, chatId)) await StopAsync(userId, id);
        chat.DeletedAt = Now;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> UndoAsync(int userId, int chatId)
    {
        if (await WhoAsync(userId) is not { } who) return Result.Fail(NotForYou);
        var chat = await chats.FirstOrDefaultAsync(c => c.Id == chatId && c.UserId == userId && c.MunicipalityId == who.CityId);
        if (chat is null) return Result.Fail("It is too late to undo: this chat is deleted.");
        chat.DeletedAt = null;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> DeleteAllAsync(int userId)
    {
        if (await WhoAsync(userId) is not { } who) return Result.Fail(NotForYou);
        foreach (var id in await chats.ListWritingAsync(userId, who.CityId)) queue.Stop(id);
        await chats.DeleteAllAsync(userId, who.CityId);
        return Result.Ok();
    }

    public async Task<Result<ChatSourceText>> ReadSourceAsync(int userId, int messageId, int number)
    {
        if (await WhoAsync(userId) is not { } who) return Result<ChatSourceText>.Fail(NotForYou);
        if (await chats.FindSourceAsync(messageId, number, userId, who.CityId) is not { } source) return Result<ChatSourceText>.Fail(Gone);
        const string closed = "You can no longer read this document.";
        if (source.DocumentId is { } documentId)
        {
            // Asked again at this moment: the super admin may have closed the document since the answer.
            var document = await documents.GetWithRolesAsync(documentId);
            if (document is null || document.Status != Statuses.AiDocumentStatus.Active || document.Roles.All(r => r.Role != who.Role)
                || (document.Cities.Count > 0 && document.Cities.All(c => c.MunicipalityId != who.CityId))) return Result<ChatSourceText>.Fail(closed);
        }
        else if (string.IsNullOrEmpty(source.FileName)) return Result<ChatSourceText>.Fail("This document was removed.");
        // A file of the AI service: it was read with the role of that day, so it stays open for that role only.
        else if (source.Message.Role != who.Role) return Result<ChatSourceText>.Fail(closed);
        return Result<ChatSourceText>.Ok(new ChatSourceText(source.Title, source.Section, source.Passage));
    }

    public async Task CleanUpAsync()
    {
        await chats.PurgeAsync(Now - UndoTime);
        await chats.FailOldAsync(Now - LostAfter);
    }

    private const string NotForYou = "The AI helper is for staff only.";

    private sealed record Who(string Role, int CityId);

    // Staff = anyone who is not a resident. The super admin belongs to no city: the one they work in counts.
    private async Task<Who?> WhoAsync(int userId)
    {
        var user = await users.FindAsync(userId);
        if (user is null || user.Role == Statuses.AppUserRole.Resident) return null;
        return (user.MunicipalityId ?? current.MunicipalityId) is { } city ? new Who(user.Role, city) : null;
    }

    private static string Cut(string text, int length = AiChatConfiguration.TitleLength)
    {
        text = text.Trim();
        return text.Length <= length ? text : text[..(length - 1)].TrimEnd() + "…";
    }
}
