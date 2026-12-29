using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Services.AiCards;

/// <summary>
/// The AI card of a new report: what the photos show, whether they fit the words, and what the reviewer can do next.
/// It is written in the background (<see cref="ReportCardWorker"/>), so nobody waits for it, and it changes nothing: the reviewer decides.
/// </summary>
public interface IReportCardService
{
    /// <summary>A new report. The caller saves and then calls <see cref="IReportCardQueue.Wake"/>.</summary>
    void Start(Report report);
    /// <summary>The resident changed the photos or the words: the card is about something else now. The caller saves.</summary>
    Task ChangedAsync(Report report);
    /// <summary>The reviewer asks for a card, or for a new one.</summary>
    Task<Result> AgainAsync(int reportId);
    /// <summary>Null when there is no such report in this city.</summary>
    Task<ReportCard?> GetAsync(int reportId);
    /// <summary>Asks the AI and saves the answer. Runs in the background.</summary>
    Task RunAsync(int cardId, CancellationToken cancel);
}

public sealed class ReportCardService(
    IAiCardRepository cards,
    IReportRepository reports,
    IRepository<ReportPhoto> photos,
    IRepository<ReportFlag> flags,
    IRepository<Category> categories,
    IAiClient ai,
    IPhotoStorage storage,
    IReportCardQueue queue,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IReportCardService
{
    // A resident often changes two things one after the other; the AI looks once, after the last one.
    private static readonly TimeSpan AfterChange = TimeSpan.FromSeconds(30);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public void Start(Report report) => cards.Add(NewCard(report));

    public async Task ChangedAsync(Report report)
    {
        foreach (var old in await cards.ListOpenAsync(report.Id)) Finish(old, Statuses.AiCardResult.Stopped);
        var next = NewCard(report);
        if (await cards.CountOfReportAsync(report.Id) >= ReportCards.PerReport) Finish(next, Statuses.AiCardResult.Stopped);   // the reviewer can still ask
        else next.NextTryAt = Now + AfterChange;
        cards.Add(next);
    }

    public async Task<Result> AgainAsync(int reportId)
    {
        Result result;
        try
        {
            result = await unitOfWork.LockedAsync(ReportPhotos.Lock(reportId), async () =>
            {
                if (await reports.FindAsync(reportId) is not { } report) return Result.Fail("Report not found.");
                if (report.Stage is not (Statuses.ReportStage.Review or Statuses.ReportStage.Waiting)) return Result.Fail("This report was decided already.");
                var waiting = await cards.ListOpenAsync(reportId);
                if (waiting.Any(c => c.Tries == 0)) return Result.Fail("RoadNa AI is looking at it already.");
                // The AI did not answer before, and the next try can be minutes away: now it is asked at once.
                if (waiting.Count > 0) foreach (var late in waiting) (late.Tries, late.NextTryAt) = (0, null);
                else cards.Add(NewCard(report));
                await unitOfWork.SaveChangesAsync();
                return Result.Ok();
            });
        }
        catch (BusyException) { return Result.Fail("Please try again in a moment."); }
        if (result.Succeeded) queue.Wake();
        return result;
    }

    public async Task<ReportCard?> GetAsync(int reportId)
    {
        if (await reports.FindAsync(reportId) is not { } report) return null;
        return ReportCards.Show(await cards.ReadLatestAsync(reportId), report, (await categories.ListAsync()).ToDictionary(c => c.Id, c => c.Name), Now);
    }

    public async Task RunAsync(int cardId, CancellationToken cancel)
    {
        if (await cards.OpenReportCardAsync(cardId, toRead: true) is not { Report: { } report }) return;
        var seen = (await photos.ListAsync(p => p.ReportId == report.Id)).OrderBy(p => p.Id).Take(ReportCards.Photos).ToList();
        var pictures = new List<byte[]>();
        foreach (var photo in seen) if (await storage.ReadAsync(photo.Url, cancel) is { } bytes) pictures.Add(bytes);

        AiReportCheckReply? answer = null;
        if (pictures.Count > 0)
        {
            var kinds = await categories.ListAsync();
            var ticked = (await flags.ListAsync(f => f.ReportId == report.Id)).Select(f => f.Flag).ToList();
            // No name, no phone number, no address and no place on the map: the AI gets the words, the warnings and the photos.
            var request = new AiReportCheckRequest(report.Title, report.Description, ticked, report.CategoryId, kinds.Select(c => new AiCategory(c.Id, c.Name, c.Keywords ?? "")).ToList(), pictures);
            answer = ReportCards.Read(await ai.CheckReportAsync(request, cancel), kinds.Select(c => c.Id).ToList());
        }

        await unitOfWork.LockedAsync(ReportPhotos.Lock(report.Id), async () =>
        {
            // Changed or decided while the AI was looking: this answer is about something else now.
            if (await cards.OpenReportCardAsync(cardId, toRead: false) is not { } card) return false;
            if (answer is not null) Fill(card, answer, ReportPhotos.Seen(seen.Select(p => p.Id)));
            // A photo that is gone from the disk does not come back by waiting.
            else if (pictures.Count == 0 || ++card.Tries >= ReportCards.MaxTries) Finish(card, Statuses.AiCardResult.Failed);
            else card.NextTryAt = Now.AddMinutes(Math.Min((int)card.Tries, 10));
            await unitOfWork.SaveChangesAsync();
            return true;
        });
    }

    private AiCard NewCard(Report report) => new() { Kind = Statuses.AiCardKind.Report, Report = report, MunicipalityId = report.MunicipalityId, AskedAt = Now };

    private void Fill(AiCard card, AiReportCheckReply answer, string photoIds)
    {
        Finish(card, Statuses.AiCardResult.Done);
        (card.PhotoIds, card.Shows, card.Explanation, card.Model, card.Outside) = (photoIds, answer.Shows, answer.Explanation, answer.Model, answer.Outside);
        (card.PhotoMatch, card.WordsClear, card.PhotoQuality, card.Danger) = (answer.Match, answer.Words, answer.Quality, answer.Danger);
        (card.CategoryId, card.Priority, card.Advice, card.Confidence) = (answer.CategoryId, answer.Priority, answer.Advice, (byte)answer.Confidence!.Value);
    }

    private void Finish(AiCard card, string result) => (card.FinishedAt, card.Result, card.NextTryAt) = (Now, result, null);
}
