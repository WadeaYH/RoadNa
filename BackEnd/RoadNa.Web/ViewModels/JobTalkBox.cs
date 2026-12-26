using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.ViewModels;

/// <summary>The messages of a job as the staff's page and the crew's page draw them. <see cref="Base"/> is the page's own address for sending and reading.</summary>
public sealed record JobTalkBox(JobTalk Talk, DateTime Now, string Base)
{
    /// <summary>Ready answers: a press puts the words in the box.</summary>
    public string[] Ready => Talk.IsCrew
        ? ["We are on it", "We need more time", "We need material", "The street is closed"]
        : ["Send me a photo", "How much longer?", "Thank you"];

    public string Placeholder => Talk.IsCrew ? "Write a message" : "Write to the crew";

    /// <summary>"12:40 pm" for today, "24 Dec, 2:00 pm" for before.</summary>
    public string When(DateTime at)
    {
        var text = AmmanTime.Label(at, Now).Replace("today, ", "");
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>"Read by Omar", "Read by Omar and Khaled", "Read by 4 people".</summary>
    public static string ReadWords(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "Not read yet",
        <= 2 => $"Read by {string.Join(" and ", names)}",
        _ => $"Read by {names.Count} people",
    };
}
