using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Figures;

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
    public async Task Dashboard_and_finance_summaries_come_back_as_text()
    {
        var dashboard = await Client().SummarizeAsync(new AiFiguresRequest(1, "dashboard",
            new CityFigures(5, 2, 7, 3, 40, 4, 87.5, 30.2, 1, 6)));
        Assert.False(string.IsNullOrWhiteSpace(dashboard?.Text));

        var finance = await Client().SummarizeAsync(new AiFiguresRequest(1, "finance",
            new { year = 2026, departments = new[] { new { departmentId = 1, name = "Roads", year = 2026, budget = 100000m, spent = 95000m } } }));
        Assert.Contains("Roads", finance?.Text);
    }

    [LiveFact]
    public async Task Chat_answers_staff_from_their_own_city_and_refuses_residents()
    {
        var staff = await Client().ChatAsync(new AiChatRequest(1, "reviewer", "How fast must a critical report get a crew on site?"));
        Assert.NotNull(staff);
        Assert.Contains("4 hours", staff.Text);

        Assert.Null(await Client().ChatAsync(new AiChatRequest(1, "resident", "How fast must a critical report get a crew on site?")));
    }

    [LiveFact]
    public async Task A_wrong_key_gives_null_so_the_plain_text_is_used()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AI_SERVICE_LIVE_KEY"))) return;   // service has no key check
        Assert.Null(await Client("wrong-key").ChatAsync(new AiChatRequest(1, "reviewer", "Anything at all?")));
    }
}
