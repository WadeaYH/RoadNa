using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.LiveRecords;

/// <summary>The page behind each list, for the last line of its card. Null when there is none, or when this role may not open it.</summary>
public static class LivePages
{
    public sealed record Link(string Page, string Open, string OpenArabic);

    private static readonly Link Dashboard = new("/admin/dashboard", "Open Dashboard", "افتح لوحة المتابعة");

    // The roles of a list are the roles of its page, except where the reviewer is named here. A test compares every link with the page's own [AllowRoles].
    public static Link? For(string list, string role)
    {
        var reviewer = role == Statuses.AppUserRole.Reviewer;
        return list switch
        {
            LiveLists.Today when reviewer => new("/admin/work-board", "Open Work board", "افتح لوحة العمل"),
            LiveLists.Today or LiveLists.Trends => Dashboard,
            LiveLists.Decisions => Dashboard with { Page = "/admin/dashboard#escalated" },
            LiveLists.ToReview => new("/admin/review-assign?tab=review", "Open Review and assign", "افتح المراجعة والتوزيع"),
            LiveLists.Waiting => new("/admin/review-assign?tab=waiting", "Open Review and assign", "افتح المراجعة والتوزيع"),
            LiveLists.Crews when !reviewer => new("/admin/crews", "Open Crews", "افتح الفرق"),
            LiveLists.Late => new("/admin/sla-orders?show=breach", "Open Deadlines", "افتح المواعيد"),
            LiveLists.Close => new("/admin/sla-orders?show=risk", "Open Deadlines", "افتح المواعيد"),
            LiveLists.ToCheck => new("/admin/check-work", "Open Check work", "افتح فحص العمل"),
            LiveLists.Shifts => new("/admin/shifts", "Open Shifts", "افتح المناوبات"),
            LiveLists.Budget => new("/admin/finance", "Open Budget and costs", "افتح الميزانية والتكاليف"),
            LiveLists.Votes => new("/admin/community", "Open Community votes", "افتح تصويتات السكان"),
            LiveLists.Volunteers => new("/admin/volunteers", "Open Volunteer work", "افتح العمل التطوعي"),
            LiveLists.MyTasks => new("/team/tasks", "Open My tasks", "افتح مهامي"),
            _ => null,
        };
    }
}
