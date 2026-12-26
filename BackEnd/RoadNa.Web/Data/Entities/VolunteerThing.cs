namespace RoadNa.Web.Data.Entities;

/// <summary>
/// The facts of one thing a resident lends or gives. Its name is <see cref="VolunteerOffer.What"/>, its times are those of the offer.
/// Mirrors the <c>volunteer_thing</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerThing
{
    public int OfferId { get; set; }
    /// <summary>One of: vehicle, tools, materials, equipment, space, other (see Infrastructure/Statuses.Values.cs).</summary>
    public string Type { get; set; } = "";
    public int Quantity { get; set; } = 1;
    /// <summary>How <see cref="Quantity"/> is counted, from Statuses.ThingUnit. The AI check gives it, so it is null until the thing is approved, and always for a space.</summary>
    public string? Unit { get; set; }
    /// <summary>True: the city keeps it. False: it is lent, and <see cref="BackBy"/> says until when.</summary>
    public bool Give { get; set; }
    public DateOnly? BackBy { get; set; }
    /// <summary>One of: new, good, used. Null for a space.</summary>
    public string? Condition { get; set; }
    /// <summary>One of: bring, collect. Null for a space and for a vehicle that comes with its driver.</summary>
    public string? Delivery { get; set; }
    /// <summary>Only for a vehicle that is lent.</summary>
    public bool? WithDriver { get; set; }
    public string? Note { get; set; }
    /// <summary>When the manager recorded that a lent thing went back to its owner.</summary>
    public DateTime? ReturnedAt { get; set; }

    public VolunteerOffer Offer { get; set; } = null!;
    public List<VolunteerThingPhoto> Photos { get; set; } = [];
    public List<VolunteerThingCheck> Checks { get; set; } = [];
}

/// <summary>One of the 1 to 3 pictures of a thing. Mirrors <c>volunteer_thing_photo</c>.</summary>
public class VolunteerThingPhoto
{
    public int Id { get; set; }
    public int OfferId { get; set; }
    public string PhotoUrl { get; set; } = "";
    public byte SortOrder { get; set; }

    public VolunteerThing Thing { get; set; } = null!;
}
