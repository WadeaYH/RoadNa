using System.Globalization;
using RoadNa.Web.Data.Configurations;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.ForYou;
using RoadNa.Web.Services.LiveRecords;

namespace RoadNa.Web.Services.Ai;

/// <param name="Group">Today, Yesterday, Last week or Older, by the date in Jordan.</param>
public sealed record ChatRow(int Id, string Title, string Group);

/// <param name="More">There are older chats to load.</param>
public sealed record ChatList(IReadOnlyList<ChatRow> Chats, bool More);

/// <param name="Live">Records of the city at the time of the answer, not a document.</param>
public sealed record ChatSourceName(int Number, string Title, bool Live = false);

/// <param name="State">writing, done, stopped or failed.</param>
/// <param name="Card">The card of a live answer, with the pages its rows open. Null for an answer from documents, for one from before the cards, and when this person's role changed.</param>
public sealed record ChatEntry(int Id, string Question, string State, string? Answer, IReadOnlyList<ChatSourceName> Sources, LiveCard? Card = null);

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
    ILiveRecordService live, IChatQueue queue, IActivityCounter counter, IUnitOfWork unitOfWork, TimeProvider clock, ILogger<ChatService> logger) : IChatService
{
    public const int MaxQuestionLength = 500, PageSize = 20;
    /// <summary>The page shows Undo for 8 seconds; the server gives a slow connection some more.</summary>
    public static readonly TimeSpan UndoTime = TimeSpan.FromSeconds(30);
    /// <summary>Longer than the slowest answer: a question still waiting after this was lost.</summary>
    public static readonly TimeSpan LostAfter = TimeSpan.FromMinutes(3);
    private const int EarlierTurns = 3;
    /// <summary>In <see cref="AiChatSource.FileName"/>, before the name of a live list. No file of the AI service can be called this.</summary>
    private const string LiveFile = "live:";
    /// <summary>For an AI service that was started before the live lists existed.</summary>
    public const string OldService = "I cannot look at the live records right now. The AI service is still an older version and must be started again.",
        OldServiceArabic = "لا أستطيع قراءة السجلات المباشرة الآن. خدمة الذكاء الاصطناعي ما زالت نسخة قديمة ويجب تشغيلها من جديد.";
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
        // The same rule as for opening the source: the records were read with the role of that day, so they are shown to that role only.
        var cards = chat.Messages.Where(m => m.Role == who.Role).Select(m => (m.Id, Card: LiveCard.FromJson(m.Sources.FirstOrDefault(IsLive)?.Card)))
            .Where(c => c.Card is not null).ToDictionary(c => c.Id, c => c.Card!);
        var places = await PlacesAsync(cards.Values, who, userId);
        return new ChatView(chat.Id, chat.Title, chat.Messages.Select(m => new ChatEntry(m.Id, m.Question,
            m.State == Statuses.AiChatMessageState.Writing && m.AskedAt < Now - LostAfter ? Statuses.AiChatMessageState.Failed : m.State,
            m.Answer, m.Sources.Select(s => new ChatSourceName(s.Number, s.Title, IsLive(s))).ToList(),
            cards.GetValueOrDefault(m.Id) is { } card ? card with { Rows = card.Rows?.Select(r => r.Page is null && r.Reference is { } number ? r with { Page = places.GetValueOrDefault(number) } : r).ToList() } : null)).ToList());
    }

    // Where each report stands now, not on the day of the answer: a job that was late last week is in the archive today.
    private async Task<Dictionary<string, string>> PlacesAsync(IEnumerable<LiveCard> cards, Who who, int userId)
    {
        var numbers = cards.SelectMany(c => c.Rows ?? []).Where(r => r.Page is null).Select(r => r.Reference).OfType<string>().Distinct().ToList();
        if (numbers.Count == 0) return [];
        return (await chats.ListPlacesAsync(numbers, who.CityId)).ToDictionary(p => p.Reference, p => StaffPages.ForReport(p.Reference, p.Stage, p.SupervisorId, who.Role, userId));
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
            var ask = new AiChatRequest(job.MunicipalityId, job.Role, job.Question,
                job.Earlier.Select(t => new AiChatTurn(t.Question, t.Answer.Length > 4000 ? t.Answer[..4000] : t.Answer)).ToList(),
                LiveLists.For(job.Role).Select(l => new AiChatList(l.Key, l.Name, l.About)).ToList());
            reply = await ai.ChatAsync(ask, stopped);
            if (reply is { LooksAtLists: false } && ask.Lists.Count > 0)
            {
                // It would answer "Which jobs are late?" from the documents, and that answer is wrong. Better no answer than that one.
                logger.LogWarning("The AI service is an older version that does not know the live lists. Start it again.");
                reply = new AiChatReply(job.Question.Any(c => c is >= '\u0600' and <= '\u06FF') ? OldServiceArabic : OldService, []);
            }
            if (reply?.Use is { } use) reply = await AnswerLiveAsync(ask, use, new LiveAsker(job.UserId, job.Role, job.MunicipalityId), stopped);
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
                Passage = Cut(s.Passage, 2000), Card = s.Card, DocumentId = s.DocumentId is { } id && known.Contains(id) ? id : null, FileName = s.DocumentId is null ? Cut(s.FileName ?? "", 260) : null,
            }));
            await unitOfWork.SaveChangesAsync();
            return true;
        });
    }

    // The model only named a list. Who may have it, and what stands in it, is decided by the website; the model then writes the sentence.
    private async Task<AiChatReply?> AnswerLiveAsync(AiChatRequest ask, AiChatUse use, LiveAsker asker, CancellationToken stopped)
    {
        var goesOn = !string.IsNullOrWhiteSpace(use.Question) && use.Question != ask.Question;
        var asked = new LiveAsked(ask.Question, goesOn ? ask.History.LastOrDefault()?.Question : null);
        if (await live.ReadAsync(use.List, use.Report, asker, asked) is not { } records) return null;
        // One report is one row, and the person may ask anything about it: then the sentence says it, also when the card shows it too.
        var beside = records.Sure && records.Card.Shape != LiveShape.None;
        var day = AmmanTime.ToLocal(records.At).ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture);
        var text = $"Now it is {day}, {AmmanTime.Clock(records.At)}.\n{records.Told}";
        var question = string.IsNullOrWhiteSpace(use.Question) || use.Question.Length > 1000 ? ask.Question : use.Question;
        var written = (await ai.ChatAsync(ask with { Question = question, History = [], Lists = [], Records = text, Card = beside }, stopped))?.Text.Trim();
        var good = !string.IsNullOrEmpty(written) && LiveNumbers.Fit(written, text, records.Count) && LiveNumbers.SameLanguage(ask.Question, written)
            && !(use.List is LiveLists.MyTasks or LiveLists.MyShift && LiveNumbers.SaysCity(written))
            && (!beside || LiveNumbers.FitsCard(written, records.Card, records.Lead));
        var (answer, card) = (good ? written! : records.Lead, records.Card);
        // No sentence, or a number that is not in the records: the first sentence of the records and the card. Without a card, the records themselves.
        if (!good && card.Shape == LiveShape.None) answer = card.Arabic && records.Count is null && records.Lead != LiveRecordService.NothingToSay ? records.Lead : records.Text;
        else if (good && beside) answer = LiveNumbers.Beside(written!, records.Lead, records.Mixed ? null : records.Count,
            use.List == LiveLists.Report ? [] : (card.Rows ?? []).Where(r => r.Reference is not null || r.Page is not null).Select(r => r.Title).ToList(), keepNumbers: use.List == LiveLists.Report) ?? records.Lead;
        else if (good)
        {
            answer = LiveNumbers.Complete(written!, records.Lead, records.Mixed ? null : records.Count);
            if (!records.Sure) card = new LiveCard(LiveShape.None, card.Foot, card.Arabic);   // nobody can say which rows it is about, so no card
        }
        return new AiChatReply(answer, [new AiChatPart(1, $"Live records: {records.Name}, {AmmanTime.Full(records.At)}", "", records.Text, null, LiveFile + use.List) { Card = card.ToJson() }]);
    }

    private static bool IsLive(AiChatSource source) => source.DocumentId is null && source.FileName?.StartsWith(LiveFile, StringComparison.Ordinal) == true;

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
        // A file of the AI service, or live records: read with the role of that day, so it stays open for that role only.
        else if (source.Message.Role != who.Role) return Result<ChatSourceText>.Fail(IsLive(source) ? "You can no longer open these records." : closed);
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
