using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.ForYou;

namespace RoadNa.Web.Controllers;

/// <summary>
/// The saved chats with RoadNa AI: /ai/chats. The small window on every staff screen and the full pages (/admin/ai, /team/ai) use it.
/// Staff only. Every address answers for the signed-in person alone; somebody else's chat is a 404, for the manager and the super admin too.
/// </summary>
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
[Route("ai/chats")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AiController(IChatService chats, IForYouService forYou, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    [HttpGet("")]
    public async Task<IActionResult> List(string? q, int skip = 0)
    {
        var list = await chats.ListAsync(Me, q, skip);
        return Answer(list, () => new { ok = true, chats = list.Value.Chats, more = list.Value.More });
    }

    /// <summary>What this person asks and opens most (names of subjects only), so an empty chat can offer questions about it.</summary>
    [HttpGet("starters")]
    public async Task<IActionResult> Starters() => Json(new { ok = true, subjects = await forYou.ListSubjectsAsync() });

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Open(int id)
    {
        var chat = await chats.OpenAsync(Me, id);
        return Answer(chat is null ? Result.Fail(ChatService.Gone) : Result.Ok(), () => new { ok = true, chat });
    }

    /// <summary>A new question, in this chat or in a new one. With <paramref name="again"/> (a message) the same question once more.</summary>
    [HttpPost("ask")]
    public async Task<IActionResult> Ask(int? chatId, string? question, int? again)
    {
        var asked = again is { } messageId ? await chats.AskAgainAsync(Me, messageId) : await chats.AskAsync(Me, chatId, question);
        return Answer(asked, () => new { ok = true, chatId = asked.Value.ChatId, title = asked.Value.Title, messageId = asked.Value.MessageId });
    }

    [HttpPost("stop")]
    public async Task<IActionResult> Stop(int messageId) => Answer(await chats.StopAsync(Me, messageId));

    [HttpPost("{id:int}/rename")]
    public async Task<IActionResult> Rename(int id, string? title)
    {
        var renamed = await chats.RenameAsync(Me, id, title);
        return Answer(renamed, () => new { ok = true, title = renamed.Value });
    }

    [HttpPost("{id:int}/delete")]
    public async Task<IActionResult> Delete(int id) => Answer(await chats.DeleteAsync(Me, id));

    [HttpPost("{id:int}/undo")]
    public async Task<IActionResult> Undo(int id) => Answer(await chats.UndoAsync(Me, id));

    [HttpPost("delete-all")]
    public async Task<IActionResult> DeleteAll() => Answer(await chats.DeleteAllAsync(Me));

    [HttpGet("source")]
    public async Task<IActionResult> Source(int messageId, int number)
    {
        var source = await chats.ReadSourceAsync(Me, messageId, number);
        return Answer(source, () => new { ok = true, title = source.Value.Title, section = source.Value.Section, text = source.Value.Text });
    }

    private JsonResult Answer(Result result, Func<object>? done = null)
    {
        if (result.Succeeded) return Json(done?.Invoke() ?? new { ok = true });
        return new JsonResult(new { ok = false, error = result.Error, gone = result.Error == ChatService.Gone })
        {
            StatusCode = result.Error == ChatService.Gone ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest,
        };
    }
}
