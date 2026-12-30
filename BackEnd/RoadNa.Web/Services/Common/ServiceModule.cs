using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.AiCards;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Finance;
using RoadNa.Web.Services.Fleet;
using RoadNa.Web.Services.ForYou;
using RoadNa.Web.Services.LiveRecords;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Volunteers;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Common;

/// <summary>Registers the report-flow services. Add a line here for each new service.</summary>
public sealed class ServiceModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IHistory, History>();

        services.AddSingleton<IPhotoStorage, PhotoStorage>();
        services.AddSingleton<IPersonPhotoFiles, PersonPhotoFiles>();
        services.AddSingleton<IVehiclePhotoFiles, VehiclePhotoFiles>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<INotificationOpenService, NotificationOpenService>();
        services.AddScoped<IStaffEmailService, StaffEmailService>();
        services.AddHostedService<StaffNoticeWorker>();
        services.AddScoped<ISlaService, SlaService>();
        // The AI service is optional: AiReportAnalyzer falls back to the keyword version when it cannot answer.
        // No client-wide limit (the default is 100 s): each call sets its own, and the daily analysis takes minutes.
        services.AddHttpClient<IAiClient, HttpAiClient>(http => http.Timeout = Timeout.InfiniteTimeSpan);
        services.AddScoped<KeywordReportAnalyzer>();
        services.AddScoped<IReportAnalyzer, AiReportAnalyzer>();
        services.AddScoped<IChatService, ChatService>();
        services.AddScoped<ILiveRecordService, LiveRecordService>();
        services.AddSingleton<ChatQueue>();
        services.AddSingleton<IChatQueue>(s => s.GetRequiredService<ChatQueue>());
        services.AddHostedService<ChatWorker>();
        services.AddScoped<IThingCheckService, ThingCheckService>();
        services.AddSingleton<ThingCheckQueue>();
        services.AddSingleton<IThingCheckQueue>(s => s.GetRequiredService<ThingCheckQueue>());
        services.AddHostedService<ThingCheckWorker>();
        services.AddScoped<IReportCardService, ReportCardService>();
        services.AddScoped<IJobLineService, JobLineService>();
        services.AddSingleton<ReportCardQueue>();
        services.AddSingleton<IReportCardQueue>(s => s.GetRequiredService<ReportCardQueue>());
        services.AddHostedService<ReportCardWorker>();
        services.AddSingleton<AdFitSignal>();
        services.AddSingleton<IAdFitSignal>(s => s.GetRequiredService<AdFitSignal>());
        services.AddHostedService<AdFitWorker>();
        services.AddScoped<IActivityCounter, ActivityCounter>();
        services.AddScoped<IForYouNumbers, ForYouNumbers>();
        services.AddScoped<IForYouService, ForYouService>();
        services.AddScoped<IWorkingCityService, WorkingCityService>();
        services.AddScoped<ICityCheckService, CityCheckService>();
        services.AddScoped<ICityMapService, CityMapService>();
        services.AddScoped<ICitySetupService, CitySetupService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IReportDetailsService, ReportDetailsService>();
        services.AddScoped<IPublicPageService, PublicPageService>();
        services.AddScoped<ICityFinder, CityFinder>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IWorkOrderService, WorkOrderService>();
        services.AddScoped<IJobMessageService, JobMessageService>();
        services.AddScoped<IJobPageService, JobPageService>();
        services.AddScoped<IEscalationService, EscalationService>();
        services.AddScoped<ILateJobService, LateJobService>();
        services.AddScoped<ICrewAskService, CrewAskService>();
        services.AddScoped<IPhotoAskService, PhotoAskService>();
        services.AddScoped<IWorkCheckService, WorkCheckService>();
        services.AddScoped<IReviewBoardService, ReviewBoardService>();
        services.AddScoped<ICheckBoardService, CheckBoardService>();
        services.AddScoped<ICrewOrderService, CrewOrderService>();
        services.AddScoped<ITaskBoardService, TaskBoardService>();
        services.AddScoped<ICrewService, CrewService>();
        services.AddScoped<ICrewChanges, CrewChanges>();
        services.AddScoped<ICrewAdminService, CrewAdminService>();
        services.AddScoped<ICrewBoardService, CrewBoardService>();
        services.AddScoped<IShiftService, ShiftService>();
        services.AddScoped<ISearchService, SearchService>();
        services.AddScoped<IReassessmentAdvisor, RuleReassessmentAdvisor>(); // plain rules today; an AI version replaces this line
        services.AddScoped<IProposalService, ProposalService>();
        services.AddScoped<IProposalBoardService, ProposalBoardService>();
        services.AddScoped<IReportActivityService, ReportActivityService>();
        services.AddScoped<IVolunteerPolicyService, VolunteerPolicyService>();
        services.AddScoped<IVolunteerAdService, VolunteerAdService>();
        services.AddScoped<IVolunteerOfferService, VolunteerOfferService>();
        services.AddScoped<IVolunteerAskService, VolunteerAskService>();
        services.AddScoped<IVolunteerBoardService, VolunteerBoardService>();
        services.AddScoped<IVolunteerProfileService, VolunteerProfileService>();
        services.AddScoped<IAdMatchService, AdMatchService>();
        services.AddScoped<IAdPlaces, AdPlaces>();
        services.AddScoped<IVolunteerInviteService, VolunteerInviteService>();
        services.AddScoped<IReportHelpService, ReportHelpService>();
        services.AddScoped<IFinanceService, FinanceService>();
        services.AddScoped<IBudgetPlanService, BudgetPlanService>();
        services.AddScoped<ISlaTargetService, SlaTargetService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IOverviewService, OverviewService>();
        services.AddScoped<IWorkBoardService, WorkBoardService>();
        services.AddScoped<ITrendService, TrendService>();
        services.AddScoped<ICrewFigureService, CrewFigureService>();
        services.AddScoped<IDayEndService, DayEndService>();
        services.AddScoped<ILiveMapService, LiveMapService>();
        services.AddScoped<IStaffBadgeService, StaffBadgeService>();
        services.AddScoped<ITopBarService, TopBarService>();
        services.AddScoped<IPlatformService, PlatformService>();
        services.AddScoped<IFleetService, FleetService>();
        services.AddScoped<IVehicleAdminService, VehicleAdminService>();
        services.AddScoped<IVehicleBoardService, VehicleBoardService>();
        services.AddScoped<IVehiclePhotoService, VehiclePhotoService>();
        services.AddScoped<IVehicleLookService, VehicleLookService>();
    }
}
