using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The read side of the staff and crew screens: review board, check board, task board and the reassessment advice.</summary>
public class BoardServiceTests : ServiceTest
{
    private async Task<int> NewReportAsync(World w, string title = "Deep pothole on Al-Nuzha street", decimal lat = 32.5568m, string[]? flags = null) =>
        (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, "The hole is growing.", lat, 35.8469m, w.Category.Id, flags: flags))).Value.Id;

    // ----- review board -----

    [Fact]
    public async Task Review_board_lists_new_reports_with_the_card_facts_and_the_teams()
    {
        var w = await SetUpWorldAsync();
        var id = await NewReportAsync(w, flags: [Statuses.ReportFlagFlag.School]);

        var board = await Get<IReviewBoardService>().GetAsync();

        var item = Assert.Single(board.Items);
        Assert.Equal(id, item.Report.Id);
        Assert.Equal(ReviewTab.Review, item.Tab);
        Assert.Equal(w.Department.Id, item.DepartmentId);
        Assert.Equal([Statuses.ReportFlagFlag.School], item.Flags);
        Assert.Equal("/uploads/a.jpg", item.PhotoUrl);
        Assert.NotNull(item.Report.AiPriority);                       // the analyzer's advice is saved with the report
        var team = Assert.Single(board.Teams);
        Assert.True(team.IsFree);
        Assert.Equal(0, board.AssignedToday);
    }

    [Fact]
    public async Task Review_board_shows_a_busy_team_the_waiting_list_and_the_free_team_banner()
    {
        var w = await SetUpWorldAsync();
        var first = await NewReportAsync(w);
        var second = await NewReportAsync(w, "Second hole near the school", 32.6m);
        var order = (await Get<IReviewService>().AssignAsync(first, w.Reviewer.Id)).Value.Order!;
        await ChangeAsync(db => { var job = db.WorkOrders.Single(o => o.Id == order.Id); job.Status = Statuses.WorkOrderStatus.OnWay; job.CreatedAt = Clock.GetUtcNow().UtcDateTime; }); // the entity stamps real time; the test clock is in 2098
        await Get<IReviewService>().AssignAsync(second, w.Reviewer.Id);   // no team free: it waits

        var busy = await Get<IReviewBoardService>().GetAsync(new ReviewQuery(ReviewTab.Waiting));
        var team = Assert.Single(busy.Teams);
        Assert.False(team.IsFree);
        Assert.Equal("On the way", team.BusyLabel);
        Assert.True(team.CanBePulled);                                    // only on the way: an emergency may take it
        Assert.Equal(ReviewTab.Waiting, Assert.Single(busy.Items).Tab);
        Assert.Null(busy.FreeCrew);
        Assert.Equal(1, busy.AssignedToday);

        await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == order.Id).Status = Statuses.WorkOrderStatus.Approved);
        var freed = await Get<IReviewBoardService>().GetAsync();
        Assert.Equal(second, freed.FreeCrew!.ReportId);
    }

    [Fact]
    public async Task Review_board_puts_a_job_given_back_by_the_crew_on_the_returned_tab_with_its_reason()
    {
        var w = await SetUpWorldAsync();
        var id = await NewReportAsync(w);
        var order = (await Get<IReviewService>().AssignAsync(id, w.Reviewer.Id)).Value.Order!;
        Assert.True((await Get<IWorkOrderService>().ReturnJobAsync(order.Id, w.Leader.Id, "The cover frame needs a crane.")).Succeeded);

        var item = Assert.Single((await Get<IReviewBoardService>().GetAsync(new ReviewQuery(ReviewTab.Returned))).Items);

        Assert.Equal(ReviewTab.Returned, item.Tab);
        Assert.Contains("The cover frame needs a crane.", item.ReturnedNote);
        Assert.Contains("Crew", item.ReturnedNote);
        Assert.Equal(order.TeamId, item.ReturnedTeamId);   // the page offers this crew after the others
    }

    [Fact]
    public async Task Review_board_points_to_the_earlier_report_of_the_same_problem_and_lists_critical_first()
    {
        var w = await SetUpWorldAsync();
        var earlier = await NewReportAsync(w);
        Clock.Advance(TimeSpan.FromMinutes(5));
        var later = await NewReportAsync(w);                              // same spot, same kind, filed after
        await ChangeAsync(db => db.Reports.Single(r => r.Id == later).Priority = Statuses.ReportPriority.Critical);

        var board = await Get<IReviewBoardService>().GetAsync();

        Assert.Equal(later, board.Items[0].Report.Id);                    // critical first
        Assert.Equal(later, board.Emergency!.Id);
        Assert.Equal(earlier, board.Items[0].EarlierDuplicate!.Id);
        Assert.Null(board.Items[1].EarlierDuplicate);                     // the earlier one is not a duplicate of the later one
    }

    [Fact]
    public async Task A_reviewer_can_correct_the_category_when_assigning_and_the_department_follows()
    {
        var w = await SetUpWorldAsync();
        var id = await NewReportAsync(w);
        var other = await AddCategoryAsync();
        await using (var db = Fresh()) { db.DepartmentCategories.Add(new DepartmentCategory { MunicipalityId = w.City.Id, CategoryId = other.Id, DepartmentId = w.Department.Id }); await db.SaveChangesAsync(); }

        var result = await Get<IReviewService>().AssignAsync(id, w.Reviewer.Id, categoryId: other.Id);

        Assert.True(result.Succeeded, result.Error);
        await using var check = Fresh();
        Assert.Equal(other.Id, check.Reports.Single(r => r.Id == id).CategoryId);
    }

    [Fact]
    public async Task A_category_no_department_fixes_is_refused_and_the_report_keeps_its_own()
    {
        var w = await SetUpWorldAsync();
        var id = await NewReportAsync(w);
        var orphan = await AddCategoryAsync();                            // no department_category row

        var result = await Get<IReviewService>().AssignAsync(id, w.Reviewer.Id, categoryId: orphan.Id);

        Assert.False(result.Succeeded);
        await using var check = Fresh();
        Assert.Equal(w.Category.Id, check.Reports.Single(r => r.Id == id).CategoryId);
    }

    // ----- check board -----

    private async Task<int> SubmittedJobAsync(World w)
    {
        var (_, orderId) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();
        Assert.True((await work.OnMyWayAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await work.ArrivedAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await work.AddPhotoAsync(orderId, w.Member.Id, Statuses.WorkPhotoKind.Before, "/uploads/before.jpg")).Succeeded);
        Assert.True((await work.StartWorkAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await work.AddNoteAsync(orderId, w.Member.Id, "Cones placed.")).Succeeded);
        Clock.Advance(TimeSpan.FromHours(1));
        Assert.True((await work.AddPhotoAsync(orderId, w.Member.Id, Statuses.WorkPhotoKind.After, "/uploads/after.jpg")).Succeeded);
        Assert.True((await work.SubmitAsync(orderId, w.Leader.Id)).Succeeded);
        return orderId;
    }

    [Fact]
    public async Task Check_board_shows_the_evidence_of_a_submitted_job_to_its_supervisor_only()
    {
        var w = await SetUpWorldAsync();
        var orderId = await SubmittedJobAsync(w);
        var checks = Get<ICheckBoardService>();

        var mine = Assert.Single((await checks.GetAsync(w.Supervisor.Id)).Items);

        Assert.Equal(orderId, mine.Order.Id);
        Assert.Equal(["/uploads/before.jpg"], mine.Before.Select(p => p.Url));
        Assert.Equal(["/uploads/after.jpg"], mine.After.Select(p => p.Url));
        Assert.Equal(["Cones placed."], mine.Notes.Select(n => n.Text));
        Assert.NotNull(mine.SubmittedAt);
        Assert.Empty((await checks.GetAsync(w.Reviewer.Id)).Items);       // somebody else's id: no crews of theirs
        Assert.Single((await checks.GetAsync(null)).Items);               // everyone-looks view sees every crew
    }

    [Fact]
    public async Task Check_board_keeps_the_send_back_reason_and_counts_send_backs()
    {
        var w = await SetUpWorldAsync();
        var orderId = await SubmittedJobAsync(w);
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, "Edges still broken.", "Rework needed.")).Succeeded);

        var item = Assert.Single((await Get<ICheckBoardService>().GetAsync(w.Supervisor.Id, new CheckQuery(Statuses.WorkOrderStatus.SentBack))).Items);

        Assert.Equal(Statuses.WorkOrderStatus.SentBack, item.Order.Status);
        Assert.Equal(1, item.SendBacks);
        Assert.Equal("Edges still broken.", item.LastSendBack!.Reason);
        Assert.Equal("Rework needed.", item.LastSendBack.Reassessment);
        Assert.Equal(["given", "sent", "back"], item.Steps.Select(s => s.Kind));   // how the job went, oldest first
        Assert.Equal(item.Steps.OrderBy(s => s.At), item.Steps);
    }

    [Fact]
    public async Task Check_board_lists_an_approved_job_and_marks_a_reopened_one()
    {
        var w = await SetUpWorldAsync();
        var orderId = await SubmittedJobAsync(w);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        var item = Assert.Single((await Get<ICheckBoardService>().GetAsync(w.Supervisor.Id, new CheckQuery(Statuses.WorkOrderStatus.Approved))).Items);
        Assert.Equal(Statuses.WorkOrderStatus.Approved, item.Order.Status);
        Assert.NotNull(item.ApprovedAt);
        Assert.Null(item.ReopenedNote);

        Assert.True((await Get<IReportService>().ReopenAsync(item.Report.Id, w.Resident.Id, "It sank again.")).Succeeded);

        var reopened = (await Get<ICheckBoardService>().GetAsync(w.Supervisor.Id)).Items.Single(i => i.Order.Status == Statuses.WorkOrderStatus.Checking);
        Assert.Contains("It sank again.", reopened.ReopenedNote);
    }

    // ----- reassessment -----

    [Fact]
    public async Task Reassessment_raises_the_priority_for_a_serious_leftover_problem_and_keeps_it_otherwise()
    {
        var w = await SetUpWorldAsync();
        var orderId = await SubmittedJobAsync(w);
        await ChangeAsync(db => db.Reports.Single().Priority = Statuses.ReportPriority.Medium);
        var advisor = Get<IReassessmentAdvisor>();

        var serious = (await advisor.AdviseAsync(orderId, "The hole is still deep and unsafe for children.")).Value;
        var minor = (await advisor.AdviseAsync(orderId, "A little dirt is left by the edge.")).Value;

        Assert.Equal(("High", Statuses.ReportPriority.High), (serious.Risk, serious.Priority));
        Assert.Equal(("Medium", Statuses.ReportPriority.Medium), (minor.Risk, minor.Priority));
        Assert.False((await advisor.AdviseAsync(orderId, "no")).Succeeded);
    }

    // ----- task board -----

    [Fact]
    public async Task Task_list_groups_the_crews_jobs_and_puts_a_sent_back_job_first()
    {
        var w = await SetUpWorldAsync();
        var orderId = await SubmittedJobAsync(w);
        Assert.Equal(1, (await Get<ITaskBoardService>().GetTasksAsync(w.Leader.Id, allCrews: false)).DoneToday);   // handed in today, like "Crews today"
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, "Edges still broken.")).Succeeded);
        var tasks = Get<ITaskBoardService>();

        var list = await tasks.GetTasksAsync(w.Member.Id, allCrews: false);

        Assert.Equal(w.Team.Name, list.TeamName);
        var card = Assert.Single(list.Todo);
        Assert.Equal("Edges still broken.", card.SentBackReason);
        Assert.Equal((true, false, true), (card.HasBefore, card.HasNewAfter, card.Reworked));   // the old after photo does not count
        Assert.Equal(0, list.DoneToday);                                                       // it came back, so it is not done
        Assert.Empty(list.Checking);
        Assert.Equal(1, list.Count(Statuses.WorkOrderStatus.SentBack));
        Assert.Empty((await tasks.GetTasksAsync(w.Resident.Id, allCrews: false)).Todo);    // not in a crew: nothing
        Assert.Single((await tasks.GetTasksAsync(w.Supervisor.Id, allCrews: true)).Todo);  // supervisors look at every crew
    }

    [Fact]
    public async Task Task_detail_is_only_for_the_crew_and_only_a_new_after_photo_counts_after_a_send_back()
    {
        var w = await SetUpWorldAsync();
        var orderId = await SubmittedJobAsync(w);
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, "Edges still broken.")).Succeeded);
        var tasks = Get<ITaskBoardService>();

        Assert.Null(await tasks.GetTaskAsync(orderId, w.Resident.Id, allCrews: false));
        var detail = (await tasks.GetTaskAsync(orderId, w.Member.Id, allCrews: false))!;
        Assert.False(detail.After.Single().IsNew);                          // the photo the supervisor already saw

        Clock.Advance(TimeSpan.FromMinutes(10));
        Assert.True((await Get<IWorkOrderService>().StartWorkAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await Get<IWorkOrderService>().AddPhotoAsync(orderId, w.Member.Id, Statuses.WorkPhotoKind.After, "/uploads/after2.jpg")).Succeeded);
        detail = (await tasks.GetTaskAsync(orderId, w.Member.Id, allCrews: false))!;
        Assert.Equal(["/uploads/after.jpg", "/uploads/after2.jpg"], detail.After.Select(p => p.Url));
        Assert.Equal([false, true], detail.After.Select(p => p.IsNew));
        var card = Assert.Single((await tasks.GetTasksAsync(w.Member.Id, allCrews: false)).Todo);
        Assert.True(card.HasNewAfter);
        Assert.Equal(Clock.GetUtcNow().UtcDateTime, card.StepAt);           // "Working since"
        Assert.Equal(w.Supervisor.PhoneNumber, detail.SupervisorPhone);
        Assert.Equal("Edges still broken.", detail.LastSendBack!.Reason);
        Assert.Contains(detail.History, h => h.Text.StartsWith("Sent back for rework"));
        Assert.NotNull(await tasks.GetTaskAsync(orderId, w.Manager.Id, allCrews: true));
    }
}
