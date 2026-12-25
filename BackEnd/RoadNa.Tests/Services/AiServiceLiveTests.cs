using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Ai;

namespace RoadNa.Tests.Services;

/// <summary>A fact that runs only when AI_SERVICE_LIVE_URL is set (a Python AI service is running there). Otherwise it is skipped.</summary>
public sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AI_SERVICE_LIVE_URL")))
            Skip = "Set AI_SERVICE_LIVE_URL (and AI_SERVICE_LIVE_KEY) to test against a running AIService.";
    }
}

/// <summary>
/// Calls the real Python service with the real <see cref="HttpAiClient"/>, to prove the JSON of both sides fits.
/// Run: AI_SERVICE_LIVE_URL=http://localhost:8000 AI_SERVICE_LIVE_KEY=... dotnet test --filter AiServiceLive
/// </summary>
public class AiServiceLiveTests
{
    private static HttpAiClient Client(string? key = null) => new(new HttpClient(), Options.Create(new AiServiceOptions
    {
        BaseUrl = Environment.GetEnvironmentVariable("AI_SERVICE_LIVE_URL")!,
        ApiKey = key ?? Environment.GetEnvironmentVariable("AI_SERVICE_LIVE_KEY") ?? "",
        TimeoutSeconds = 30
    }), NullLogger<HttpAiClient>.Instance);

    [LiveFact]
    public async Task Report_analysis_comes_back_in_the_agreed_shape()
    {
        var reply = await Client().AnalyzeReportAsync(new AiReportRequest("Deep pothole", "Right next to the school gate", ["school"],
            [new AiCategory(7, "Pothole", "pothole, hole"), new AiCategory(8, "Street light", "lamp, dark")]));

        Assert.NotNull(reply);
        Assert.Equal(7, reply.CategoryId);
        Assert.Contains(reply.Priority, new[] { "low", "medium", "high", "critical" });
        Assert.False(string.IsNullOrWhiteSpace(reply.Summary));
        Assert.True(reply.Summary!.Length <= 200);
    }

    [LiveFact]
    public async Task The_daily_analysis_comes_back_for_every_subject()
    {
        var reply = await Client().WriteBriefingAsync(new AiBriefingRequest("Test city", "22 December 2026",
        [
            new("deadlines", [new("D1", "urgent", "3 of 4 open jobs are past the deadline.", "Finish RN-2026-0005, or escalate it to the manager")]),
            new("money", [new("M1", "good", "Roads has used 35% of its 2026 budget: 7,000 JOD of 20,000 JOD.", null)]),
        ]));
        Assert.Equal(["deadlines", "money"], reply!.Sections.Keys.Order());
        Assert.Contains(reply.Actions, a => a.Facts.Contains("D1") && a.Urgency == "today");
    }

    [LiveFact]
    public async Task Chat_answers_staff_from_their_own_city_and_refuses_residents()
    {
        var staff = await Client().ChatAsync(new AiChatRequest(1, "reviewer", "How fast must a critical report get a crew on site?", []));
        Assert.NotNull(staff);
        Assert.Contains("1 hour", staff.Text);                  // data/1/response-times-irbid.md

        Assert.Null(await Client().ChatAsync(new AiChatRequest(1, "resident", "How fast must a critical report get a crew on site?", [])));
    }

    [LiveFact]
    public async Task A_wrong_key_gives_null_so_the_plain_text_is_used()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AI_SERVICE_LIVE_KEY"))) return;   // service has no key check
        Assert.Null(await Client("wrong-key").ChatAsync(new AiChatRequest(1, "reviewer", "Anything at all?", [])));
    }
}
