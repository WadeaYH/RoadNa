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
    public async Task The_http_client_sends_the_key_and_reads_the_answer()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { text = "Hello [1]", sources = new[] { new { number = 1, title = "Rules", section = "Times", passage = "Four hours.", documentId = (int?)null, fileName = "rules.md" } } }) });
        var client = Client(handler, apiKey: "secret");

        var reply = await client.ChatAsync(new AiChatRequest(1, "manager", "Hi?", []));

        Assert.Equal("Hello [1]", reply!.Text);
        Assert.False(reply.LooksAtLists);   // this answer does not say it, as an AI service from before the live lists
        Assert.Equal(new AiChatPart(1, "Rules", "Times", "Four hours.", null, "rules.md"), reply.Sources!.Single());
        Assert.Equal("secret", handler.Seen!.Headers.GetValues("X-Api-Key").Single());
        Assert.Equal("http://ai.test/chat", handler.Seen.RequestUri!.ToString());
    }

    [Fact]
    public async Task The_http_client_returns_null_when_the_service_fails()
    {
        Assert.Null(await Client(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError))).ChatAsync(new AiChatRequest(1, "manager", "Hi?", [])));
        Assert.Null(await Client(new StubHandler(_ => throw new HttpRequestException("refused"))).ChatAsync(new AiChatRequest(1, "manager", "Hi?", [])));
        Assert.Null(await Client(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("not json", System.Text.Encoding.UTF8, "application/json") })).ChatAsync(new AiChatRequest(1, "manager", "Hi?", [])));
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

    [Theory]
    [InlineData("http://localhost:8000", "http://127.0.0.1:8000/check-name")]      // Windows would wait 2 seconds for ::1 on every call
    [InlineData("http://localhost:8000/", "http://127.0.0.1:8000/check-name")]
    [InlineData("https://ai.example.org/v1", "https://ai.example.org/v1/check-name")]
    public void The_service_on_this_computer_is_asked_without_a_wait(string setting, string address) =>
        Assert.Equal(address, new RoadNa.Web.Infrastructure.Options.AiServiceOptions { BaseUrl = setting }.Address("check-name").ToString());
}
