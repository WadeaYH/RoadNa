using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Controllers;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using States = RoadNa.Web.Infrastructure.Statuses.AiChatMessageState;

namespace RoadNa.Tests.Services;

/// <summary>The saved AI chats: one person, one city, nobody else.</summary>
public class ChatServiceTests : ServiceTest
{
    private static AiChatReply Reply(string text = "Within 4 hours. [1]", int? documentId = null) =>
        new(text, [new AiChatPart(1, "Response times", "Critical", "A critical report must have a crew within 4 hours.", documentId, documentId is null ? "times.md" : null)]);

    private IChatService For(AppUser person) => SignedIn(person).GetRequiredService<IChatService>();
    /// <summary>What the worker does: no signed-in person.</summary>
    private Task WriteAnswerAsync(int messageId) => Get<IChatService>().AnswerAsync(messageId, default);

    private async Task<ChatAsked> AskedAsync(AppUser person, string question = "How fast must a critical job be fixed?", int? chatId = null)
    {
        Ai.Chat ??= Reply();
        var asked = await For(person).AskAsync(person.Id, chatId, question);
        Assert.True(asked.Succeeded, asked.Error);
        await WriteAnswerAsync(asked.Value.MessageId);
        Clock.Advance(TimeSpan.FromSeconds(5));
        return asked.Value;
    }

    [Fact]
    public async Task The_question_is_saved_before_the_ai_starts_and_the_answer_comes_later()
    {
        var w = await SetUpWorldAsync();
        Ai.Chat = Reply();
        var asked = (await For(w.Reviewer).AskAsync(w.Reviewer.Id, null, "  How fast must a critical job be fixed?  ")).Value;

        Assert.Null(Ai.LastChat);
        var waiting = (await For(w.Reviewer).OpenAsync(w.Reviewer.Id, asked.ChatId))!;
        Assert.Equal("How fast must a critical job be fixed?", waiting.Title);
        Assert.Equal((States.Writing, (string?)null), (waiting.Messages.Single().State, waiting.Messages.Single().Answer));

        await WriteAnswerAsync(asked.MessageId);

        // role and city come from the account, not from the caller
        Assert.Equal((Statuses.AppUserRole.Reviewer, w.City.Id), (Ai.LastChat!.Role, Ai.LastChat.MunicipalityId));
        Assert.Empty(Ai.LastChat.History);
        var done = (await For(w.Reviewer).OpenAsync(w.Reviewer.Id, asked.ChatId))!.Messages.Single();
        Assert.Equal((States.Done, "Within 4 hours. [1]"), (done.State, done.Answer));
        Assert.Equal(new ChatSourceName(1, "Response times"), done.Sources.Single());
    }

    [Fact]
    public async Task Residents_get_no_ai_helper_and_a_question_needs_words()
    {
        var w = await SetUpWorldAsync();
        var chats = Get<IChatService>();
        Assert.Contains("staff only", (await chats.AskAsync(w.Resident.Id, null, "Hello?")).Error);
        Assert.Contains("staff only", (await chats.ListAsync(w.Resident.Id)).Error);
        Assert.Contains("staff only", (await chats.AskAsync(0, null, "Hello?")).Error);
        Assert.False((await chats.AskAsync(w.Manager.Id, null, "   ")).Succeeded);
        Assert.False((await chats.AskAsync(w.Manager.Id, null, new string('a', 501))).Succeeded);
        Assert.False(await Fresh().AiChats.AnyAsync(c => c.UserId == w.Resident.Id || c.UserId == w.Manager.Id));
    }

