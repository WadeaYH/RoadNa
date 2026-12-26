using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>Where the Work board leads: only to pages the person's role may open.</summary>
public static class WorkBoardLinks
{
    /// <summary>
    /// Where a card of the Work board opens: the page where this person does that step, or else one where they can look at it.
    /// A reviewer has no Check work or Deadlines page, so a report with a crew opens its job page for them. A report without a job is found on the map.
    /// </summary>
    public static string ForCard(string column, string reference, int? orderId, string role)
    {
        var number = Uri.EscapeDataString(reference);
        var reviewer = role == Statuses.AppUserRole.Reviewer;
        return column switch
        {
            WorkColumn.Review => $"/admin/review-assign?q={number}",
            WorkColumn.Waiting => reviewer ? $"/admin/review-assign?q={number}" : $"/admin/sla-orders?show={SlaPage.NoCrew}&q={number}",   // there they ask for a crew
            WorkColumn.Check when !reviewer && orderId is not null => $"/admin/check-work?q={number}",
            WorkColumn.Done when orderId is null => $"/admin/archive?q={number}",
            _ => orderId is int id ? $"/admin/job/{id}" : $"/admin/ops-map?q={number}",
        };
    }

    /// <summary>The list behind "25 more" of a column, already filtered. Deadlines starts with the daily card, so there the address goes to the list itself. Nothing when every card is on the board.</summary>
    public static IReadOnlyList<(string Text, string Href)> ForMore(string column, int hidden, int count, int givenBack, string role)
    {
        if (hidden <= 0) return [];
        var more = $"{hidden:N0} more";
        var reviewer = role == Statuses.AppUserRole.Reviewer;
        var supervisor = role == Statuses.AppUserRole.Supervisor;
        return column switch
        {
            WorkColumn.Review => [(more, $"/admin/review-assign?tab={ReviewTab.Review}")],
            // The reviewer's page keeps the reports a crew gave back on a tab of their own.
            WorkColumn.Waiting when reviewer && givenBack >= count => [(more, $"/admin/review-assign?tab={ReviewTab.Returned}")],
            WorkColumn.Waiting when reviewer && givenBack > 0 => [(more, $"/admin/review-assign?tab={ReviewTab.Waiting}"), ($"{givenBack:N0} given back by a crew", $"/admin/review-assign?tab={ReviewTab.Returned}")],
            WorkColumn.Waiting when reviewer => [(more, $"/admin/review-assign?tab={ReviewTab.Waiting}")],
            WorkColumn.Waiting => [(more, $"/admin/sla-orders?show={SlaPage.NoCrew}#orders-title")],
            WorkColumn.Fixing or WorkColumn.Check when reviewer => [(more, $"/admin/ops-map?show={column}")],
            WorkColumn.Fixing => [(more, $"/admin/sla-orders?show={SlaPage.Fixing}#orders-title")],
            WorkColumn.Check => [(more, $"/admin/check-work?tab={Statuses.WorkOrderStatus.Checking}")],
            _ => [(more, $"/admin/archive?outcome=fixed&days={ArchivePage.Today}{(supervisor ? "&crews=mine" : "")}")],
        };
    }
}
