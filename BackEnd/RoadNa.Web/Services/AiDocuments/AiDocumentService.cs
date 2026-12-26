using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.AiDocuments;

/// <summary>
/// What the super admin chooses for a document: its name, its cities, the roles that may read it, and active or blocked.
/// <see cref="CityIds"/> null = every city (also cities added later); otherwise at least one city.
/// </summary>
public sealed record AiDocumentInput(string Title, IReadOnlyCollection<int>? CityIds, IReadOnlyCollection<string> Roles, string Status);

/// <summary>A document was saved. <see cref="Sync"/> says whether the AI service already has the change.</summary>
public sealed record AiDocumentSaved(int Id, SyncOutcome Sync);

/// <summary><paramref name="Questions"/>: how many saved questions used it, everybody's together.</summary>
public sealed record AiDocumentRow(AiDocumentSummary Document, bool InSync, int Questions);

/// <summary>Everything the AI documents page shows: one page of documents; <see cref="Blocked"/> counts all of them.</summary>
public sealed record AiDocumentBoard(Paged<AiDocumentRow> Documents, IReadOnlyList<CityOption> Cities, SyncStatus Sync, int MaxMb, int Blocked);

public sealed record AiDocumentDownload(Stream Content, string FileName);

/// <summary>
/// The documents the staff AI chat reads. Only the super admin (role admin, no city) manages them.
/// Every change is saved in the database first and then pushed to the AI service; a push that fails never loses the change.
/// </summary>
public interface IAiDocumentService
{
    Task<AiDocumentBoard> GetBoardAsync(int page = 1);
    /// <summary>Saves an uploaded file: the text is taken out of it, and refused with a clear message when there is none.</summary>
    Task<Result<AiDocumentSaved>> AddFileAsync(int adminId, AiDocumentInput input, string fileName, string? contentType, Stream content);
    /// <summary>Saves text that was typed or pasted in.</summary>
    Task<Result<AiDocumentSaved>> AddTextAsync(int adminId, AiDocumentInput input, string text);
    /// <summary>Changes the name, cities, roles and status. For a typed document <paramref name="newText"/> replaces its text; a file's text only changes with a new file.</summary>
    Task<Result<AiDocumentSaved>> UpdateAsync(int adminId, int id, AiDocumentInput input, string? newText);
    /// <summary>Puts a new file in place of the old one (the name, cities, roles and status stay).</summary>
    Task<Result<AiDocumentSaved>> ReplaceFileAsync(int adminId, int id, string fileName, string? contentType, Stream content);
    Task<Result<SyncOutcome>> DeleteAsync(int adminId, int id);
    /// <summary>The text of a typed document, to edit it.</summary>
    Task<Result<string>> GetTypedTextAsync(int adminId, int id);
    /// <summary>The original file, for the download button.</summary>
    Task<Result<AiDocumentDownload>> OpenOriginalAsync(int adminId, int id);
    /// <summary>Makes the AI service hold exactly the active documents.</summary>
    Task<SyncOutcome> SyncNowAsync(int adminId);
}

