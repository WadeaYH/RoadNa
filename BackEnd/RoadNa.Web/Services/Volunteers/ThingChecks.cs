using System.Globalization;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>What is wrong, why, and how to fix it. <see cref="Field"/> is the field of the form: photo, name, type, quantity or condition.</summary>
public sealed record ThingProblemCard(string Field, string Why, string How);
public sealed record UnitChoice(string Value, string Words);

/// <summary>
/// The newest check of a thing as its owner sees it. State: checking, waiting (the AI is off or slow), approved, fix, question, refused or stopped.
/// <see cref="Private"/>: a face, a car plate or a paper is in the picture, so only another picture helps.
/// </summary>
public sealed record ThingCheckCard(int OfferId, string State, string Name, string? Amount, IReadOnlyList<ThingProblemCard> Problems, IReadOnlyList<UnitChoice> Units, bool Private);

/// <summary>An answer of the AI that passed every rule here.</summary>
public sealed record ThingAnswer(string Result, IReadOnlyList<string> Problems, string? Unit, string? OtherUnit, string? Shows, string Model);

/// <summary>
/// The rules and the words of the AI check. The AI service gives only kinds of problems; every sentence a person reads is written here.
/// The answer is checked once more: a unit or a problem that is not in our lists, or a yes that comes with a problem, is no answer at all.
/// </summary>
public static class ThingChecks
{
    public const int PerHour = 10;
    /// <summary>After this long the page says that it waits, instead of showing that it is being checked now.</summary>
    public static readonly TimeSpan Slow = TimeSpan.FromSeconds(60);

    private static readonly string[] PrivateKinds = [Statuses.ThingProblem.Face, Statuses.ThingProblem.Plate, Statuses.ThingProblem.Paper];
    public static bool IsPrivate(VolunteerThingCheck check) => check.Problems.Any(p => PrivateKinds.Contains(p.Kind));

    /// <summary>Null when the answer cannot be used: the thing keeps waiting and is asked again later.</summary>
    public static ThingAnswer? Read(AiThingReply? reply, bool space)
    {
        if (reply is not { Problems: { } problems } || problems.Any(p => !Statuses.ThingProblem.All.Contains(p))) return null;
        var (unit, other) = (reply.Unit, reply.OtherUnit);
        if ((unit is not null && !Statuses.ThingUnit.All.Contains(unit)) || (other is not null && !Statuses.ThingUnit.All.Contains(other))) return null;
        var good = reply.Result switch
        {
            Statuses.ThingCheckResult.Approved => problems.Count == 0 && (unit is null) == space,
            Statuses.ThingCheckResult.Question => problems.Count == 0 && !space && unit is not null && other is not null && unit != other,
            Statuses.ThingCheckResult.Fix or Statuses.ThingCheckResult.Refused => problems.Count > 0,
            _ => false,
        };
        return good ? new ThingAnswer(reply.Result!, problems.Distinct().ToList(), unit, reply.Result == Statuses.ThingCheckResult.Question ? other : null, Cut(reply.Shows, 300), Cut(reply.Model, 60) ?? "") : null;
    }

    public static ThingCheckCard Card(VolunteerThingCheck check, string name, VolunteerThing thing, DateTime now)
    {
        var state = check.Result ?? (check.Tries > 0 || now - check.AskedAt > Slow ? "waiting" : "checking");
        var units = state == Statuses.ThingCheckResult.Question ? new[] { check.Unit!, check.OtherUnit! }.Select(u => new UnitChoice(u, ThingUnits.Name(u, thing.Quantity))).ToList() : [];
        return new ThingCheckCard(check.OfferId, state, name, state == Statuses.ThingCheckResult.Approved && check.Unit is not null ? ThingUnits.Words(thing.Quantity, check.Unit) : null,
            InOrder(check).Select(kind => Words(kind, name)).ToList(), units, IsPrivate(check));
    }

    public static IEnumerable<string> InOrder(VolunteerThingCheck check) => check.Problems.Select(p => p.Kind).OrderBy(kind => Array.IndexOf(Statuses.ThingProblem.All, kind));

    /// <summary>The question about the unit: "Do you mean 5 bags or 5 cubic metres?"</summary>
    public static string Question(int quantity, string unit, string other) => $"Do you mean {ThingUnits.Words(quantity, unit)} or {ThingUnits.Words(quantity, other)}?";

    public static ThingProblemCard Words(string kind, string name) => kind switch
    {
        Statuses.ThingProblem.PictureOther => new("photo", $"We do not see \u201c{name}\u201d in the picture.", "Take a picture of the thing itself, or change the name."),
        Statuses.ThingProblem.PictureUnclear => new("photo", "We cannot see it clearly in the picture.", "Take the picture again in good light, with the whole thing in it."),
        Statuses.ThingProblem.Face => new("photo", "The picture shows a person's face.", "Take it again without people."),
        Statuses.ThingProblem.Plate => new("photo", "A car plate can be read in the picture.", "Cover the plate, or take it from another side."),
        Statuses.ThingProblem.Paper => new("photo", "A paper or a screen with personal details can be read in the picture.", "Take it again without it."),
        Statuses.ThingProblem.Kind => new("type", "The kind you chose does not fit the picture and the name.", "Choose another kind."),
        Statuses.ThingProblem.Number => new("quantity", "This number looks too high for one person.", "Check how many you have."),
        Statuses.ThingProblem.Condition => new("condition", "In the picture it looks worse than you wrote.", "Choose another condition, or take a newer picture."),
        Statuses.ThingProblem.Weapon => new("name", "The city cannot take weapons, explosives or fireworks.", ""),
        Statuses.ThingProblem.Medicine => new("name", "The city cannot take medicine.", ""),
        Statuses.ThingProblem.Fuel => new("name", "The city cannot take fuel or gas.", ""),
        Statuses.ThingProblem.Chemical => new("name", "The city cannot take dangerous chemicals.", ""),
        Statuses.ThingProblem.Sale => new("name", "Volunteer help is always free, so things for sale cannot be offered here.", ""),
        _ => new("name", "It looks broken in a way that can hurt people.", ""),
    };

    private static string? Cut(string? text, int length) => string.IsNullOrWhiteSpace(text) ? null : text.Trim() is var t && t.Length > length ? t[..length] : t;
}

/// <summary>The fixed list of units and their English words. The AI service has the same list (app/services/thing_checker.py).</summary>
public static class ThingUnits
{
    public static string Name(string unit, int quantity = 2) => (unit, quantity == 1) switch
    {
        (Statuses.ThingUnit.Kg, _) => "kg",
        (Statuses.ThingUnit.Box, false) => "boxes",
        (_, true) => unit.Replace('_', ' '),
        _ => unit.Replace('_', ' ') + "s",
    };

    /// <summary>"30 pieces". Only the number for a thing from before the check existed.</summary>
    public static string Words(int quantity, string? unit) => quantity.ToString("N0", CultureInfo.InvariantCulture) + (unit is null ? "" : " " + Name(unit, quantity));
}
