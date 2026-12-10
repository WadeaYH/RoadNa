namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A resident read, agreed to and signed one policy version with the pen (or typed their name). Only the newest version counts.
/// Mirrors the <c>volunteer_signature</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerSignature
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int PolicyId { get; set; }
    public byte[]? SignaturePng { get; set; }
    public string? TypedName { get; set; }
    public DateTime SignedAt { get; set; } = DateTime.UtcNow;

    public AppUser User { get; set; } = null!;
    public VolunteerPolicy Policy { get; set; } = null!;
}
