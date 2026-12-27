using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace RoadNa.Tests.Services;

/// <summary>A view that a second controller shows by its full address ("/" shows the landing page) finds only parts that stand in Views/Shared.</summary>
public class PublicPartsTests
{
    [Fact]
    public void Every_part_of_a_page_with_two_doors_stands_in_the_shared_folder()
    {
        var web = Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "RoadNa.Web");
        var borrowed = Directory.EnumerateFiles(Path.Combine(web, "Controllers"), "*.cs").Concat(Directory.EnumerateFiles(Path.Combine(web, "Areas"), "*Controller.cs", SearchOption.AllDirectories))
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), "View\\(\"~/(Views/[^\"]+)\"").Select(m => m.Groups[1].Value)).Distinct().ToList();
        Assert.Contains("Views/Public/Landing.cshtml", borrowed);

        foreach (var view in borrowed)
            foreach (var part in Regex.Matches(File.ReadAllText(Path.Combine(web, view)), "PartialAsync\\(\"([^\"~]+)\"").Select(m => m.Groups[1].Value))
                Assert.True(File.Exists(Path.Combine(web, "Views", "Shared", $"{part}.cshtml")), $"{view} uses {part}, which is not in Views/Shared.");
    }

    private static string Here([CallerFilePath] string path = "") => path;
}
