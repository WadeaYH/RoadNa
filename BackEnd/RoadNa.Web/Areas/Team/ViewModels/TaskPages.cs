using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.ViewModels;

/// <summary>The crew's list. <see cref="CanAct"/> is false for people who only look (supervisor, manager, super admin).</summary>
public sealed record TasksPage(TaskList List, DateTime Now, bool IsLeader, bool CanAct);

/// <summary>One job. <see cref="IsLeader"/> decides who may submit the work or give the job back.</summary>
public sealed record TaskPage(TaskDetail Detail, DateTime Now, bool IsLeader, bool CanAct);
