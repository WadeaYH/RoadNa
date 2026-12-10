namespace RoadNa.Web.Infrastructure;

/// <summary>
/// One feature (health checks, reports, volunteers...) registers its own services here instead of
/// editing Program.cs. Every class that implements this interface is found and called automatically.
/// </summary>
public interface IFeatureModule
{
    void Register(IServiceCollection services, IConfiguration configuration);
}

public static class FeatureModuleExtensions
{
    public static IServiceCollection AddFeatureModules(this IServiceCollection services, IConfiguration configuration)
    {
        var modules = typeof(IFeatureModule).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IFeatureModule).IsAssignableFrom(t))
            .OrderBy(t => t.FullName)
            .Select(t => (IFeatureModule)Activator.CreateInstance(t)!);

        foreach (var module in modules) module.Register(services, configuration);
        return services;
    }
}