    [Fact]
    public async Task Nobody_else_opens_or_changes_a_chat_not_the_manager_and_not_the_super_admin()
    {
        var w = await SetUpWorldAsync();
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        var mine = await AskedAsync(w.Reviewer);

        foreach (var other in new[] { w.Manager, w.Supervisor, w.Leader, admin })
        {
            // Once with the filter on the tables, once with only the rule in the code (nobody signed in): each stops it alone.
            foreach (var chats in new[] { SignedInAt(other, w.City.Id), Get<IChatService>() })
            {
                if (other == admin && ReferenceEquals(chats, Get<IChatService>())) continue;   // no chosen city: refused before that
                Assert.Null(await chats.OpenAsync(other.Id, mine.ChatId));
                Assert.Empty((await chats.ListAsync(other.Id)).Value.Chats);
                Assert.Empty((await chats.ListAsync(other.Id, "critical")).Value.Chats);
                Assert.Equal(ChatService.Gone, (await chats.AskAsync(other.Id, mine.ChatId, "And?")).Error);
                Assert.Equal(ChatService.Gone, (await chats.AskAgainAsync(other.Id, mine.MessageId)).Error);
                Assert.Equal(ChatService.Gone, (await chats.StopAsync(other.Id, mine.MessageId)).Error);
                Assert.Equal(ChatService.Gone, (await chats.RenameAsync(other.Id, mine.ChatId, "Mine")).Error);
                Assert.Equal(ChatService.Gone, (await chats.DeleteAsync(other.Id, mine.ChatId)).Error);
                Assert.Equal(ChatService.Gone, (await chats.ReadSourceAsync(other.Id, mine.MessageId, 1)).Error);
                Assert.False((await chats.UndoAsync(other.Id, mine.ChatId)).Succeeded);
                await chats.DeleteAllAsync(other.Id);
            }
        }
        Assert.Equal(mine.Title, (await For(w.Reviewer).OpenAsync(w.Reviewer.Id, mine.ChatId))!.Title);
    }

    private IChatService SignedInAt(AppUser person, int cityId) => person.MunicipalityId is not null
        ? For(person)
        : SignedInTo(person, cityId).GetRequiredService<IChatService>();

    [Fact]
    public async Task Somebody_elses_chat_is_a_404_at_the_address()
    {
        var w = await SetUpWorldAsync();
        var mine = await AskedAsync(w.Reviewer);
        int Status(IActionResult result) => ((JsonResult)result).StatusCode ?? 200;

        var owner = new AiController(For(w.Reviewer), null!, new FakeCurrentUser(w.City.Id, Statuses.AppUserRole.Reviewer, w.Reviewer.Id));
        var manager = new AiController(For(w.Manager), null!, new FakeCurrentUser(w.City.Id, Statuses.AppUserRole.Manager, w.Manager.Id));
        Assert.Equal(200, Status(await owner.Open(mine.ChatId)));
        Assert.Equal(200, Status(await owner.Source(mine.MessageId, 1)));
        Assert.Equal(404, Status(await manager.Open(mine.ChatId)));
        Assert.Equal(404, Status(await manager.Ask(mine.ChatId, "And?", null)));
        Assert.Equal(404, Status(await manager.Ask(null, null, mine.MessageId)));
        Assert.Equal(404, Status(await manager.Stop(mine.MessageId)));
        Assert.Equal(404, Status(await manager.Rename(mine.ChatId, "Mine")));
        Assert.Equal(404, Status(await manager.Delete(mine.ChatId)));
        Assert.Equal(404, Status(await manager.Source(mine.MessageId, 1)));
    }

    [Fact]
    public async Task A_chat_belongs_to_one_city_and_the_super_admin_sees_the_chats_of_the_chosen_city()
    {
        var w = await SetUpWorldAsync();
        var second = await AddCityAsync("TB", live: true);
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        var here = SignedInTo(admin, w.City.Id).GetRequiredService<IChatService>();
        var there = SignedInTo(admin, second.Id).GetRequiredService<IChatService>();

        var first = (await here.AskAsync(admin.Id, null, "First city?")).Value;
        Assert.True((await there.AskAsync(admin.Id, null, "Second city?")).Succeeded);

        Assert.Equal("First city?", (await here.ListAsync(admin.Id)).Value.Chats.Single().Title);
        Assert.Equal("Second city?", (await there.ListAsync(admin.Id)).Value.Chats.Single().Title);
        Assert.Null(await there.OpenAsync(admin.Id, first.ChatId));
        await there.DeleteAllAsync(admin.Id);
        Assert.NotNull(await here.OpenAsync(admin.Id, first.ChatId));
    }

