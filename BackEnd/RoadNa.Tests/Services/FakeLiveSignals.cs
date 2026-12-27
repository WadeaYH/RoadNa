using RoadNa.Web.Services.Live;

namespace RoadNa.Tests.Services;

/// <summary>Remembers what the site would say to open pages.</summary>
public sealed class FakeLiveSignals : ILiveSignals
{
    public List<int> Bells { get; } = [];
    public List<(int OrderId, int[] Readers)> Jobs { get; } = [];
    public List<int> Out { get; } = [];
    /// <summary>Runs at the moment a bell is told, to see what is saved by then.</summary>
    public Action? OnBell { get; set; }

    public void Bell(IEnumerable<int> userIds) { Bells.AddRange(userIds); OnBell?.Invoke(); }
    public void Job(int orderId, IEnumerable<int> readerIds) => Jobs.Add((orderId, readerIds.Order().ToArray()));
    public void SignedOut(int userId) => Out.Add(userId);
    public void Clear() { Bells.Clear(); Jobs.Clear(); }
}
