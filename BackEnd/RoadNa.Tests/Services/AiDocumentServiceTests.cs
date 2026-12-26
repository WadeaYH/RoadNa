using System.Reflection;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using RoadNa.Web.Areas.Admin.Controllers;
using RoadNa.Web.Data;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.AiDocuments;

namespace RoadNa.Tests.Services;

/// <summary>The super admin's AI documents: saved in the database, pushed to the AI service, and never readable by the wrong city, role or status.</summary>
public class AiDocumentServiceTests : ServiceTest
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "roadna-aidocs-" + Guid.NewGuid().ToString("N"));
    private readonly FakeAiDocumentClient aiService = new();

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddLogging();
        services.AddSingleton<IOptions<AiDocumentOptions>>(Options.Create(new AiDocumentOptions { RootPath = folder, MaxMb = 1 }));
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { ContentRootPath = folder });
        new AiDocumentModule().Register(services, new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        services.AddSingleton<IAiDocumentClient>(aiService);   // never call a real AI service from a test
    }

    protected override Task DisposeAsyncCore()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        return Task.CompletedTask;
    }

    private static readonly string[] AllRoles = Statuses.AiDocumentRoleRole.All;
    private static MemoryStream Text(string text) => new(Encoding.UTF8.GetBytes(text));
    // city null = "All cities"; one id = that city only. Several cities: new AiDocumentInput(...) directly.
    private static AiDocumentInput Input(string title = "Night crew rules", int? city = null, string[]? roles = null, string status = "active") =>
        new(title, city is null ? null : [city.Value], roles ?? AllRoles, status);

    private IAiDocumentService Service => Get<IAiDocumentService>();
    private async Task<AppUser> SuperAdminAsync() => await AddUserAsync(null, Statuses.AppUserRole.Admin);

    private async Task<int> AddAsync(AppUser admin, AiDocumentInput? input = null, string body = "Night crews wear the green vest.", string file = "rules.md")
    {
        var saved = await Service.AddFileAsync(admin.Id, input ?? Input(), file, "text/markdown", Text(body));
        Assert.True(saved.Succeeded, saved.Error);
        return saved.Value.Id;
    }

    // ---- who may manage ----

    [Fact]
    public async Task Only_the_super_admin_can_add_edit_block_delete_download_or_sync()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        var id = await AddAsync(admin);

        foreach (var notAllowed in new[] { w.Manager, w.Reviewer, w.Supervisor, w.Leader, w.Member, w.Resident })
        {
            Assert.False((await Service.AddFileAsync(notAllowed.Id, Input(), "a.txt", null, Text("hello there"))).Succeeded);
            Assert.False((await Service.AddTextAsync(notAllowed.Id, Input(), "hello there")).Succeeded);
            Assert.False((await Service.UpdateAsync(notAllowed.Id, id, Input("Other"), null)).Succeeded);
            Assert.False((await Service.ReplaceFileAsync(notAllowed.Id, id, "b.txt", null, Text("hello there"))).Succeeded);
            Assert.False((await Service.DeleteAsync(notAllowed.Id, id)).Succeeded);
            Assert.False((await Service.OpenOriginalAsync(notAllowed.Id, id)).Succeeded);
            Assert.False((await Service.SyncNowAsync(notAllowed.Id)).Synced);
        }
        Assert.Equal("Night crew rules", (await Get<ApplicationDbContext>().AiDocuments.FindAsync(id))!.Title);
    }

    [Fact]
    public async Task An_admin_who_belongs_to_a_city_or_is_turned_off_is_not_the_super_admin()
    {
        var w = await SetUpWorldAsync();
        var cityAdmin = await AddUserAsync(w.City, Statuses.AppUserRole.Admin);
        Assert.False((await Service.AddTextAsync(cityAdmin.Id, Input(), "hello there")).Succeeded);

        var off = await SuperAdminAsync();
        await ChangeAsync(db => db.Users.Find(off.Id)!.IsActive = false);
        Assert.False((await Service.AddTextAsync(off.Id, Input(), "hello there")).Succeeded);
    }

    [Fact]
    public void The_controller_is_for_the_super_admin_only_and_every_change_is_marked_as_a_super_admin_action()
    {
        var type = typeof(AiDocumentsController);
        var roles = type.GetCustomAttributes<AuthorizeAttribute>().Single().Roles;
        Assert.Equal(Statuses.AppUserRole.Admin, roles);            // no manager, reviewer, supervisor or crew role is listed

        var changes = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpPostAttribute>().Any()).ToList();
        Assert.Equal(["AddFile", "AddText", "Delete", "ReplaceFile", "SyncNow", "Update"], changes.Select(m => m.Name).Order());
        Assert.NotNull(type.GetCustomAttribute<AllCitiesAttribute>());   // the working city must not hide the super admin's own account
        foreach (var m in changes)
        {
            Assert.True(m.GetCustomAttributes<AllowSuperAdminActionAttribute>().Any(), m.Name);
        }
    }

    // ---- adding and what the AI service gets ----

    [Fact]
    public async Task A_file_is_saved_with_its_text_pushed_to_the_ai_service_and_the_original_kept_under_a_random_name()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        var saved = await Service.AddFileAsync(admin.Id, Input("Response times", w.City.Id, [Statuses.AppUserRole.Manager, Statuses.AppUserRole.Reviewer]), "../times.md", "text/markdown", Text("# Times\n\nCritical: 4 hours."));

        Assert.True(saved.Succeeded, saved.Error);
        Assert.True(saved.Value.Sync.Synced);
        var row = await Get<ApplicationDbContext>().AiDocuments.Include(d => d.Roles).Include(d => d.Cities).SingleAsync(d => d.Id == saved.Value.Id);
        Assert.Equal("times.md", row.OriginalFileName);                                // a path in the name is dropped
        Assert.Matches("^[0-9a-f]{32}$", row.StoredFileName!);                         // random, no extension
        Assert.True(File.Exists(Path.Combine(folder, row.StoredFileName!)));
        Assert.Equal([w.City.Id], row.Cities.Select(c => c.MunicipalityId));
        Assert.Equal(admin.Id, row.CreatedById);

        var pushed = aiService.Held[row.Id];
        Assert.Equal("Response times", pushed.Title);
        Assert.Equal([w.City.Id], pushed.MunicipalityIds);
        Assert.Equal(["manager", "reviewer"], pushed.Roles.Order());
        Assert.Contains("Critical: 4 hours.", pushed.Text);
    }

    [Fact]
    public async Task The_title_defaults_to_the_file_name_and_typed_text_needs_no_file()
    {
        var admin = await SuperAdminAsync();
        var fromFile = await Service.AddFileAsync(admin.Id, Input(""), "Budget rules 2027.txt", null, Text("Transfers above 20,000 JOD need the council."));
        var db = Get<ApplicationDbContext>();
        Assert.Equal("Budget rules 2027", (await db.AiDocuments.FindAsync(fromFile.Value.Id))!.Title);

        var typed = await Service.AddTextAsync(admin.Id, Input("Typed note"), "Use cones at night.");
        var row = await db.AiDocuments.FindAsync(typed.Value.Id);
        Assert.Null(row!.StoredFileName);
        Assert.Null(row.OriginalFileName);
        Assert.False((await Service.OpenOriginalAsync(admin.Id, row.Id)).Succeeded);   // nothing to download
        Assert.True(aiService.Held.ContainsKey(row.Id));
    }

    [Fact]
    public async Task A_blocked_document_is_saved_but_never_given_to_the_ai_service()
    {
        var admin = await SuperAdminAsync();
        var id = await AddAsync(admin, Input(status: "blocked"));
        Assert.DoesNotContain(id, aiService.Held.Keys);

        Assert.True((await Service.UpdateAsync(admin.Id, id, Input(status: "active"), null)).Succeeded);   // unblock
        Assert.Contains(id, aiService.Held.Keys);
        Assert.True((await Service.UpdateAsync(admin.Id, id, Input(status: "blocked"), null)).Succeeded);  // block again: taken away at once
        Assert.DoesNotContain(id, aiService.Held.Keys);
    }

    [Fact]
    public async Task Editing_changes_title_city_roles_and_status_and_records_who_and_when()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        var other = await SuperAdminAsync();
        var id = await AddAsync(admin);
        Clock.Advance(TimeSpan.FromHours(2));

        var updated = await Service.UpdateAsync(other.Id, id, Input("New title", w.City.Id, [Statuses.AppUserRole.Supervisor]), null);

        Assert.True(updated.Succeeded, updated.Error);
        var row = await Get<ApplicationDbContext>().AiDocuments.Include(d => d.Roles).Include(d => d.Cities).SingleAsync(d => d.Id == id);
        Assert.Equal("New title", row.Title);
        Assert.Equal([w.City.Id], row.Cities.Select(c => c.MunicipalityId));
        Assert.Equal(["supervisor"], row.Roles.Select(r => r.Role));
        Assert.Equal(admin.Id, row.CreatedById);
        Assert.Equal(other.Id, row.UpdatedById);
        Assert.True(row.UpdatedAt > row.CreatedAt);
        Assert.Equal(["supervisor"], aiService.Held[id].Roles);
        Assert.Equal(AiDocumentSync.VersionOf(row), aiService.Held[id].Version);
    }

    [Fact]
    public async Task Typed_text_can_be_edited_but_an_uploaded_files_text_changes_only_with_a_new_file()
    {
        var admin = await SuperAdminAsync();
        var typed = (await Service.AddTextAsync(admin.Id, Input("Typed"), "Old words here.")).Value.Id;
        var file = await AddAsync(admin, body: "Words from the file.");

        await Service.UpdateAsync(admin.Id, typed, Input("Typed"), "New words here.");
        await Service.UpdateAsync(admin.Id, file, Input("File doc"), "Sneaky replacement text");

        Assert.Equal("New words here.", aiService.Held[typed].Text);
        Assert.Equal("Words from the file.", aiService.Held[file].Text);
    }

    [Fact]
    public async Task Replacing_the_file_swaps_the_text_and_moves_the_old_original_to_the_removed_folder()
    {
        var admin = await SuperAdminAsync();
        var id = await AddAsync(admin, body: "Old words in the first file.");
        var oldStored = (await Get<ApplicationDbContext>().AiDocuments.FindAsync(id))!.StoredFileName!;

        var replaced = await Service.ReplaceFileAsync(admin.Id, id, "second.txt", null, Text("New words in the second file."));

        Assert.True(replaced.Succeeded, replaced.Error);
        var row = await Get<ApplicationDbContext>().AiDocuments.FindAsync(id);
        Assert.Equal("second.txt", row!.OriginalFileName);
        Assert.NotEqual(oldStored, row.StoredFileName);
        Assert.Equal("New words in the second file.", aiService.Held[id].Text);
        Assert.False(File.Exists(Path.Combine(folder, oldStored)));
        Assert.True(File.Exists(Path.Combine(folder, "removed", oldStored)));      // archived, not erased
        Assert.True(File.Exists(Path.Combine(folder, row.StoredFileName!)));
    }

    [Fact]
    public async Task A_refused_replacement_leaves_the_document_as_it_was()
    {
        var admin = await SuperAdminAsync();
        var id = await AddAsync(admin, body: "Keep these words.");

        var png = new MemoryStream([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0]);
        var replaced = await Service.ReplaceFileAsync(admin.Id, id, "photo.png", null, png);

        Assert.False(replaced.Succeeded);
        Assert.Contains("\"photo.png\"", replaced.Error);
        Assert.Equal("Keep these words.", aiService.Held[id].Text);
        Assert.Equal("rules.md", (await Get<ApplicationDbContext>().AiDocuments.FindAsync(id))!.OriginalFileName);
    }

    [Fact]
    public async Task Delete_removes_it_from_the_database_and_the_ai_service_and_archives_the_original()
    {
        var admin = await SuperAdminAsync();
        var id = await AddAsync(admin);
        var stored = (await Get<ApplicationDbContext>().AiDocuments.FindAsync(id))!.StoredFileName!;

        var deleted = await Service.DeleteAsync(admin.Id, id);

        Assert.True(deleted.Succeeded, deleted.Error);
        Assert.Null(await Get<ApplicationDbContext>().AiDocuments.FindAsync(id));
        Assert.Empty(await Get<ApplicationDbContext>().AiDocumentRoles.Where(r => r.DocumentId == id).ToListAsync());
        Assert.DoesNotContain(id, aiService.Held.Keys);
        Assert.True(File.Exists(Path.Combine(folder, "removed", stored)));
        Assert.False((await Service.DeleteAsync(admin.Id, id)).Succeeded);   // it is gone
    }

    // ---- refusals ----

    [Fact]
    public async Task Unreadable_files_are_refused_with_a_message_that_names_the_file_and_nothing_is_saved()
    {
        var admin = await SuperAdminAsync();
        var db = Get<ApplicationDbContext>();

        var exe = await Service.AddFileAsync(admin.Id, Input(), "setup.exe", null, new MemoryStream([0x4D, 0x5A, 0x90, 0, 3, 0]));
        var scan = await Service.AddFileAsync(admin.Id, Input(), "scan.jpg", null, new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0, 0, 16]));

        Assert.False(exe.Succeeded);
        Assert.Contains("\"setup.exe\"", exe.Error);
        Assert.Contains("executable", exe.Error);
        Assert.Contains("\"scan.jpg\"", scan.Error);
        Assert.Equal(0, await db.AiDocuments.CountAsync());
        Assert.Empty(aiService.Held);
        Assert.False(Directory.Exists(folder) && Directory.EnumerateFiles(folder).Any());   // not even the original was kept
    }

    [Fact]
    public async Task A_file_over_the_size_limit_is_refused_and_so_are_bad_choices()
    {
        var admin = await SuperAdminAsync();
        var big = await Service.AddFileAsync(admin.Id, Input(), "big.txt", null, new MemoryStream(Enumerable.Repeat((byte)'a', 1024 * 1024 + 5).ToArray()));
        Assert.Contains("1 MB", big.Error);

        Assert.False((await Service.AddTextAsync(admin.Id, Input(roles: []), "hello there")).Succeeded);                 // no role
        Assert.False((await Service.AddTextAsync(admin.Id, Input(roles: ["resident"]), "hello there")).Succeeded);       // residents never use the chat
        Assert.False((await Service.AddTextAsync(admin.Id, Input(status: "deleted"), "hello there")).Succeeded);
        Assert.False((await Service.AddTextAsync(admin.Id, Input(city: 999_999), "hello there")).Succeeded);
        Assert.False((await Service.AddTextAsync(admin.Id, Input(title: new string('x', 201)), "hello there")).Succeeded);
        Assert.False((await Service.AddTextAsync(admin.Id, Input(), "  ")).Succeeded);
        Assert.Equal(0, await Get<ApplicationDbContext>().AiDocuments.CountAsync());
    }

    // ---- download ----

    [Fact]
    public async Task The_original_can_be_downloaded_byte_for_byte_by_its_real_name()
    {
        var admin = await SuperAdminAsync();
        var id = await AddAsync(admin, body: "Original bytes.", file: "Original.md");

        var download = await Service.OpenOriginalAsync(admin.Id, id);

        Assert.True(download.Succeeded);
        Assert.Equal("Original.md", download.Value.FileName);
        using var reader = new StreamReader(download.Value.Content);
        Assert.Equal("Original bytes.", await reader.ReadToEndAsync());
    }

    // ---- the AI service is off ----

    [Fact]
    public async Task When_the_ai_service_is_off_the_document_is_still_saved_and_a_later_sync_catches_up()
    {
        var admin = await SuperAdminAsync();
        aiService.Online = false;

        var saved = await Service.AddFileAsync(admin.Id, Input(), "rules.md", null, Text("Night crews wear the green vest."));

        Assert.True(saved.Succeeded, saved.Error);
        Assert.False(saved.Value.Sync.Synced);
        Assert.Contains("will get this when it is back", saved.Value.Sync.Message);
        Assert.NotNull(await Get<ApplicationDbContext>().AiDocuments.FindAsync(saved.Value.Id));
        var state = Get<AiDocumentSyncState>();
        Assert.True(state.Due);

        var board = await Service.GetBoardAsync();                      // the page shows it as waiting, not as broken
        Assert.False(board.Sync.Online);
        Assert.Equal(1, board.Sync.Waiting);

        aiService.Online = true;
        Assert.True((await Service.SyncNowAsync(admin.Id)).Synced);
        Assert.Contains(saved.Value.Id, aiService.Held.Keys);
        Assert.False(state.Due);
        Assert.Equal(0, (await Service.GetBoardAsync()).Sync.Waiting);
    }

    [Fact]
    public async Task Sync_now_sends_exactly_the_active_documents_and_drops_what_the_database_no_longer_has()
    {
        var admin = await SuperAdminAsync();
        var active = await AddAsync(admin, Input("Active one"));
        var blocked = await AddAsync(admin, Input("Blocked one", status: "blocked"));
        aiService.Held[9999] = new AiDocumentPush(9999, "Ghost", [], ["manager"], "A document deleted while the service was off.", "1");

        Assert.True((await Service.GetBoardAsync()).Sync.NotInDatabase == 1);   // the page notices it
        Assert.True((await Service.SyncNowAsync(admin.Id)).Synced);

        Assert.Equal([active], aiService.Held.Keys);
        Assert.DoesNotContain(blocked, aiService.Held.Keys);
    }

    [Fact]
    public async Task The_board_lists_every_document_with_who_changed_it_and_whether_the_ai_is_up_to_date()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        await AddAsync(admin, Input("For Irbid", w.City.Id, [Statuses.AppUserRole.Manager]));
        await AddAsync(admin, Input("For everyone", null), file: "all.txt");

        var board = await Service.GetBoardAsync();

        Assert.Equal(["For everyone", "For Irbid"], board.Documents.Items.Select(r => r.Document.Title).Order());
        Assert.All(board.Documents.Items, r => Assert.True(r.InSync));
        var irbid = board.Documents.Items.Single(r => r.Document.Title == "For Irbid").Document;
        Assert.Equal([w.City.Name], irbid.CityNames);
        Assert.False(irbid.AllCities);
        Assert.True(board.Documents.Items.Single(r => r.Document.Title == "For everyone").Document.AllCities);
        Assert.Equal(["manager"], irbid.Roles);
        Assert.Equal("Test person", irbid.UpdatedByName);
        Assert.Equal(1, board.MaxMb);
    }

    // ---- several cities ----

    [Fact]
    public async Task A_document_can_belong_to_several_cities_and_go_back_to_all_cities()
    {
        var w = await SetUpWorldAsync();
        var second = await AddCityAsync("TB");
        var admin = await SuperAdminAsync();

        var id = await AddAsync(admin, new AiDocumentInput("Two cities", [w.City.Id, second.Id, second.Id], AllRoles, "active"));

        var db = Get<ApplicationDbContext>();
        var row = await db.AiDocuments.Include(d => d.Cities).SingleAsync(d => d.Id == id);
        Assert.Equal(new[] { w.City.Id, second.Id }.Order(), row.Cities.Select(c => c.MunicipalityId).Order());   // a city ticked twice is kept once
        Assert.Equal(new[] { w.City.Id, second.Id }.Order(), aiService.Held[id].MunicipalityIds);

        var board = await Service.GetBoardAsync();
        Assert.Equal(new[] { w.City.Name, second.Name }.Order(), board.Documents.Items.Single().Document.CityNames);

        // Down to one city, then back to every city (no city rows left).
        Assert.True((await Service.UpdateAsync(admin.Id, id, Input("Two cities", second.Id), null)).Succeeded);
        Assert.Equal([second.Id], aiService.Held[id].MunicipalityIds);
        Assert.True((await Service.UpdateAsync(admin.Id, id, Input("Two cities"), null)).Succeeded);
        Assert.Empty(aiService.Held[id].MunicipalityIds);
        Assert.False(await Get<ApplicationDbContext>().AiDocumentCities.AnyAsync(c => c.DocumentId == id));
    }

    [Fact]
    public async Task No_city_ticked_or_an_unknown_city_is_refused_and_deleting_removes_the_cities_too()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();

        var none = await Service.AddTextAsync(admin.Id, new AiDocumentInput("Nobody", [], AllRoles, "active"), "hello there");
        Assert.False(none.Succeeded);
        Assert.Contains("at least one city", none.Error);
        Assert.False((await Service.AddTextAsync(admin.Id, new AiDocumentInput("Mixed", [w.City.Id, 999_999], AllRoles, "active"), "hello there")).Succeeded);

        var id = await AddAsync(admin, new AiDocumentInput("To delete", [w.City.Id], AllRoles, "active"));
        Assert.True((await Service.DeleteAsync(admin.Id, id)).Succeeded);
        Assert.False(await Get<ApplicationDbContext>().AiDocumentCities.AnyAsync(c => c.DocumentId == id));
    }

    // ---- how many questions used a document ----

    [Fact]
    public async Task The_board_counts_the_saved_questions_that_used_a_document_and_nothing_else()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        int used = await AddAsync(admin, Input("Used")), once = await AddAsync(admin, Input("Once")), never = await AddAsync(admin, Input("Never"));
        AiChatMessage Asked(string state, params int[] documents) => new()
        {
            Question = "Private words", Answer = "Private answer", State = state, Role = Statuses.AppUserRole.Manager,
            Sources = documents.Select((d, i) => new AiChatSource { Number = (byte)(i + 1), Title = "T", Passage = "P", DocumentId = d, FileName = "f" }).ToList(),
        };
        AiChat Chat(AppUser person, DateTime? deleted, params AiChatMessage[] messages) => new() { UserId = person.Id, MunicipalityId = w.City.Id, Title = "Private title", DeletedAt = deleted, Messages = [.. messages] };
        const string done = Statuses.AiChatMessageState.Done;
        await ChangeAsync(db => db.AiChats.AddRange(
            Chat(w.Manager, null, Asked(done, used, used, used), Asked(done, used, once), Asked(Statuses.AiChatMessageState.Writing, used)),   // three times in one answer is once
            Chat(w.Reviewer, null, Asked(done, used)),
            Chat(w.Supervisor, Clock.GetUtcNow().UtcDateTime, Asked(done, used, once))));                                                       // deleted, Undo still works

        // As the super admin, whose own chats are the only ones the filter lets through.
        var service = SignedIn(admin).GetRequiredService<IAiDocumentService>();
        using var sent = new CountCommands("ai_chat_source");
        var rows = (await service.GetBoardAsync()).Documents.Items.ToDictionary(r => r.Document.Id, r => r.Questions);

        Assert.Equal((3, 1, 0), (rows[used], rows[once], rows[never]));
        Assert.Equal(1, sent.Count);   // one query for the whole list
    }

    [Theory]
    [InlineData(0, "No saved question used it yet")]
    [InlineData(1, "1 saved question used it")]
    [InlineData(12, "12 saved questions used it")]
    public void The_words_say_what_is_counted(int questions, string words) => Assert.Equal(words, RoadNa.Web.Areas.Admin.ViewModels.AiDocumentsPage.QuestionsText(questions));
}