    [Fact]
    public async Task A_follow_up_goes_with_the_last_three_answered_questions()
    {
        var w = await SetUpWorldAsync();
        var chat = await AskedAsync(w.Manager, "Number 1?");
        for (var n = 2; n <= 4; n++) await AskedAsync(w.Manager, $"Number {n}?", chat.ChatId);
        Ai.Chat = null;                                             // this one gets no answer, so it is not part of the talk
        var asked = (await For(w.Manager).AskAsync(w.Manager.Id, chat.ChatId, "Lost?")).Value;
        await WriteAnswerAsync(asked.MessageId);

        await AskedAsync(w.Manager, "And then?", chat.ChatId);

        Assert.Equal(["Number 2?", "Number 3?", "Number 4?"], Ai.LastChat!.History.Select(t => t.Question));
        Assert.Equal("Within 4 hours. [1]", Ai.LastChat.History[0].Answer);
        Assert.Equal("Number 1?", (await For(w.Manager).OpenAsync(w.Manager.Id, chat.ChatId))!.Title);
        Assert.Single((await For(w.Manager).ListAsync(w.Manager.Id)).Value.Chats);
    }

    [Fact]
    public async Task When_the_ai_is_off_the_question_stays_and_can_be_asked_again()
    {
        var w = await SetUpWorldAsync();
        var asked = (await For(w.Leader).AskAsync(w.Leader.Id, null, "Who checks our work?")).Value;
        await WriteAnswerAsync(asked.MessageId);
        Assert.Equal(States.Failed, (await For(w.Leader).OpenAsync(w.Leader.Id, asked.ChatId))!.Messages.Single().State);

        Ai.Chat = Reply("Your supervisor.");
        var again = await For(w.Leader).AskAgainAsync(w.Leader.Id, asked.MessageId);
        Assert.True(again.Succeeded, again.Error);
        await WriteAnswerAsync(asked.MessageId);

        var only = (await For(w.Leader).OpenAsync(w.Leader.Id, asked.ChatId))!.Messages.Single();
        Assert.Equal((States.Done, "Your supervisor."), (only.State, only.Answer));
        Assert.False((await For(w.Leader).AskAgainAsync(w.Leader.Id, asked.MessageId)).Succeeded);   // it has its answer
    }

    [Fact]
    public async Task Stop_wins_over_an_answer_that_comes_later()
    {
        var w = await SetUpWorldAsync();
        Ai.Chat = Reply();
        var asked = (await For(w.Reviewer).AskAsync(w.Reviewer.Id, null, "How fast?")).Value;
        Ai.WhileChatting = async _ => Assert.True((await For(w.Reviewer).StopAsync(w.Reviewer.Id, asked.MessageId)).Succeeded);
        await WriteAnswerAsync(asked.MessageId);

        var stopped = (await For(w.Reviewer).OpenAsync(w.Reviewer.Id, asked.ChatId))!.Messages.Single();
        Assert.Equal((States.Stopped, (string?)null, 0), (stopped.State, stopped.Answer, stopped.Sources.Count));
    }

    [Fact]
    public async Task Stop_hangs_up_on_the_ai()
    {
        var w = await SetUpWorldAsync();
        var asked = (await For(w.Reviewer).AskAsync(w.Reviewer.Id, null, "How fast?")).Value;
        var queue = new ChatQueue();
        using var running = queue.Start(asked.MessageId, default);
        Ai.WhileChatting = cancel => { queue.Stop(asked.MessageId); Assert.True(cancel.IsCancellationRequested); return Task.CompletedTask; };

        await Get<IChatService>().AnswerAsync(asked.MessageId, running.Token);

        Assert.Equal(States.Stopped, (await For(w.Reviewer).OpenAsync(w.Reviewer.Id, asked.ChatId))!.Messages.Single().State);
    }

