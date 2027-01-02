using System.Text.RegularExpressions;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>
/// The words the AI gets about a skill or a thing. A phone number, an email, a link and the person's own name are taken out before they are saved or sent,
/// and small and big letters are the same, so two people with the same skill share one answer.
/// </summary>
public static partial class FitWords
{
    /// <summary>How many the AI service takes in one question.</summary>
    public const int PerQuestion = 8;
    /// <summary>
    /// The end of every answer's model name: the rules it was made with (RULES in AIService/app/services/fit_judge.py). An answer without it is from older, softer rules,
    /// saved before or sent by an AI service that was not started again. It never counts.
    /// </summary>
    public const string Rules = " r2";

    public static string OfPerson(string? skills, string name) => Clean(skills, name).ToLowerInvariant();

    /// <summary>"shovels (tools)". The note stays out: it can say where somebody lives.</summary>
    public static string OfThing(string what, string? type, string name) => (Clean(what, name) + (type is null ? "" : $" ({type})")).ToLowerInvariant();

    /// <summary>The kind and the words of an offer: a thing, or work somebody can do.</summary>
    public static (string Kind, string Words) Of(VolunteerOffer offer) => offer.Kind == Statuses.VolunteerOfferKind.Work
        ? (Statuses.VolunteerFitKind.Person, OfPerson(offer.What, offer.User.FullName))
        : (Statuses.VolunteerFitKind.Thing, OfThing(offer.What, offer.Thing?.Type, offer.User.FullName));

    public static string Clean(string? text, string name = "")
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        text = Number().Replace(Address().Replace(text, " "), " ");
        // The first name, and what follows of the full name. A family name alone stays, because many are also a trade.
        var parts = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts is [{ Length: >= 3 } first, ..])
        {
            var rest = string.Concat(parts.Skip(1).Select(p => $@"(?:\s+{Regex.Escape(p)}(?!\w))?"));
            text = Regex.Replace(text, $@"(?<!\w){Regex.Escape(first)}(?!\w){rest}", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>The answers by label, or null when the reply cannot be used. "Anyone" and "check" are only for what a person can do, and only when the ad asks for work.</summary>
    public static Dictionary<string, string>? Read(AiFitReply? reply, AiFitRequest asked)
    {
        if (reply?.Fits is not { } fits || reply.Model?.EndsWith(Rules, StringComparison.Ordinal) != true) return null;
        foreach (var item in asked.Items)
        {
            if (!fits.TryGetValue(item.Key, out var answer) || !Statuses.VolunteerFit.All.Contains(answer)) return null;
            if (answer is Statuses.VolunteerFit.Anyone or Statuses.VolunteerFit.Check && (item.Type == Statuses.VolunteerFitKind.Thing || asked.Kind == Statuses.VolunteerAdKind.Resources)) return null;
        }
        return asked.Items.ToDictionary(i => i.Key, i => fits[i.Key]);
    }

    /// <summary>For as long as the AI has not answered: do the ad and the words share a word of four letters or more?</summary>
    public static bool Share(string ad, string words)
    {
        var known = Parts(ad);
        return Parts(words).Any(known.Contains);
    }

    // "Ladders" and "ladder" are the same word here; short words like "for" and "the" say nothing.
    private static HashSet<string> Parts(string text) =>
        Word().Matches(text.ToLowerInvariant()).Select(m => m.Value.Length > 4 && m.Value.EndsWith('s') ? m.Value[..^1] : m.Value).Where(w => w.Length >= 4 && !Empty.Contains(w)).ToHashSet();

    private static readonly HashSet<string> Empty = ["with", "from", "that", "this", "have", "help", "work", "city", "need", "tool", "material", "equipment", "vehicle", "other", "space", "volunteer", "people", "some", "small", "each"];

    [GeneratedRegex(@"\+?\d(?:[\s\-./()]*\d){6,}")] private static partial Regex Number();
    [GeneratedRegex(@"\S+@\S+|https?://\S+|www\.\S+", RegexOptions.IgnoreCase)] private static partial Regex Address();
    [GeneratedRegex(@"\p{L}+")] private static partial Regex Word();
}
