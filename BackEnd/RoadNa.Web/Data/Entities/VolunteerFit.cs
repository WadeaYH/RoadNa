namespace RoadNa.Web.Data.Entities;

/// <summary>
/// What the AI on our own machine says about one ad and one skill or thing: does it help with that work? It belongs to words, never to a person:
/// two gardeners share one answer, and a changed skill is a new question. Deleted when the ad is over.
/// Mirrors the <c>volunteer_fit</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerFit
{
    public int AdId { get; set; }
    /// <summary>One of: person, thing (see Infrastructure/Statuses.Values.cs).</summary>
    public string Kind { get; set; } = "";
    /// <summary>The words that were judged, as Services/Volunteers/FitWords.cs makes them. Empty: a person who said nothing about skills.</summary>
    public string Words { get; set; } = "";
    /// <summary>One of: helps, anyone, no.</summary>
    public string Answer { get; set; } = "";
    public string Model { get; set; } = "";
    public DateTime JudgedAt { get; set; }

    public VolunteerAd Ad { get; set; } = null!;
}
