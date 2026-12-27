namespace RoadNa.Web.Services.Live;

/// <summary>The open live connections: whose each one is, and how to close it. Kept in memory, one list for the whole site.</summary>
public sealed class LiveConnections
{
    /// <summary>Far more than anybody's open tabs. A page over it still works, with the check every 20 seconds.</summary>
    public const int MostForOnePerson = 40;

    private sealed record Line(string Stamp, Action Close);
    private readonly Dictionary<int, Dictionary<string, Line>> people = [];
    private readonly Lock gate = new();

    /// <param name="stamp">The security stamp in the sign-in cookie: it changes when an account is turned off or its password changes.</param>
    public bool Add(int userId, string connectionId, string stamp, Action close)
    {
        lock (gate)
        {
            if (!people.TryGetValue(userId, out var lines)) people[userId] = lines = [];
            if (lines.Count >= MostForOnePerson) return false;
            lines[connectionId] = new Line(stamp, close);
            return true;
        }
    }

    public void Remove(int userId, string connectionId)
    {
        lock (gate)
            if (people.TryGetValue(userId, out var lines) && lines.Remove(connectionId) && lines.Count == 0) people.Remove(userId);
    }

    public bool IsHere(int userId) { lock (gate) return people.ContainsKey(userId); }
    public List<int> People() { lock (gate) return [.. people.Keys]; }

    /// <summary>Closes this person's connections: all of them, or only those that do not carry <paramref name="exceptStamp"/>.</summary>
    public void Close(int userId, string? exceptStamp = null)
    {
        List<Action> closing;
        lock (gate) closing = people.TryGetValue(userId, out var lines) ? lines.Values.Where(l => exceptStamp is null || l.Stamp != exceptStamp).Select(l => l.Close).ToList() : [];
        closing.ForEach(close => close());   // outside the lock: closing also removes the connection from this list
    }
}
