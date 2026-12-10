using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Tests.Services;

public class AiTests : ServiceTest
{
    [Fact]
    public async Task The_analyzer_uses_the_ai_answer_when_it_makes_sense()
    {
        var w = await SetUpWorldAsync();
        Ai.Report = new AiReportReply(w.Category.Id, Statuses.ReportPriority.Critical, "Deep hole next to a school gate");

        var result = await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m));

        Assert.True(result.Succeeded, result.Error);
        await using var db = Fresh();
        var report = await db.Reports.SingleAsync(r => r.Id == result.Value.Id);
        Assert.Equal(w.Category.Id, report.CategoryId);
        Assert.Equal(Statuses.ReportPriority.Critical, report.Priority);
    }

    [Fact]
    public async Task The_analyzer_ignores_a_made_up_category_and_priority()
    {
        var w = await SetUpWorldAsync();
        Ai.Report = new AiReportReply(999999, "super-urgent", null);

        var result = await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id));

        Assert.True(result.Succeeded, result.Error);
        await using var db = Fresh();
        var report = await db.Reports.SingleAsync(r => r.Id == result.Value.Id);
        Assert.Equal(w.Category.Id, report.CategoryId);
        Assert.Equal(Statuses.ReportPriority.Low, report.Priority);
    }

    [Fact]
    public async Task Residents_get_no_ai_helper_but_staff_do()
    {
        var w = await SetUpWorldAsync();
        Ai.Text = new AiTextReply("Three crews are free.");
        var assistant = Get<IAiAssistantService>();

        Assert.False((await assistant.AskAsync(w.Resident.Id, "How many crews are free?")).Succeeded);
        var staff = await assistant.AskAsync(w.Reviewer.Id, "How many crews are free?");

        Assert.True(staff.Succeeded, staff.Error);
        Assert.Equal("Three crews are free.", staff.Value.Text);
        // role and city come from the account, not from the caller
        Assert.Equal(Statuses.AppUserRole.Reviewer, Ai.LastChat!.Role);
        Assert.Equal(w.City.Id, Ai.LastChat.MunicipalityId);
    }

    [Fact]
    public async Task Chat_says_so_when_the_service_is_off_and_refuses_empty_questions()
    {
        var w = await SetUpWorldAsync();
        var assistant = Get<IAiAssistantService>();

        Assert.False((await assistant.AskAsync(w.Manager.Id, "  ")).Succeeded);
        var off = await assistant.AskAsync(w.Manager.Id, "Which area has most reports?");
        Assert.False(off.Succeeded);
        Assert.Contains("not available", off.Error);
    }

    [Fact]
    public async Task The_dashboard_summary_falls_back_to_plain_text()
    {
        var w = await SetUpWorldAsync();
        await AssignedJobAsync(w);

        var plain = await Get<IAiAssistantService>().SummarizeDashboardAsync(w.Manager.Id);

        Assert.True(plain.Succeeded, plain.Error);
        Assert.False(plain.Value.FromAi);
        Assert.Contains("crews are free", plain.Value.Text);

        Ai.Text = new AiTextReply("One job is in the queue.");
        var smart = await Get<IAiAssistantService>().SummarizeDashboardAsync(w.Manager.Id);
        Assert.True(smart.Value.FromAi);
    }

    [Fact]
    public async Task Finance_analysis_is_for_managers_only()
    {
        var w = await SetUpWorldAsync();
        var assistant = Get<IAiAssistantService>();

        Assert.False((await assistant.AnalyzeFinanceAsync(w.Reviewer.Id, 2098)).Succeeded);
        var result = await assistant.AnalyzeFinanceAsync(w.Manager.Id, 2098);
        Assert.True(result.Succeeded, result.Error);
        Assert.Contains("No budget", result.Value.Text);
    }

    [Fact]
    public async Task The_http_client_sends_the_key_and_reads_the_answer()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { text = "Hello" }) });
        var client = Client(handler, apiKey: "secret");

        var reply = await client.ChatAsync(new AiChatRequest(1, "manager", "Hi?"));

        Assert.Equal("Hello", reply!.Text);
        Assert.Equal("secret", handler.Seen!.Headers.GetValues("X-Api-Key").Single());
        Assert.Equal("http://ai.test/chat", handler.Seen.RequestUri!.ToString());
    }

    [Fact]
    public async Task The_http_client_returns_null_when_the_service_fails()
    {
        Assert.Null(await Client(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError))).ChatAsync(new AiChatRequest(1, "manager", "Hi?")));
        Assert.Null(await Client(new StubHandler(_ => throw new HttpRequestException("refused"))).ChatAsync(new AiChatRequest(1, "manager", "Hi?")));
        Assert.Null(await Client(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("not json", System.Text.Encoding.UTF8, "application/json") })).ChatAsync(new AiChatRequest(1, "manager", "Hi?")));
    }

    private static HttpAiClient Client(StubHandler handler, string apiKey = "") =>
        new(new HttpClient(handler), Microsoft.Extensions.Options.Options.Create(new AiServiceOptions { BaseUrl = "http://ai.test", ApiKey = apiKey, TimeoutSeconds = 5 }), NullLogger<HttpAiClient>.Instance);

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public HttpRequestMessage? Seen { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Seen = request;
            return Task.FromResult(answer(request));
        }
    }
}
