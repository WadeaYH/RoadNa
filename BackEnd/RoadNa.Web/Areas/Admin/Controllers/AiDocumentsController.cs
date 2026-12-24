using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.AiDocuments;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/ai-documents. Super admin only: the documents the staff AI chat reads.
// [AllowRoles()] lets in the super admin and nobody else (managers and every other role are refused by the server).
// The super admin is otherwise "view only" inside the admin area, so every action that changes something is marked [AllowSuperAdminAction].
// [AllCities]: the documents belong to the platform (each one picks its own city), so the super admin's "working in" city must not hide anything here.
[Area("Admin")]
[AllowRoles]
[AllCities]
public class AiDocumentsController(IAiDocumentService documents, ICurrentUser user) : Controller
{
    private const long RequestLimit = 100L * 1024 * 1024;   // the real limit is AI_DOCUMENT_MAX_MB, checked by the service; this only stops absurd bodies

    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index(int page = 1) => View(new AiDocumentsPage(await documents.GetBoardAsync(page)));

    [HttpGet]
    public async Task<IActionResult> Download(int id)
    {
        var result = await documents.OpenOriginalAsync(Me, id);
        if (!result.Succeeded) return NotFound();

        // Never trusted: always sent as a download of unknown bytes, never shown in the browser.
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return File(result.Value.Content, "application/octet-stream", result.Value.FileName);
    }

    /// <summary>The text of a typed document, for the edit dialog.</summary>
    [HttpGet]
    public async Task<IActionResult> Text(int id)
    {
        var result = await documents.GetTypedTextAsync(Me, id);
        return result.Succeeded ? Json(new { ok = true, text = result.Value }) : Fail(result.Error);
    }

    [HttpPost, AllowSuperAdminAction, RequestSizeLimit(RequestLimit), RequestFormLimits(MultipartBodyLengthLimit = RequestLimit)]
    public async Task<IActionResult> AddFile(IFormFile? file, string? title, bool allCities, int[]? cities, string[]? roles, string? status)
    {
        if (file is null || file.Length == 0) return Fail("Choose a file to upload.");
        await using var content = file.OpenReadStream();
        return Saved(await documents.AddFileAsync(Me, Input(title, allCities, cities, roles, status), file.FileName, file.ContentType, content));
    }

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> AddText(string? title, string? text, bool allCities, int[]? cities, string[]? roles, string? status) =>
        Saved(await documents.AddTextAsync(Me, Input(title, allCities, cities, roles, status), text ?? ""));

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Update(int id, string? title, string? text, bool allCities, int[]? cities, string[]? roles, string? status) =>
        Saved(await documents.UpdateAsync(Me, id, Input(title, allCities, cities, roles, status), text));

    [HttpPost, AllowSuperAdminAction, RequestSizeLimit(RequestLimit), RequestFormLimits(MultipartBodyLengthLimit = RequestLimit)]
    public async Task<IActionResult> ReplaceFile(int id, IFormFile? file)
    {
        if (file is null || file.Length == 0) return Fail("Choose a file to upload.");
        await using var content = file.OpenReadStream();
        return Saved(await documents.ReplaceFileAsync(Me, id, file.FileName, file.ContentType, content));
    }

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await documents.DeleteAsync(Me, id);
        return result.Succeeded ? Json(new { ok = true, message = "Document deleted. " + result.Value.Message, synced = result.Value.Synced }) : Fail(result.Error);
    }

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> SyncNow()
    {
        var outcome = await documents.SyncNowAsync(Me);
        return outcome.Synced
            ? Json(new { ok = true, message = "The AI service now holds exactly the active documents.", synced = true })
            : Fail("The AI service is not answering. Your documents are safe; try again when it is running.");
    }

    // "All cities" ticked = every city, also the ones added later (no city rows); otherwise the cities ticked one by one.
    private static AiDocumentInput Input(string? title, bool allCities, int[]? cities, string[]? roles, string? status) =>
        new(title ?? "", allCities ? null : cities ?? [], roles ?? [], status ?? Statuses.AiDocumentStatus.Active);

    private IActionResult Saved(Result<AiDocumentSaved> result) =>
        result.Succeeded
            ? Json(new { ok = true, message = "Saved. " + result.Value.Sync.Message, synced = result.Value.Sync.Synced })
            : Fail(result.Error);

    private IActionResult Fail(string error)
    {
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = false, error });
    }
}
