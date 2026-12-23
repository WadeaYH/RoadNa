using System.Text.RegularExpressions;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Tests.Services;

/// <summary>The icon sprite and the pictures of the resident's messages.</summary>
public class ReportIconTests
{
    private static string Sprite()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "RoadNa.Web"))) folder = folder.Parent;
        Assert.NotNull(folder);
        return File.ReadAllText(Path.Combine(folder.FullName, "RoadNa.Web", "Views", "Shared", "_Icons.cshtml"));
    }

    private static List<string> Ids() => Regex.Matches(Sprite(), "<symbol id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();

    [Fact]
    public void No_icon_id_is_used_twice()
    {
        var twice = Ids().GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(twice);
    }

    [Theory]
    [InlineData("i-report-road")]
    [InlineData("i-report-lamp")]
    [InlineData("i-report-drain")]
    [InlineData("i-report-bag")]
    [InlineData("i-report-tree")]
    [InlineData("i-report-sign")]
    [InlineData("i-report-vote")]
    [InlineData("i-report-hand")]
    [InlineData("i-report-talk")]
    [InlineData("i-report-paper")]
    [InlineData("i-mark-work")]
    [InlineData("i-mark-late")]
    [InlineData("i-mark-ok")]
    [InlineData("i-mark-no")]
    [InlineData("i-mark-more")]
    [InlineData("i-mark-talk")]
    [InlineData("i-spot")]
    public void The_sprite_has_the_icon(string id) => Assert.Contains(id, Ids());

    private static NoteRow Note(string kind, string? category) => new(kind, "Title", "Body", DateTime.UtcNow, true, category is null ? null : 1, category);

    [Theory]
    [InlineData(NotificationKinds.InProgress, "i-mark-work")]
    [InlineData(NotificationKinds.DeadlineMoved, "i-mark-late")]
    [InlineData(NotificationKinds.Fixed, "i-mark-ok")]
    [InlineData(NotificationKinds.Rejected, "i-mark-no")]
    [InlineData(NotificationKinds.Merged, "i-mark-more")]
    [InlineData(NotificationKinds.Comment, "i-mark-talk")]
    public void A_message_about_a_report_shows_its_icon_with_a_mark(string kind, string mark)
    {
        var note = Note(kind, "Water & Drains");
        Assert.Equal("i-report-drain", note.Icon);
        Assert.Equal(mark, note.Mark?.Icon);
        Assert.Equal(kind == NotificationKinds.Fixed, note.IsFixed);
    }

    [Theory]
    [InlineData(NotificationKinds.ProposalDecided, "i-report-vote")]
    [InlineData(NotificationKinds.VolunteerInvite, "i-report-hand")]
    [InlineData(NotificationKinds.VolunteerAnswer, "i-report-talk")]
    [InlineData(NotificationKinds.PolicyChanged, "i-report-paper")]
    public void A_message_about_something_else_shows_its_subject(string kind, string icon)
    {
        var note = Note(kind, null);
        Assert.Equal(icon, note.Icon);
        Assert.Null(note.Mark);
    }

    [Fact]
    public void A_report_icon_is_marked_for_colouring()
    {
        Assert.Contains("class=\"icon ri\"", Ui.Icon("i-report-road").ToString()!);
        Assert.Contains("class=\"icon\"", Ui.Icon("i-bell").ToString()!);
    }
}
