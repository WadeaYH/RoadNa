using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Work;

/// <summary><see cref="Life"/> has an icon and the red colour, <see cref="Real"/> the amber one. <see cref="Tick"/> is something the resident said, in a normal colour.</summary>
public enum CareKind { Life, Real, Tick }

public sealed record CareLine(CareKind Kind, string Text);

/// <summary>What the crew is told about a job besides its title: the sentence RoadNa AI wrote, and the care words from the list below.</summary>
/// <param name="Shows">What is there. Null: the AI is off, was not sure, or had no usable photo.</param>
/// <param name="Danger">The danger the AI saw in the photos. Null: none, or a small one. The page never says that a place is safe.</param>
/// <param name="Ticks">What the resident ticked, also in reports that were joined into this one. The most important one first.</param>
public sealed record JobAbout(string? Shows, CareLine? Danger, IReadOnlyList<CareLine> Ticks)
{
    /// <summary>The one line for a list: the danger, or else one tick. "Hard to see in the dark" only while it is dark.</summary>
    public CareLine? OnList(DateTime now) => Danger ?? Ticks.FirstOrDefault(t => t.Text != CareWords.Night || CareWords.IsDark(now));
}

/// <summary>
/// The care words, all of them. The owner chose every line (2026-12-29). They are picked by the kind of problem and the danger that was saved, never written by a model.
/// </summary>
public static class CareWords
{
    public const string Follow = "Follow the safety rules of your department first.";
    public const string Night = "Hard to see in the dark.";
    private const int EveningFrom = 17, MorningFrom = 7;

    private static readonly (string Kind, string Real, string Life)[] Kinds =
    [
        ("Roads & Potholes", "There may be a hole. Cars may swerve here.", "Danger to life. The road may break. Stay back from the edge."),
        ("Lights & Signals", "Electric parts. Wires may be live.", "Danger to life. Treat every wire as live. Do not touch."),
        ("Rubbish & Debris", "Sharp or heavy things may lie here.", "Danger to life. There may be fire or dangerous waste. Stay back."),
        ("Parks & Trees", "A branch may fall.", "Danger to life. The tree may fall or touch a wire. Stay back."),
        ("Water & Drains", "There may be deep water. It can hide a hole.", "Danger to life. A manhole may be open. Do not go down. Keep people away."),
        ("Sidewalks & Signs", "There may be broken parts. Someone may trip.", "Danger to life. Something may fall. Do not stand under it."),
    ];
    private static readonly (string Kind, string Real, string Life) Other = ("", "Something here can hurt you.", "Danger to life. Stay back.");

    /// <summary>In the order of the list: only the first one that fits shows there.</summary>
    private static readonly (string Flag, string Text)[] Ticked =
    [
        (Statuses.ReportFlagFlag.Traffic, "The road may be blocked. Watch for cars."),
        (Statuses.ReportFlagFlag.School, "A school is near. Watch for children."),
        (Statuses.ReportFlagFlag.Pedestrians, "People may walk close by."),
        (Statuses.ReportFlagFlag.Night, Night),
    ];

    /// <param name="kind">The name of the kind of problem, the same in the report and in what the AI saw; otherwise null.</param>
    public static CareLine? ForDanger(string? danger, string? kind)
    {
        var words = Kinds.FirstOrDefault(k => k.Kind == kind) is { Kind: not null } known ? known : Other;
        return danger switch { "life" => new(CareKind.Life, words.Life), "real" => new(CareKind.Real, words.Real), _ => null };
    }

    public static IReadOnlyList<CareLine> ForTicks(IEnumerable<string> flags)
    {
        var set = flags.ToHashSet();
        return Ticked.Where(t => set.Contains(t.Flag)).Select(t => new CareLine(CareKind.Tick, t.Text)).ToList();
    }

    public static bool IsDark(DateTime nowUtc) => AmmanTime.ToLocal(nowUtc).Hour is >= EveningFrom or < MorningFrom;
}