    [Fact]
    public async Task One_question_at_a_time_and_a_lost_one_does_not_block_forever()
    {
        var w = await SetUpWorldAsync();
        var lost = (await For(w.Reviewer).AskAsync(w.Reviewer.Id, null, "First?")).Value;
        Assert.Contains("still being answered", (await For(w.Reviewer).AskAsync(w.Reviewer.Id, null, "Second?")).Error);
        Assert.True((await For(w.Manager).AskAsync(w.Manager.Id, null, "Somebody else?")).Succeeded);

        Clock.Advance(ChatService.LostAfter + TimeSpan.FromSeconds(1));   // the server was restarted meanwhile
        Assert.Equal(States.Failed, (await For(w.Reviewer).OpenAsync(w.Reviewer.Id, lost.ChatId))!.Messages.Single().State);
        Assert.True((await For(w.Reviewer).AskAsync(w.Reviewer.Id, null, "Second?")).Succeeded);
        await Get<IChatService>().CleanUpAsync();
        Assert.Equal(States.Failed, (await Fresh().AiChatMessages.SingleAsync(m => m.Id == lost.MessageId)).State);
    }

    [Fact]
    public async Task The_list_is_grouped_by_day_and_loads_twenty_at_a_time()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db =>
        {
            var now = Clock.GetUtcNow().UtcDateTime;   // 11:00 in Jordan
            void Add(string title, DateTime at) => db.AiChats.Add(new AiChat { UserId = w.Manager.Id, MunicipalityId = w.City.Id, Title = title, CreatedAt = at, LastMessageAt = at });
            Add("today", now.AddHours(-10.9));         // 0:06 in Jordan, still yesterday in UTC
            Add("yesterday", now.AddHours(-11.1));
            Add("last week", now.AddDays(-6));
            for (var i = 0; i < 20; i++) Add($"older {i:00}", now.AddDays(-20 - i));
        });
        var first = (await For(w.Manager).ListAsync(w.Manager.Id)).Value;
        Assert.Equal(["Today", "Yesterday", "Last week", "Older"], first.Chats.Select(c => c.Group).Distinct());
        Assert.Equal((20, true), (first.Chats.Count, first.More));
        var rest = (await For(w.Manager).ListAsync(w.Manager.Id, null, 20)).Value;
        Assert.Equal((3, false), (rest.Chats.Count, rest.More));
        Assert.Equal("older 19", rest.Chats[^1].Title);
    }

    [Fact]
    public async Task Search_looks_in_names_questions_and_answers()
    {
        var w = await SetUpWorldAsync();
        Ai.Chat = Reply("The city council approves it.");
        var money = await AskedAsync(w.Manager, "Who approves moving money?");
        Ai.Chat = Reply("نعم، خلال أربع ساعات");
        await AskedAsync(w.Manager, "متى يجب إصلاح البلاغ الحرج؟");
        Assert.Equal("Budget", (await For(w.Manager).RenameAsync(w.Manager.Id, money.ChatId, "  Budget ")).Value);
        async Task<string?> Find(string words) => (await For(w.Manager).ListAsync(w.Manager.Id, words)).Value.Chats.SingleOrDefault()?.Title;

        Assert.Equal("Budget", await Find("budget"));
        Assert.Equal("Budget", await Find("moving money"));
        Assert.Equal("Budget", await Find("COUNCIL"));
        Assert.Equal("متى يجب إصلاح البلاغ الحرج؟", await Find("أربع"));
        Assert.Null(await Find("100%"));
        Assert.False((await For(w.Manager).RenameAsync(w.Manager.Id, money.ChatId, " ")).Succeeded);
        Assert.False((await For(w.Manager).RenameAsync(w.Manager.Id, money.ChatId, new string('a', 121))).Succeeded);
    }

    [Fact]
    public async Task A_deleted_chat_comes_back_with_undo_and_is_really_gone_after_it()
    {
        var w = await SetUpWorldAsync();
        var chat = await AskedAsync(w.Reviewer);
        var chats = For(w.Reviewer);

        Assert.True((await chats.DeleteAsync(w.Reviewer.Id, chat.ChatId)).Succeeded);
        Assert.Null(await chats.OpenAsync(w.Reviewer.Id, chat.ChatId));
        Assert.Empty((await chats.ListAsync(w.Reviewer.Id)).Value.Chats);
        await Get<IChatService>().CleanUpAsync();                      // too early to delete
        Assert.True((await chats.UndoAsync(w.Reviewer.Id, chat.ChatId)).Succeeded);
        Assert.Single((await chats.OpenAsync(w.Reviewer.Id, chat.ChatId))!.Messages);

        Assert.True((await chats.DeleteAsync(w.Reviewer.Id, chat.ChatId)).Succeeded);
        Clock.Advance(ChatService.UndoTime + TimeSpan.FromSeconds(1));
        await Get<IChatService>().CleanUpAsync();

        await using var db = Fresh();
        Assert.False(await db.AiChats.AnyAsync(c => c.Id == chat.ChatId));
        Assert.False(await db.AiChatMessages.AnyAsync(m => m.ChatId == chat.ChatId));
        Assert.False(await db.AiChatSources.AnyAsync(s => s.MessageId == chat.MessageId));
        Assert.Contains("too late", (await For(w.Reviewer).UndoAsync(w.Reviewer.Id, chat.ChatId)).Error);
    }

    [Fact]
    public async Task Delete_all_takes_only_the_persons_own_chats()
    {
        var w = await SetUpWorldAsync();
        await AskedAsync(w.Reviewer);
        await AskedAsync(w.Reviewer, "Another?");
        var other = await AskedAsync(w.Manager);
        Assert.True((await For(w.Reviewer).DeleteAllAsync(w.Reviewer.Id)).Succeeded);
        await using var db = Fresh();
        Assert.Equal(0, await db.AiChats.CountAsync(c => c.UserId == w.Reviewer.Id));
        Assert.True(await db.AiChatMessages.AnyAsync(m => m.Id == other.MessageId));
    }

    [Fact]
    public async Task A_source_opens_only_while_the_person_may_read_the_document()
    {
        var w = await SetUpWorldAsync();
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        var document = new AiDocument { Title = "Response times", ExtractedText = "A critical report", CreatedById = admin.Id, UpdatedById = admin.Id, Roles = [new AiDocumentRole { Role = Statuses.AppUserRole.Reviewer }] };
        await ChangeAsync(db => db.AiDocuments.Add(document));
        Ai.Chat = Reply(documentId: document.Id);
        var chat = await AskedAsync(w.Reviewer);
        async Task<string> Open() { var s = await For(w.Reviewer).ReadSourceAsync(w.Reviewer.Id, chat.MessageId, 1); return s.Succeeded ? s.Value.Text : s.Error; }

        Assert.Contains("within 4 hours", await Open());
        await ChangeAsync(_ => document.Status = Statuses.AiDocumentStatus.Blocked);
        Assert.Contains("no longer read", await Open());
        await ChangeAsync(_ => { document.Status = Statuses.AiDocumentStatus.Active; document.Roles[0] = new AiDocumentRole { Role = Statuses.AppUserRole.Manager }; });
        Assert.Contains("no longer read", await Open());
        await ChangeAsync(db => { db.AiDocumentRoles.RemoveRange(document.Roles); db.AiDocuments.Remove(document); });
        Assert.Contains("was removed", await Open());
        Assert.Equal("Response times", (await For(w.Reviewer).OpenAsync(w.Reviewer.Id, chat.ChatId))!.Messages.Single().Sources.Single().Title);
    }

    [Fact]
    public async Task A_file_source_stays_open_only_for_the_role_that_asked()
    {
        var w = await SetUpWorldAsync();
        var chat = await AskedAsync(w.Manager);
        Assert.True((await For(w.Manager).ReadSourceAsync(w.Manager.Id, chat.MessageId, 1)).Succeeded);
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Manager.Id).Role = Statuses.AppUserRole.Reviewer);
        Assert.Contains("no longer read", (await For(w.Manager).ReadSourceAsync(w.Manager.Id, chat.MessageId, 1)).Error);
    }

    [Fact]
    public async Task An_answer_from_a_document_that_was_just_deleted_is_still_saved()
    {
        var w = await SetUpWorldAsync();
        Ai.Chat = Reply(documentId: 99_999_999);
        var chat = await AskedAsync(w.Reviewer);
        Assert.Equal(States.Done, (await For(w.Reviewer).OpenAsync(w.Reviewer.Id, chat.ChatId))!.Messages.Single().State);
        Assert.Contains("was removed", (await For(w.Reviewer).ReadSourceAsync(w.Reviewer.Id, chat.MessageId, 1)).Error);
    }
}
