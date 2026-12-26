using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Controllers;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/notifications. What the bell of the staff screens opens.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class NotificationsController(INotificationService notifications, IStaffEmailService email, ICurrentUser user, TimeProvider clock)
    : StaffNotesController(notifications, email, user, clock, "/admin/notifications");
