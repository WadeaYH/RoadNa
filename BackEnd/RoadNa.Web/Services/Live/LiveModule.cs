using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Live;

/// <summary>Live messages and the live bell (SignalR, part of ASP.NET Core). The address /live is set in Program.cs.</summary>
public sealed class LiveModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSignalR(options =>
        {
            options.KeepAliveInterval = TimeSpan.FromSeconds(10);   // js/live.js notices a lost line after 25 seconds
            options.MaximumReceiveMessageSize = 1024;               // a browser has nothing to say here
        });
        services.AddSingleton<LiveConnections>();
        services.AddSingleton<LiveSignals>();
        services.AddSingleton<ILiveSignals>(s => s.GetRequiredService<LiveSignals>());
        services.AddHostedService(s => s.GetRequiredService<LiveSignals>());
        services.AddScoped<ILiveDoor, LiveDoor>();
        services.AddHostedService<LiveDoorWorker>();
    }
}
