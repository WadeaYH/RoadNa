using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>
/// Registers the repositories and the unit of work. Add a line here for each new repository.
/// Any table without its own repository is still reachable through <c>IRepository&lt;T&gt;</c>.
/// </summary>
public sealed class RepositoryModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

        services.AddScoped<IMunicipalityRepository, MunicipalityRepository>();
        services.AddScoped<IAreaRepository, AreaRepository>();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IVisitorReportRepository, VisitorReportRepository>();
        services.AddScoped<IWorkOrderRepository, WorkOrderRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<ICrewAdminRepository, CrewAdminRepository>();
        services.AddScoped<IShiftRepository, ShiftRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IEscalationRepository, EscalationRepository>();
        services.AddScoped<IProposalRepository, ProposalRepository>();
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<ISignUpCodeRepository, SignUpCodeRepository>();
        services.AddScoped<IVolunteerRepository, VolunteerRepository>();
        services.AddScoped<IThingCheckRepository, ThingCheckRepository>();
        services.AddScoped<IAiCardRepository, AiCardRepository>();
        services.AddScoped<IVolunteerProfileRepository, VolunteerProfileRepository>();
        services.AddScoped<IVolunteerFitRepository, VolunteerFitRepository>();
        services.AddScoped<IFigureRepository, FigureRepository>();
        services.AddScoped<IStaffWorkRepository, StaffWorkRepository>();
        services.AddScoped<IOverviewRepository, OverviewRepository>();
        services.AddScoped<ISearchRepository, SearchRepository>();
        services.AddScoped<ITrendRepository, TrendRepository>();
        services.AddScoped<ILiveMapRepository, LiveMapRepository>();
        services.AddScoped<ICrewOrderRepository, CrewOrderRepository>();
        services.AddScoped<IVehicleRepository, VehicleRepository>();
        services.AddScoped<IPublicRepository, PublicRepository>();
        services.AddScoped<IAiDocumentRepository, AiDocumentRepository>();
        services.AddScoped<IAiBriefingRepository, AiBriefingRepository>();
        services.AddScoped<IAiChatRepository, AiChatRepository>();
        services.AddScoped<IUserActivityRepository, UserActivityRepository>();
    }
}
