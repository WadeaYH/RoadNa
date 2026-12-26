using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>The form "Lend or give something" as the page sends it (js/resident/thing.js).</summary>
public sealed record ThingInput(string? Name, string? Type, int? Quantity, bool Give = false, DateOnly? BackBy = null, string? Condition = null, string? Delivery = null,
    bool WithDriver = false, string? Note = null);

/// <summary>One picture of the form, in its order: one that is saved already (<see cref="Id"/>), or the address of a new one.</summary>
public sealed record ThingPicture(int? Id, string? NewUrl);

/// <summary>
/// The rules of a thing to lend or give. Fields that do not fit the type are left out, whatever the page sent: building materials are always given,
/// a space is always lent and has no number, no condition and no way to get there, and only a lent vehicle can come with a driver.
/// </summary>
public static class Things
{
    public const int MaxPictures = 3;
    public const int MaxQuantity = 10_000;
    /// <summary>Three pictures of up to 10 MB, with room for the words.</summary>
    public const int MaxUpload = 33_000_000;

    /// <summary>Checks the form and gives the facts to save, without the pictures. The name is saved with the offer.</summary>
    public static Result<VolunteerThing> Make(ThingInput input, IReadOnlyCollection<FreeTime> times, DateOnly today)
    {
        if (Name(input.Name).Length is < 2 or > 80) return Fail("Say what it is, in 2 to 80 characters.");
        if (!Statuses.ThingType.All.Contains(input.Type)) return Fail("Choose the kind of thing.");
        var type = input.Type!;
        var space = type == Statuses.ThingType.Space;
        var give = type == Statuses.ThingType.Materials || (input.Give && !space);
        var driver = type == Statuses.ThingType.Vehicle && !give ? input.WithDriver : (bool?)null;

        if (!space && input.Quantity is not (>= 1 and <= MaxQuantity)) return Fail($"Say how many, from 1 to {MaxQuantity:N0}.");
        if (!give)
        {
            if (input.BackBy is not DateOnly back) return Fail("Say until when the city can keep it.");
            if (back <= today) return Fail("The day you need it back must be after today.");
            if (back > today.AddDays(FreeTimes.MaxDaysAhead)) return Fail("The day you need it back must be in the next 12 months.");
            var days = Enumerable.Range(0, back.DayNumber - today.DayNumber + 1).Select(today.AddDays);
            if (times.Count > 0 && !days.Any(day => times.Any(t => FreeTimes.Covers(t, day)))) return Fail("You need it back before the city can use it. Change one of the two.");
        }
        if (!space && !Statuses.ThingCondition.All.Contains(input.Condition)) return Fail("Choose the condition: new, good or used.");
        if (!space && driver != true && !Statuses.ThingDelivery.All.Contains(input.Delivery)) return Fail("Choose how it gets there.");
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        if (note?.Length > 300) return Fail("The note can have up to 300 characters.");

        return Result<VolunteerThing>.Ok(new VolunteerThing
        {
            Type = type, Quantity = space ? 1 : input.Quantity!.Value, Give = give, BackBy = give ? null : input.BackBy,
            Condition = space ? null : input.Condition, Delivery = space || driver == true ? null : input.Delivery, WithDriver = driver, Note = note,
        });
        static Result<VolunteerThing> Fail(string error) => Result<VolunteerThing>.Fail(error);
    }

    /// <summary>The name with single spaces.</summary>
    public static string Name(string? name) => string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Is a lent thing with the city now?</summary>
    public static bool OnLoan(VolunteerOffer offer) => offer is { ReceivedAt: not null, Thing: { Give: false, ReturnedAt: null } };
}
