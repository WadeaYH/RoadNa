using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Controllers;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/notifications. What the bell of the crew screens opens: new jobs, work sent back and messages about a job.
// The super admin, who may open every screen, is sent to the staff page.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader)]
public class NotificationsController(INotificationService notifications, IStaffEmailService email, ICurrentUser user, TimeProvider clock)
    : StaffNotesController(notifications, email, user, clock, "/team/notifications")
{
    public override void OnActionExecuting(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context)
    {
        if (!CrewService.IsCrew(Person.Role)) context.Result = Redirect("/admin/notifications");
    }
}
