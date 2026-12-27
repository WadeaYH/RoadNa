using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace RoadNa.Web.Services.Live;

/// <summary>
/// /live: the open line from the site to a signed-in page. It only speaks (<see cref="LiveNews"/>). It has no method a browser can call,
/// so a page cannot ask to hear a job, a city or a person: whose line it is comes from the sign-in, and who hears a job is decided when something happens to it.
/// </summary>
[Authorize]
public sealed class LiveHub(LiveConnections connections, ILiveDoor door, IOptions<IdentityOptions> identity) : Hub
{
    private int Me => int.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public override async Task OnConnectedAsync()
    {
        var stamp = Context.User?.FindFirstValue(identity.Value.ClaimsIdentity.SecurityStampClaimType) ?? "";
        var line = Context;
        // The cookie is checked against the account only once a minute, so an account that was just turned off is stopped here.
        if (Me == 0 || !await door.IsOpenAsync(Me, stamp) || !connections.Add(Me, line.ConnectionId, stamp, line.Abort)) line.Abort();
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Me, Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
