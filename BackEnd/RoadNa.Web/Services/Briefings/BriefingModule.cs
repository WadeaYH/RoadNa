using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Briefings.Sections;

namespace RoadNa.Web.Services.Briefings;

/// <summary>Registers the daily analysis. To analyse one more subject, add its <see cref="IBriefingSource"/> here and its page in <see cref="BriefingSections"/>.</summary>
public sealed class BriefingModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IBriefingSource, OperationsSource>();
        services.AddScoped<IBriefingSource, DeadlinesSource>();
        services.AddScoped<IBriefingSource, PlacesSource>();
        services.AddScoped<IBriefingSource, MoneySource>();
        services.AddScoped<IBriefingSource, CommunitySource>();
        services.AddScoped<IBriefingSource, VolunteersSource>();
        services.AddScoped<IBriefingService, BriefingService>();
        services.AddSingleton<BriefingRefresh>();
        services.AddSingleton<IBriefingRefresh>(p => p.GetRequiredService<BriefingRefresh>());
        services.AddHostedService<BriefingWorker>();
    }
}
