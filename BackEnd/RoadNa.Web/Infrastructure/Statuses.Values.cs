namespace RoadNa.Web.Infrastructure;

// Generated from the CHECK lists in DataBase/database-data.js: one class per column, one constant per allowed word.
// Use these instead of typing "in_progress" by hand. The database CHECK constraints accept exactly these words.
public static partial class Statuses
{
    public static class MunicipalityStatus
    {
        public const string Setup = "setup";
        public const string Live = "live";
        public static readonly string[] All = [Setup, Live];
    }

    public static class AppUserRole
    {
        public const string Resident = "resident";
        public const string Reviewer = "reviewer";
        public const string TeamMember = "team_member";
        public const string TeamLeader = "team_leader";
        public const string Supervisor = "supervisor";
        public const string Manager = "manager";
        public const string Admin = "admin";
        public static readonly string[] All = [Resident, Reviewer, TeamMember, TeamLeader, Supervisor, Manager, Admin];
    }

    /// <summary>What a row of user_activity counts.</summary>
    public static class UserActivityKind
    {
        public const string Page = "page";
        public const string Subject = "subject";
    }

    /// <summary>What a person decided about a "For you" card. No choice (null): RoadNa decides.</summary>
    public static class ForYouCardChoice
    {
        public const string Always = "always";
        public const string Never = "never";
    }

    /// <summary>What a row of crew_history records (column "what").</summary>
    public static class CrewChange
    {
        public const string Created = "crew_created";
        public const string Closed = "crew_closed";
        public const string Renamed = "crew_renamed";
        public const string LeaderChanged = "leader_changed";
        public const string SupervisorChanged = "supervisor_changed";
        public const string VehicleGiven = "vehicle_given";
        public const string VehicleTaken = "vehicle_taken";
        public const string MemberJoined = "member_joined";
        public const string MemberLeft = "member_left";
        public const string VehicleAdded = "vehicle_added";
        public const string OutOfWork = "vehicle_out_of_work";
        public const string Fixed = "vehicle_fixed";
        public const string PlateChanged = "vehicle_plate";
        public const string KindChanged = "vehicle_kind";
        public const string DepartmentChanged = "vehicle_department";
    }

    public static class VehicleKind
    {
        public const string Patch = "patch";
        public const string Bucket = "bucket";
        public const string Compactor = "compactor";
        public const string Jetter = "jetter";
        public const string Van = "van";
        public static readonly string[] All = [Patch, Bucket, Compactor, Jetter, Van];
    }

    public static class ReportPriority
    {
        public const string Low = "low";
        public const string Medium = "medium";
        public const string High = "high";
        public const string Critical = "critical";
        public static readonly string[] All = [Low, Medium, High, Critical];
    }

    public static class ReportStage
    {
        public const string Review = "review";
        public const string Waiting = "waiting";
        public const string Assigned = "assigned";
        public const string InProgress = "in_progress";
        public const string Checking = "checking";
        public const string Closed = "closed";
        public const string Rejected = "rejected";
        public const string Merged = "merged";
        public const string Withdrawn = "withdrawn";
        public static readonly string[] All = [Review, Waiting, Assigned, InProgress, Checking, Closed, Rejected, Merged, Withdrawn];
    }

    public static class ReportSource
    {
        public const string Resident = "resident";
        public const string Staff = "staff";
        public const string Proposal = "proposal";
        public static readonly string[] All = [Resident, Staff, Proposal];
    }

    public static class ReportFlagFlag
    {
        public const string Traffic = "traffic";
        public const string Pedestrians = "pedestrians";
        public const string School = "school";
        public const string Night = "night";
        public static readonly string[] All = [Traffic, Pedestrians, School, Night];
    }

    public static class ReportAiPriority
    {
        public const string Low = "low";
        public const string Medium = "medium";
        public const string High = "high";
        public const string Critical = "critical";
        public static readonly string[] All = [Low, Medium, High, Critical];
    }

    public static class ReportEventEventType
    {
        public const string Received = "received";
        public const string Reviewed = "reviewed";
        public const string Assigned = "assigned";
        public const string InProgress = "in_progress";
        public const string Checking = "checking";
        public const string Closed = "closed";
        public const string Rejected = "rejected";
        public const string Merged = "merged";
        public const string Withdrawn = "withdrawn";
        public const string Reopened = "reopened";
        public const string Edited = "edited";
        public static readonly string[] All = [Received, Reviewed, Assigned, InProgress, Checking, Closed, Rejected, Merged, Withdrawn, Reopened, Edited];
    }

