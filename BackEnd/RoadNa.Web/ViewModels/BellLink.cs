namespace RoadNa.Web.ViewModels;

/// <summary>The bell of a page: its address, its look, and how many messages are not read. js/live.js keeps the number right while the page is open.</summary>
public sealed record BellLink(string Href, string Look, int Count, bool Here = false, bool Resident = false)
{
    public string Words => Count == 0 ? "Notifications" : $"{Count} unread notification{(Count == 1 ? "" : "s")}";
}
