namespace RoadNa.Web.Data.Entities;

/// <summary>
/// One message about a job, between its crew, their supervisor and the reviewer. It has words, a photo, or both.
/// Residents and the manager never read it. Mirrors the <c>job_message</c> table in DataBase/database-data.js.
/// </summary>
public class JobMessage
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public int AuthorId { get; set; }
    /// <summary>Empty only when there is a photo, or was one.</summary>
    public string Body { get; set; } = "";
    public string? PhotoUrl { get; set; }
    /// <summary>When the sender took the photo out again. The message itself stays.</summary>
    public DateTime? PhotoRemovedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public WorkOrder WorkOrder { get; set; } = null!;
    public AppUser Author { get; set; } = null!;
}

/// <summary>The newest message of a job one person has seen. Mirrors the <c>job_message_read</c> table.</summary>
public class JobMessageRead
{
    public int WorkOrderId { get; set; }
    public int UserId { get; set; }
    public int LastMessageId { get; set; }

    public WorkOrder WorkOrder { get; set; } = null!;
    public AppUser User { get; set; } = null!;
    public JobMessage LastMessage { get; set; } = null!;
}