    public static class WorkOrderStatus
    {
        public const string Assigned = "assigned";
        public const string OnWay = "on_way";
        public const string Arrived = "arrived";
        public const string InProgress = "in_progress";
        public const string Checking = "checking";
        public const string SentBack = "sent_back";
        public const string Returned = "returned";
        public const string Approved = "approved";
        public static readonly string[] All = [Assigned, OnWay, Arrived, InProgress, Checking, SentBack, Returned, Approved];
    }

    public static class WorkOrderEventStep
    {
        public const string Assigned = "assigned";
        public const string Reassigned = "reassigned";
        public const string OnWay = "on_way";
        public const string Arrived = "arrived";
        public const string InProgress = "in_progress";
        public const string Submitted = "submitted";
        public const string Returned = "returned";
        public static readonly string[] All = [Assigned, Reassigned, OnWay, Arrived, InProgress, Submitted, Returned];
    }

    public static class WorkPhotoKind
    {
        public const string Before = "before";
        public const string After = "after";
        public static readonly string[] All = [Before, After];
    }

    public static class WorkCheckDecision
    {
        public const string Approved = "approved";
        public const string SentBack = "sent_back";
        public static readonly string[] All = [Approved, SentBack];
    }

    public static class DeadlineExtensionReason
    {
        public const string Materials = "materials";
        public const string Weather = "weather";
        public const string Emergency = "emergency";
        public const string Access = "access";
        public const string Other = "other";
        public static readonly string[] All = [Materials, Weather, Emergency, Access, Other];
    }

    public static class EscalationDecisionChoice
    {
        public const string MoveCrew = "move_crew";
        public const string CallHelp = "call_help";
        public const string Overtime = "overtime";
        public const string Extend = "extend";
        public const string SendCrew = "send_crew";
        public static readonly string[] All = [MoveCrew, CallHelp, Overtime, Extend, SendCrew];
    }

    public static class SlaTargetPriority
    {
        public const string Low = "low";
        public const string Medium = "medium";
        public const string High = "high";
        public const string Critical = "critical";
        public static readonly string[] All = [Low, Medium, High, Critical];
    }

    public static class WorkCostKind
    {
        public const string Labour = "labour";
        public const string Materials = "materials";
        public const string Equipment = "equipment";
        public static readonly string[] All = [Labour, Materials, Equipment];
    }

    public static class ProposalDecisionChoice
    {
        public const string GoAhead = "go_ahead";
        public const string NotNow = "not_now";
        public const string ChangePlan = "change_plan";
        public static readonly string[] All = [GoAhead, NotNow, ChangePlan];
    }

    public static class VolunteerAdKind
    {
        public const string Work = "work";
        public const string Resources = "resources";
        public static readonly string[] All = [Work, Resources];
    }

    public static class VolunteerApplicationStatus
    {
        public const string Pending = "pending";
        public const string Accepted = "accepted";
        public const string Declined = "declined";
        public const string Withdrawn = "withdrawn";
        public static readonly string[] All = [Pending, Accepted, Declined, Withdrawn];
    }

    public static class VolunteerOfferKind
    {
        public const string Work = "work";
        public const string Resources = "resources";
        public static readonly string[] All = [Work, Resources];
    }

    public static class VolunteerOfferStatus
    {
        public const string New = "new";
        public const string Accepted = "accepted";
        public const string Declined = "declined";
        public const string Withdrawn = "withdrawn";
        public static readonly string[] All = [New, Accepted, Declined, Withdrawn];
    }

    /// <summary>Days a volunteer is free, in the order of the week in Jordan.</summary>
    public static class VolunteerDay
    {
        public static readonly string[] All = ["sun", "mon", "tue", "wed", "thu", "fri", "sat"];
    }

    public static class VolunteerTime
    {
        public static readonly string[] All = ["morning", "afternoon", "evening"];
    }

    public static class AiDocumentStatus
    {
        public const string Active = "active";
        public const string Blocked = "blocked";
        public static readonly string[] All = [Active, Blocked];
    }

    /// <summary>One question to the AI: the answer is being written, is there, was stopped by the person, or did not come.</summary>
    public static class AiChatMessageState
    {
        public const string Writing = "writing";
        public const string Done = "done";
        public const string Stopped = "stopped";
        public const string Failed = "failed";
        public static readonly string[] All = [Writing, Done, Stopped, Failed];
    }

    /// <summary>The staff roles a document can be opened to (residents never use the AI chat).</summary>
    public static class AiDocumentRoleRole
    {
        public static readonly string[] All = [AppUserRole.Reviewer, AppUserRole.TeamMember, AppUserRole.TeamLeader, AppUserRole.Supervisor, AppUserRole.Manager, AppUserRole.Admin];
    }
}
