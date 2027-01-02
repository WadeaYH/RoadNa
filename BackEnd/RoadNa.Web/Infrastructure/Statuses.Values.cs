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

    /// <summary>How a resident's city was chosen (app_user and proposal_vote). Null: not known, which never counts as "by hand".</summary>
    public static class CityFoundBy
    {
        public const string Location = "location";
        public const string Hand = "hand";
        public static readonly string[] All = [Location, Hand];
    }

    /// <summary>A resident's name the super admin should look at (app_user.name_state). Null: nothing to look at.</summary>
    public static class NameState
    {
        public const string Look = "look";
        /// <summary>The super admin asked for the full name.</summary>
        public const string Asked = "asked";
        public static readonly string[] All = [Look, Asked];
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
        public const string PhotoAdded = "vehicle_photo_added";
        public const string PhotoRemoved = "vehicle_photo_removed";
        public const string PlatePhoto = "vehicle_plate_photo";
    }

    /// <summary>The four choices for a day of a crew (team_shift.kind). A day without a row is not planned.</summary>
    public static class ShiftKind
    {
        public const string Day = "day";
        public const string Evening = "evening";
        public const string OnCall = "on_call";
        public const string Off = "off";
    }

    public static class VehiclePhotoKind
    {
        public const string Vehicle = "vehicle";
        public const string Plate = "plate";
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

    /// <summary>How a vote stopped before its date (proposal_end.kind).</summary>
    public static class ProposalEndKind
    {
        public const string Early = "early";
        public const string Cancelled = "cancelled";
        public static readonly string[] All = [Early, Cancelled];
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
        /// <summary>The city asked this person for the ad, and they did not answer yet (Services/Volunteers/VolunteerInviteService.cs).</summary>
        public const string Invited = "invited";
        public const string Accepted = "accepted";
        public const string Declined = "declined";
        public const string Withdrawn = "withdrawn";
        /// <summary>The ad got full before the invitation was answered. Saved, so it does not open again when a place is free.</summary>
        public const string Ended = "ended";
        public static readonly string[] All = [Pending, Invited, Accepted, Declined, Withdrawn, Ended];
    }

    public static class VolunteerOfferKind
    {
        public const string Work = "work";
        public const string Resources = "resources";
        public static readonly string[] All = [Work, Resources];
    }

    public static class VolunteerOfferStatus
    {
        /// <summary>A thing that is not approved yet. Only the resident sees it.</summary>
        public const string Checking = "checking";
        public const string New = "new";
        /// <summary>The city asked this person for one report, and they did not answer yet (Services/Volunteers/VolunteerAskService.cs).</summary>
        public const string Asked = "asked";
        public const string Accepted = "accepted";
        public const string Declined = "declined";
        public const string Withdrawn = "withdrawn";
        public static readonly string[] All = [Checking, New, Asked, Accepted, Declined, Withdrawn];
    }

    /// <summary>What a resident can lend or give.</summary>
    public static class ThingType
    {
        public const string Vehicle = "vehicle";
        public const string Tools = "tools";
        public const string Materials = "materials";
        public const string Equipment = "equipment";
        public const string Space = "space";
        public const string Other = "other";
        public static readonly string[] All = [Vehicle, Tools, Materials, Equipment, Space, Other];
    }

    public static class ThingCondition
    {
        public const string New = "new";
        public const string Good = "good";
        public const string Used = "used";
        public static readonly string[] All = [New, Good, Used];
    }

    /// <summary>How a thing is counted. The AI service has the same list (AIService/app/services/thing_checker.py); any other word is refused.</summary>
    public static class ThingUnit
    {
        public const string Piece = "piece";
        public const string Set = "set";
        public const string Box = "box";
        public const string Bag = "bag";
        public const string Roll = "roll";
        public const string Sheet = "sheet";
        public const string Kg = "kg";
        public const string Tonne = "tonne";
        public const string Litre = "litre";
        public const string Metre = "metre";
        public const string SquareMetre = "square_metre";
        public const string CubicMetre = "cubic_metre";
        public static readonly string[] All = [Piece, Set, Box, Bag, Roll, Sheet, Kg, Tonne, Litre, Metre, SquareMetre, CubicMetre];
    }

    /// <summary>How the check of a thing ended.</summary>
    public static class ThingCheckResult
    {
        public const string Approved = "approved";
        public const string Fix = "fix";
        public const string Question = "question";
        public const string Refused = "refused";
        /// <summary>By the resident, or because the thing was changed.</summary>
        public const string Stopped = "stopped";
    }

    /// <summary>What an AI card is about: a new report for the reviewer, a repair for the supervisor, the jobs of a crew.</summary>
    public static class AiCardKind
    {
        public const string Report = "report";
        public const string Repair = "repair";
        public const string Crew = "crew";
    }

    public static class AiCardResult
    {
        public const string Done = "done";
        /// <summary>The AI could not answer, or the photos are gone.</summary>
        public const string Failed = "failed";
        /// <summary>The report changed before the AI answered.</summary>
        public const string Stopped = "stopped";
    }

    /// <summary>What the AI advises. The sentences are in Services/AiCards/ReportCards.cs. A person always decides.</summary>
    public static class AiCardAdvice
    {
        public const string Accept = "accept";
        public const string Photo = "photo";
        public const string Look = "look";
        public const string SendBack = "send_back";
    }

    /// <summary>What a check can find. The sentences are in Services/Volunteers/ThingChecks.cs.</summary>
    public static class ThingProblem
    {
        public const string PictureOther = "picture_other";
        public const string PictureUnclear = "picture_unclear";
        public const string Face = "face";
        public const string Plate = "plate";
        public const string Paper = "paper";
        public const string Kind = "kind";
        public const string Number = "number";
        public const string Condition = "condition";
        public const string Weapon = "weapon";
        public const string Medicine = "medicine";
        public const string Fuel = "fuel";
        public const string Chemical = "chemical";
        public const string Unsafe = "unsafe";
        public const string Sale = "sale";
        /// <summary>The most important one first: this is the order a person reads them in.</summary>
        public static readonly string[] All = [Weapon, Medicine, Fuel, Chemical, Unsafe, Sale, Face, Plate, Paper, PictureOther, PictureUnclear, Kind, Number, Condition];
    }

    /// <summary>How a thing gets to the city.</summary>
    public static class ThingDelivery
    {
        public const string Bring = "bring";
        public const string Collect = "collect";
        public static readonly string[] All = [Bring, Collect];
    }

    /// <summary>What is judged for an ad: what a person can do, or a thing.</summary>
    public static class VolunteerFitKind
    {
        public const string Person = "person";
        public const string Thing = "thing";
    }

    /// <summary>Does it help with the work of an ad? The AI service has the same words (AIService/app/services/fit_judge.py); any other word is refused.</summary>
    public static class VolunteerFit
    {
        public const string Helps = "helps";
        /// <summary>The work needs a trained person, and this one says they are. The manager checks it first, so it is never "Fits well".</summary>
        public const string Check = "check";
        /// <summary>The skill makes no difference: anybody can do this work.</summary>
        public const string Anyone = "anyone";
        /// <summary>The work needs another skill, or does not need this thing.</summary>
        public const string No = "no";
        public static readonly string[] All = [Helps, Check, Anyone, No];
    }

    /// <summary>Days a volunteer is free, in the order of the week in Jordan.</summary>
    public static class VolunteerDay
    {
        public static readonly string[] All = ["sun", "mon", "tue", "wed", "thu", "fri", "sat"];
    }

    /// <summary>How a resident said when they are free: picked dates, from one date to another, or days that come back every week.</summary>
    public static class FreeTimeKind
    {
        public const string Dates = "dates";
        public const string Period = "period";
        public const string Repeat = "repeat";
        public static readonly string[] All = [Dates, Period, Repeat];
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
