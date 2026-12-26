using System.Diagnostics;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace RoadNa.Tests;

/// <summary>Counts the commands EF really sends that name a table or column, for a test that says "one query" or "no query".</summary>
public sealed class CountCommands : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
{
    private readonly string word;
    private readonly List<IDisposable> links = [];
    public int Count { get; private set; }

    public CountCommands(string word)
    {
        this.word = word;
        links.Add(DiagnosticListener.AllListeners.Subscribe(this));
    }

    public void OnNext(DiagnosticListener listener) { if (listener.Name == "Microsoft.EntityFrameworkCore") links.Add(listener.Subscribe(this)); }
    public void OnNext(KeyValuePair<string, object?> e) { if (e.Value is CommandExecutedEventData done && done.Command.CommandText.Contains(word)) Count++; }
    public void OnCompleted() { }
    public void OnError(Exception error) { }
    public void Dispose() => links.ForEach(l => l.Dispose());
}