public sealed class AiDocumentService(
    IAiDocumentRepository documents,
    IRepository<AiDocumentRole> roleRows,
    IRepository<AiDocumentCity> cityRows,
    IRepository<AppUser> users,
    IRepository<Municipality> cities,
    IAiDocumentFileStore files,
    IDocumentTextReader reader,
    IAiDocumentSync sync,
    IUnitOfWork unitOfWork,
    IOptions<AiDocumentOptions> options,
    TimeProvider clock) : IAiDocumentService
{
    private const int MaxTitle = 200;
    private const int MaxFileName = 260;

    public async Task<AiDocumentBoard> GetBoardAsync(int page = 1)
    {
        var list = await documents.PageSummariesAsync(page, Paging.Cards);
        var status = await sync.GetStatusAsync();
        var questions = await documents.CountQuestionsAsync(list.Items.Select(d => d.Id).ToList());
        var rows = list.With(list.Items.Select(d => new AiDocumentRow(d, status.InSync.GetValueOrDefault(d.Id), questions.GetValueOrDefault(d.Id))).ToList());
        var cityList = (await cities.ListAsync()).OrderBy(c => c.Name).Select(c => new CityOption(c.Id, c.Name)).ToList();
        return new AiDocumentBoard(rows, cityList, status, options.Value.MaxMb, await documents.CountAsync(d => d.Status == Statuses.AiDocumentStatus.Blocked));
    }

    public async Task<Result<AiDocumentSaved>> AddFileAsync(int adminId, AiDocumentInput input, string fileName, string? contentType, Stream content)
    {
        if (await CheckAdminAsync(adminId) is { } notAllowed) return Result<AiDocumentSaved>.Fail(notAllowed);
        var read = await ReadFileAsync(fileName, content);
        if (!read.Succeeded) return Result<AiDocumentSaved>.Fail(read.Error);

        var cleanName = Path.GetFileName(fileName);
        var checkedInput = await CheckInputAsync(input, defaultTitle: Path.GetFileNameWithoutExtension(cleanName));
        if (!checkedInput.Succeeded) return Result<AiDocumentSaved>.Fail(checkedInput.Error);

        var stored = await files.SaveAsync(read.Value.Bytes);
        var now = clock.GetUtcNow().UtcDateTime;
        var document = new AiDocument
        {
            Title = checkedInput.Value.Title, OriginalFileName = cleanName, StoredFileName = stored, ContentType = Short(contentType, 100),
            SizeBytes = read.Value.Bytes.Length, ExtractedText = read.Value.Text, Status = checkedInput.Value.Status,
            CreatedById = adminId, UpdatedById = adminId, CreatedAt = now, UpdatedAt = now,
            Roles = checkedInput.Value.Roles.Select(r => new AiDocumentRole { Role = r }).ToList(),
            Cities = NewCities(checkedInput.Value.CityIds),
        };
        return await SaveNewAsync(document, stored);
    }

    public async Task<Result<AiDocumentSaved>> AddTextAsync(int adminId, AiDocumentInput input, string text)
    {
        if (await CheckAdminAsync(adminId) is { } notAllowed) return Result<AiDocumentSaved>.Fail(notAllowed);
        var typed = CheckTyped(text);
        if (!typed.Succeeded) return Result<AiDocumentSaved>.Fail(typed.Error);
        var checkedInput = await CheckInputAsync(input, defaultTitle: "");
        if (!checkedInput.Succeeded) return Result<AiDocumentSaved>.Fail(checkedInput.Error);

        var now = clock.GetUtcNow().UtcDateTime;
        var document = new AiDocument
        {
            Title = checkedInput.Value.Title, ExtractedText = typed.Value, SizeBytes = System.Text.Encoding.UTF8.GetByteCount(typed.Value),
            Status = checkedInput.Value.Status,
            CreatedById = adminId, UpdatedById = adminId, CreatedAt = now, UpdatedAt = now,
            Roles = checkedInput.Value.Roles.Select(r => new AiDocumentRole { Role = r }).ToList(),
            Cities = NewCities(checkedInput.Value.CityIds),
        };
        return await SaveNewAsync(document, storedFile: null);
    }

    public async Task<Result<AiDocumentSaved>> UpdateAsync(int adminId, int id, AiDocumentInput input, string? newText)
    {
        if (await CheckAdminAsync(adminId) is { } notAllowed) return Result<AiDocumentSaved>.Fail(notAllowed);
        var document = await documents.GetWithRolesAsync(id);
        if (document is null) return Result<AiDocumentSaved>.Fail("That document no longer exists.");
        var checkedInput = await CheckInputAsync(input, defaultTitle: document.Title);
        if (!checkedInput.Succeeded) return Result<AiDocumentSaved>.Fail(checkedInput.Error);

        if (newText is not null && document.StoredFileName is null)
        {
            var typed = CheckTyped(newText);
            if (!typed.Succeeded) return Result<AiDocumentSaved>.Fail(typed.Error);
            document.ExtractedText = typed.Value;
            document.SizeBytes = System.Text.Encoding.UTF8.GetByteCount(typed.Value);
        }

        document.Title = checkedInput.Value.Title;
        document.Status = checkedInput.Value.Status;
        SetRoles(document, checkedInput.Value.Roles);
        SetCities(document, checkedInput.Value.CityIds);
        Touch(document, adminId);
        await unitOfWork.SaveChangesAsync();
        return Result<AiDocumentSaved>.Ok(new AiDocumentSaved(id, await sync.PushAsync(id)));
    }

    public async Task<Result<AiDocumentSaved>> ReplaceFileAsync(int adminId, int id, string fileName, string? contentType, Stream content)
    {
        if (await CheckAdminAsync(adminId) is { } notAllowed) return Result<AiDocumentSaved>.Fail(notAllowed);
        var document = await documents.GetWithRolesAsync(id);
        if (document is null) return Result<AiDocumentSaved>.Fail("That document no longer exists.");
        var read = await ReadFileAsync(fileName, content);
        if (!read.Succeeded) return Result<AiDocumentSaved>.Fail(read.Error);

        var oldFile = document.StoredFileName;
        var stored = await files.SaveAsync(read.Value.Bytes);
        document.OriginalFileName = Path.GetFileName(fileName);
        document.StoredFileName = stored;
        document.ContentType = Short(contentType, 100);
        document.SizeBytes = read.Value.Bytes.Length;
        document.ExtractedText = read.Value.Text;
        Touch(document, adminId);
        try
        {
            await unitOfWork.SaveChangesAsync();
        }
        catch
        {
            files.Archive(stored);   // the new file never became part of a document
            throw;
        }
        files.Archive(oldFile);
        return Result<AiDocumentSaved>.Ok(new AiDocumentSaved(id, await sync.PushAsync(id)));
    }

    public async Task<Result<SyncOutcome>> DeleteAsync(int adminId, int id)
    {
        if (await CheckAdminAsync(adminId) is { } notAllowed) return Result<SyncOutcome>.Fail(notAllowed);
        var document = await documents.GetWithRolesAsync(id);
        if (document is null) return Result<SyncOutcome>.Fail("That document no longer exists.");

        foreach (var role in document.Roles.ToList()) roleRows.Remove(role);
        foreach (var city in document.Cities.ToList()) cityRows.Remove(city);
        documents.Remove(document);
        await unitOfWork.SaveChangesAsync();
        files.Archive(document.StoredFileName);
        return Result<SyncOutcome>.Ok(await sync.RemoveAsync(id));
    }

    public async Task<Result<string>> GetTypedTextAsync(int adminId, int id)
    {
        if (await CheckAdminAsync(adminId) is { } notAllowed) return Result<string>.Fail(notAllowed);
        var document = await documents.FindAsync(id);
        if (document is null) return Result<string>.Fail("That document no longer exists.");
        return document.StoredFileName is null ? Result<string>.Ok(document.ExtractedText) : Result<string>.Fail("The text of an uploaded file changes only with a new file.");
    }

    public async Task<Result<AiDocumentDownload>> OpenOriginalAsync(int adminId, int id)
    {
        if (await CheckAdminAsync(adminId) is { } notAllowed) return Result<AiDocumentDownload>.Fail(notAllowed);
        var document = await documents.FindAsync(id);
        if (document?.StoredFileName is null) return Result<AiDocumentDownload>.Fail("That document has no file to download (its text was typed in).");
        var stream = files.Open(document.StoredFileName);
        if (stream is null) return Result<AiDocumentDownload>.Fail("The saved file is missing from the server.");
        return Result<AiDocumentDownload>.Ok(new AiDocumentDownload(stream, document.OriginalFileName ?? "document"));
    }

    public async Task<SyncOutcome> SyncNowAsync(int adminId) =>
        await CheckAdminAsync(adminId) is null ? await sync.SyncAllAsync() : new SyncOutcome(false);

    // ---------- helpers ----------

    /// <summary>The service double-checks the person (the controller already allowed only the super admin): role admin and no city.</summary>
    private async Task<string?> CheckAdminAsync(int adminId)
    {
        var user = await users.FindAsync(adminId);
        return user is { Role: Statuses.AppUserRole.Admin, MunicipalityId: null, IsActive: true } ? null : "Only the super admin can manage AI documents.";
    }

    private async Task<Result<(byte[] Bytes, string Text)>> ReadFileAsync(string fileName, Stream content)
    {
        var name = Path.GetFileName(fileName ?? "");
        if (string.IsNullOrWhiteSpace(name) || name.Length > MaxFileName) return Result<(byte[], string)>.Fail("Choose a file to upload (its name may be up to 260 characters).");

        // Read at most one byte more than the limit, so a huge file is refused without being loaded whole.
        using var buffer = new MemoryStream();
        var limit = options.Value.MaxBytes;
        await content.CopyToAsync(new LimitedStream(buffer, limit + 1));
        if (buffer.Length > limit) return Result<(byte[], string)>.Fail($"\"{name}\" is bigger than {options.Value.MaxMb} MB, which is the limit for one document.");

        var bytes = buffer.ToArray();
        var text = reader.Read(name, bytes);
        return text.Succeeded ? Result<(byte[], string)>.Ok((bytes, text.Value)) : Result<(byte[], string)>.Fail(text.Error);
    }

    private static Result<string> CheckTyped(string? text)
    {
        var clean = DocumentTextReader.Clean(text ?? "");
        if (clean.Length < 3 || !clean.Any(char.IsLetterOrDigit)) return Result<string>.Fail("Type or paste some text for the document.");
        if (clean.Length > DocumentTextReader.MaxCharacters) return Result<string>.Fail($"One document may have up to {DocumentTextReader.MaxCharacters:N0} characters. Split it into smaller documents.");
        return Result<string>.Ok(clean);
    }

    private async Task<Result<AiDocumentInput>> CheckInputAsync(AiDocumentInput input, string defaultTitle)
    {
        var title = (input.Title ?? "").Trim();
        if (title == "") title = defaultTitle.Trim();
        if (title == "") return Result<AiDocumentInput>.Fail("Give the document a title.");
        if (title.Length > MaxTitle) return Result<AiDocumentInput>.Fail($"The title can have up to {MaxTitle} characters.");

        var roles = (input.Roles ?? []).Distinct().ToList();
        if (roles.Count == 0) return Result<AiDocumentInput>.Fail("Choose at least one role that may read this document.");
        if (roles.Any(r => !Statuses.AiDocumentRoleRole.All.Contains(r))) return Result<AiDocumentInput>.Fail("One of the chosen roles is not a staff role.");

        if (!Statuses.AiDocumentStatus.All.Contains(input.Status ?? "")) return Result<AiDocumentInput>.Fail("The status must be active or blocked.");

        List<int>? cityIds = null;   // null = every city
        if (input.CityIds is not null)
        {
            cityIds = input.CityIds.Distinct().ToList();
            if (cityIds.Count == 0) return Result<AiDocumentInput>.Fail("Choose at least one city, or All cities.");
            var known = await cities.CountAsync(c => cityIds.Contains(c.Id));
            if (known != cityIds.Count) return Result<AiDocumentInput>.Fail("One of the chosen cities does not exist.");
        }

        return Result<AiDocumentInput>.Ok(new AiDocumentInput(title, cityIds, roles, input.Status!));
    }

    private async Task<Result<AiDocumentSaved>> SaveNewAsync(AiDocument document, string? storedFile)
    {
        documents.Add(document);
        try
        {
            await unitOfWork.SaveChangesAsync();
        }
        catch
        {
            files.Archive(storedFile);   // the file never became part of a document
            throw;
        }
        return Result<AiDocumentSaved>.Ok(new AiDocumentSaved(document.Id, await sync.PushAsync(document.Id)));
    }

    /// <summary>Makes the document's roles exactly <paramref name="wanted"/>: removes the ones no longer chosen, adds the new ones.</summary>
    private void SetRoles(AiDocument document, IReadOnlyCollection<string> wanted)
    {
        foreach (var role in document.Roles.Where(r => !wanted.Contains(r.Role)).ToList())
        {
            document.Roles.Remove(role);
            roleRows.Remove(role);
        }
        foreach (var role in wanted.Where(w => document.Roles.All(r => r.Role != w))) document.Roles.Add(new AiDocumentRole { DocumentId = document.Id, Role = role });
    }

    private static List<AiDocumentCity> NewCities(IReadOnlyCollection<int>? cityIds) =>
        (cityIds ?? []).Select(id => new AiDocumentCity { MunicipalityId = id }).ToList();

    /// <summary>Makes the document's cities exactly <paramref name="wanted"/> (null = every city, so no rows).</summary>
    private void SetCities(AiDocument document, IReadOnlyCollection<int>? wanted)
    {
        var keep = wanted ?? [];
        foreach (var city in document.Cities.Where(c => !keep.Contains(c.MunicipalityId)).ToList())
        {
            document.Cities.Remove(city);
            cityRows.Remove(city);
        }
        foreach (var id in keep.Where(id => document.Cities.All(c => c.MunicipalityId != id))) document.Cities.Add(new AiDocumentCity { DocumentId = document.Id, MunicipalityId = id });
    }

    private void Touch(AiDocument document, int adminId)
    {
        document.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        document.UpdatedById = adminId;
    }

    private static string? Short(string? value, int max) => string.IsNullOrWhiteSpace(value) ? null : value.Length <= max ? value : value[..max];
}

/// <summary>Copies at most <c>limit</c> bytes into the inner stream and silently ignores the rest.</summary>
internal sealed class LimitedStream(Stream inner, long limit) : Stream
{
    private long written;

    public override void Write(byte[] buffer, int offset, int count)
    {
        var room = (int)Math.Min(count, limit - written);
        if (room <= 0) return;
        inner.Write(buffer, offset, room);
        written += room;
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        var room = (int)Math.Min(buffer.Length, limit - written);
        if (room <= 0) return;
        inner.Write(buffer[..room]);
        written += room;
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancel) { Write(buffer, offset, count); return Task.CompletedTask; }
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancel = default) { Write(buffer.Span); return ValueTask.CompletedTask; }
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => written;
    public override long Position { get => written; set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
