using Microsoft.Extensions.Caching.Memory;
using RoadNa.Web.Services.Ai;

namespace RoadNa.Web.Services.Auth;

/// <summary>
/// Asks the model on this computer whether a text could be a person's name. It never stops anybody: its "no" only makes the page ask kindly, and marks the account for the super admin.
/// The question starts when the person leaves the name step. The answer waits here (in memory, for an hour) until the account is made. After 4 seconds without an answer there is none.
/// </summary>
public interface INameChecks
{
    /// <summary>True when somebody should look at this name. False: it is fine, or nobody could say.</summary>
    Task<bool> LooksOddAsync(string name);
}

public sealed class NameChecks(IServiceScopeFactory scopes, IMemoryCache memory) : INameChecks
{
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(4);

    public async Task<bool> LooksOddAsync(string name)
    {
        var key = ("name-check", name);
        if (!memory.TryGetValue(key, out Task<bool?>? answer) || answer is null)
            _ = memory.Set(key, answer = AskAsync(name), TimeSpan.FromHours(1));
        var isName = await answer;
        // Nobody could say: that is kept only until this sign up is done, so making the account does not wait a second time.
        if (isName is null) _ = memory.Set(key, answer, TimeSpan.FromMinutes(5));
        return isName is false;
    }

    // Its own scope: the page that asked may be gone before the answer comes.
    private async Task<bool?> AskAsync(string name)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAiClient>().CheckNameAsync(new AiNameRequest(name)) is { } answer ? answer.IsName : null;
    }
}
