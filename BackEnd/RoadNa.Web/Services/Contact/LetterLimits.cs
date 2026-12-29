namespace RoadNa.Web.Services.Contact;

/// <summary>
/// How many letters may be sent: a few an hour for one visitor, and a number a day for the whole site, because the codes of sign up
/// use the same mailbox and it has a limit of its own. Counted in memory only, so a restart starts again. Only a letter that was really sent counts.
/// </summary>
public sealed class LetterLimits(TimeProvider clock)
{
    public const int AnHour = 5, ADay = 100;
    public const string VisitorFull = "You sent several letters already. Please wait an hour, then write again.";
    public const string SiteFull = "We cannot take more letters today. Your text is still here, so please copy it and try again tomorrow.";
    private readonly Lock door = new();
    private readonly List<(string Visitor, DateTimeOffset At)> letters = [];

    /// <summary>Takes a place for one letter. Null when there is one, otherwise the words for the visitor.</summary>
    public string? Take(string visitor)
    {
        lock (door)
        {
            var now = clock.GetUtcNow();
            letters.RemoveAll(l => l.At <= now.AddDays(-1));
            if (letters.Count(l => l.Visitor == visitor && l.At > now.AddHours(-1)) >= AnHour) return VisitorFull;
            if (letters.Count >= ADay) return SiteFull;
            letters.Add((visitor, now));
            return null;
        }
    }

    /// <summary>The letter could not be sent, so it does not count.</summary>
    public void GiveBack(string visitor)
    {
        lock (door)
        {
            var last = letters.FindLastIndex(l => l.Visitor == visitor);
            if (last >= 0) letters.RemoveAt(last);
        }
    }
}
