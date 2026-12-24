using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Infrastructure.Options;

namespace RoadNa.Web.Data.Seed;

/// <summary>
/// A handful of Irbid reports in every stage, so the staff and crew screens have something to show when you sign in
/// with the test accounts. Runs only when SEED_TEST_USERS=true, only on an empty report table, and uses the sample
/// drawings in /images/samples as photos. Not used in production.
/// </summary>
public sealed class TestReportSeeder(IOptions<SeedOptions> options) : ISeeder
{
    public async Task SeedAsync(ApplicationDbContext db)
    {
        if (!options.Value.TestUsers) return;
        if (await db.Reports.AnyAsync()) { await AddMissingClosedEventsAsync(db); return; }

        var irbid = await db.Municipalities.FirstOrDefaultAsync(m => m.Code == "IR");
        var team = await db.Teams.Open().FirstOrDefaultAsync();
        var resident = await db.Users.FirstOrDefaultAsync(u => u.Email == "resident@roadna.test");
        var reviewer = await db.Users.FirstOrDefaultAsync(u => u.Email == "reviewer@roadna.test");
        var member = await db.Users.FirstOrDefaultAsync(u => u.Email == "member@roadna.test");
        var leader = await db.Users.FirstOrDefaultAsync(u => u.Email == "leader@roadna.test");
        var supervisor = await db.Users.FirstOrDefaultAsync(u => u.Email == "supervisor@roadna.test");
        var roadsCategory = await db.Categories.FirstOrDefaultAsync(c => c.Name == "Roads & Potholes");
        if (irbid is null || team is null || resident is null || reviewer is null || member is null || leader is null || supervisor is null || roadsCategory is null) return;

        var areas = await db.Areas.Where(a => a.MunicipalityId == irbid.Id).ToDictionaryAsync(a => a.Name);
        var now = DateTime.UtcNow;
        var number = 0;

        Report NewReport(string title, string description, string area, string priority, string stage, int minutesAgo, string photo, params string[] flags)
        {
            var spot = areas[area];
            var report = new Report
            {
                Reference = $"RN-{now.Year}-{++number:0000}", MunicipalityId = irbid.Id, ReporterId = resident.Id, CategoryId = roadsCategory.Id, AreaId = spot.Id,
                Title = title, Description = description, Address = area, Lat = spot.CenterLat + number * 0.0004m, Lng = spot.CenterLng,
                Priority = priority, Stage = stage, Source = Statuses.ReportSource.Resident, AiPriority = priority, AiSummary = title,
                CreatedAt = now.AddMinutes(-minutesAgo),
            };
            db.Reports.Add(report);
            db.ReportPhotos.Add(new ReportPhoto { Report = report, Url = photo, CreatedAt = report.CreatedAt });
            foreach (var flag in flags) db.ReportFlags.Add(new ReportFlag { Report = report, Flag = flag });
            db.ReportEvents.Add(new ReportEvent { Report = report, EventType = Statuses.ReportEventEventType.Received, CreatedAt = report.CreatedAt });
            return report;
        }

        WorkOrder NewOrder(Report report, string status, int position, int hoursDue)
        {
            var order = new WorkOrder
            {
                Code = $"WO-{now.Year}-{number:0000}", Report = report, TeamId = team.Id, AssignedById = reviewer.Id, Status = status,
                QueuePosition = (short)position, DueAt = now.AddHours(hoursDue), CreatedAt = report.CreatedAt.AddMinutes(20),
            };
            db.WorkOrders.Add(order);
            db.WorkOrderEvents.Add(new WorkOrderEvent { WorkOrder = order, ActorId = reviewer.Id, Step = Statuses.WorkOrderEventStep.Assigned, CreatedAt = order.CreatedAt });
            report.Stage = status == Statuses.WorkOrderStatus.Approved ? Statuses.ReportStage.Closed
                : status == Statuses.WorkOrderStatus.Assigned ? Statuses.ReportStage.Assigned
                : status == Statuses.WorkOrderStatus.Checking ? Statuses.ReportStage.Checking : Statuses.ReportStage.InProgress;
            return order;
        }

        void Evidence(WorkOrder order, int minutesAgo, bool afterToo)
        {
            db.WorkPhotos.Add(new WorkPhoto { WorkOrder = order, TakenById = member.Id, Kind = Statuses.WorkPhotoKind.Before, Url = "/images/samples/road-crack.svg", TakenAt = now.AddMinutes(-minutesAgo - 60) });
            if (afterToo) db.WorkPhotos.Add(new WorkPhoto { WorkOrder = order, TakenById = member.Id, Kind = Statuses.WorkPhotoKind.After, Url = "/images/samples/road-sealed.svg", TakenAt = now.AddMinutes(-minutesAgo) });
            db.WorkNotes.Add(new WorkNote { WorkOrder = order, AuthorId = member.Id, Body = "About 2 m of edge was loose. Cones placed.", CreatedAt = now.AddMinutes(-minutesAgo - 50) });
        }

        // To review: one emergency, one near a school, one ordinary (and the ordinary one is a duplicate of the school one).
        NewReport("Traffic signal stuck on red at Al-Hashemi St", "The signal shows red in all directions and traffic is backing up.", "Downtown", Statuses.ReportPriority.Critical, Statuses.ReportStage.Review, 9, "/images/samples/road-crack.svg", Statuses.ReportFlagFlag.Traffic);
        NewReport("Pothole near the school gate in Bayt Ras", "A wide pothole where parents drop children. Cars brake sharply to avoid it.", "Bayt Ras", Statuses.ReportPriority.High, Statuses.ReportStage.Review, 40, "/images/samples/road-pothole.svg", Statuses.ReportFlagFlag.School);
        NewReport("Cracked road edge outside the clinic", "The asphalt edge is breaking away at the clinic entrance.", "Al-Nuzha", Statuses.ReportPriority.Medium, Statuses.ReportStage.Review, 75, "/images/samples/road-crack.svg");
        // Waiting for a team.
        NewReport("Sunken patch on University St", "A patch of the road has sunk about five centimetres.", "Al-Nuzha", Statuses.ReportPriority.Medium, Statuses.ReportStage.Waiting, 300, "/images/samples/road-pothole.svg");

        // The crew's jobs, one in each state the screens show.
        var assigned = NewOrder(NewReport("Deep pothole in the right lane", "Cars swerve around it and one hit the curb.", "Al-Nuzha", Statuses.ReportPriority.High, Statuses.ReportStage.Assigned, 120, "/images/samples/road-pothole.svg"), Statuses.WorkOrderStatus.Assigned, 1, 8);
        var checking = NewOrder(NewReport("Broken road edge by the bus stop", "The asphalt edge is breaking away next to the bus stop.", "Downtown", Statuses.ReportPriority.Medium, Statuses.ReportStage.Checking, 600, "/images/samples/road-crack.svg"), Statuses.WorkOrderStatus.Checking, 2, 30);
        Evidence(checking, 30, afterToo: true);
        var sentBack = NewOrder(NewReport("Crumbling kerb on Al-Hashemi St", "Pieces of the kerb are loose on the pavement.", "Downtown", Statuses.ReportPriority.High, Statuses.ReportStage.InProgress, 900, "/images/samples/road-crack.svg"), Statuses.WorkOrderStatus.SentBack, 3, 20);
        Evidence(sentBack, 200, afterToo: true);
        db.WorkChecks.Add(new WorkCheck { WorkOrder = sentBack, SupervisorId = supervisor.Id, Decision = Statuses.WorkCheckDecision.SentBack, Reason = "The after photo still shows broken edges around the patch.", AiReassessment = "Rework needed: edges still broken. Remaining risk is medium, so the suggested priority is High.", CheckedAt = now.AddMinutes(-90) });
        var approved = NewOrder(NewReport("Pothole on the ring road", "A pothole on the ring road slip lane.", "Irbid Camp", Statuses.ReportPriority.Medium, Statuses.ReportStage.Closed, 2000, "/images/samples/road-pothole.svg"), Statuses.WorkOrderStatus.Approved, 4, -10);
        Evidence(approved, 1500, afterToo: true);
        db.WorkChecks.Add(new WorkCheck { WorkOrder = approved, SupervisorId = supervisor.Id, Decision = Statuses.WorkCheckDecision.Approved, CheckedAt = now.AddMinutes(-1400) });
        // Approving closes the report, and the report's history says when (the screens read "fixed on" from this event).
        db.ReportEvents.Add(new ReportEvent { Report = approved.Report, EventType = Statuses.ReportEventEventType.Closed, CreatedAt = now.AddMinutes(-1400) });

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Test data seeded before 2026-12-16 closed a report without the "closed" history event, so the public pages
    /// could not tell when it was fixed. Adds the event at the time the supervisor approved the work. Safe to run every start.
    /// </summary>
    private static async Task AddMissingClosedEventsAsync(ApplicationDbContext db)
    {
        var missing = await db.Reports.IgnoreQueryFilters()
            .Where(r => r.Stage == Statuses.ReportStage.Closed && !db.ReportEvents.Any(e => e.ReportId == r.Id && e.EventType == Statuses.ReportEventEventType.Closed))
            .Select(r => new
            {
                r.Id,
                r.CreatedAt,
                Approved = db.WorkChecks.Where(c => c.WorkOrder.ReportId == r.Id && c.Decision == Statuses.WorkCheckDecision.Approved)
                    .OrderByDescending(c => c.CheckedAt).Select(c => (DateTime?)c.CheckedAt).FirstOrDefault(),
            }).ToListAsync();
        if (missing.Count == 0) return;
        foreach (var r in missing)
            db.ReportEvents.Add(new ReportEvent { ReportId = r.Id, EventType = Statuses.ReportEventEventType.Closed, CreatedAt = r.Approved ?? r.CreatedAt });
        await db.SaveChangesAsync();
    }
}
