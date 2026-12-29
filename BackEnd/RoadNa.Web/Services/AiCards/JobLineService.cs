using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.AiCards;

/// <summary>
/// What is there at a job: one sentence for its crew, and the care words of the danger the AI saw. The sentence is written in the background after the
/// reviewer's cards (<see cref="ReportCardWorker"/>), so no page waits for it. It is saved as a card of the kind "crew" and written again only when the report or its photos change.
/// </summary>
public interface IJobLineService
{
    /// <summary>For each of these reports what its crew is told. Reads only what is saved.</summary>
    Task<Dictionary<int, JobAbout>> ListAsync(IReadOnlyCollection<Report> reports);
    /// <summary>The next report of an open job that has no sentence yet, or null.</summary>
    Task<int?> NextDueAsync(IReadOnlyCollection<int> except);
    /// <summary>Asks the AI and saves the answer.</summary>
    Task RunAsync(int reportId, CancellationToken cancel);
}

public sealed class JobLineService(
    IAiCardRepository cards,
    IReportRepository reports,
    IRepository<ReportPhoto> photos,
    IRepository<ReportFlag> flags,
    IRepository<Category> categories,
    IAiClient ai,
    IPhotoStorage storage,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IJobLineService
{
    private const int MaxLength = 160;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Dictionary<int, JobAbout>> ListAsync(IReadOnlyCollection<Report> asked)
    {
        if (asked.Count == 0) return [];
        var ids = asked.Select(r => r.Id).ToList();
        var saved = (await cards.ListForJobsAsync(ids)).ToLookup(c => c.ReportId!.Value);
        var ticked = (await cards.ListTicksAsync(ids)).ToLookup(t => t.ReportId, t => t.Flag);
        var kinds = (await categories.ListAsync()).ToDictionary(c => c.Id, c => c.Name);
        return asked.ToDictionary(r => r.Id, r =>
        {
            var seen = Seen(saved[r.Id]);
            var line = Current(saved[r.Id]) is { Result: Statuses.AiCardResult.Done } written ? written.Explanation : null;
            // The AI looked at another kind of problem than the report is about: then its danger gets the general words.
            var kind = seen?.CategoryId == r.CategoryId ? kinds.GetValueOrDefault(r.CategoryId) : null;
            return new JobAbout(string.IsNullOrEmpty(line) ? null : line, CareWords.ForDanger(seen?.Danger, kind), CareWords.ForTicks(ticked[r.Id]));
        });
    }

    public Task<int?> NextDueAsync(IReadOnlyCollection<int> except) => cards.NextJobDueAsync(Now, except);

    public async Task RunAsync(int reportId, CancellationToken cancel)
    {
        var started = Now;
        if (await reports.FindAsync(reportId) is not { } report) return;
        var before = await cards.ListForJobsAsync([reportId]);
        var seen = Seen(before);
        var kinds = await categories.ListAsync();
        var photoIds = seen?.PhotoIds;
        AiReportCheckReply? look = null;
        var noPhoto = false;
        if (seen is null || !IsForNow(seen, before))
        {
            // The reviewer's card was never finished (the AI was off that day), or the photos changed since: only then the photos are looked at here.
            var own = (await photos.ListAsync(p => p.ReportId == reportId)).OrderBy(p => p.Id).Take(ReportCards.Photos).ToList();
            var pictures = new List<byte[]>();
            foreach (var photo in own) if (await storage.ReadAsync(photo.Url, cancel) is { } bytes) pictures.Add(bytes);
            noPhoto = pictures.Count == 0;
            if (!noPhoto)
            {
                var ticked = (await flags.ListAsync(f => f.ReportId == reportId)).Select(f => f.Flag).ToList();
                var request = new AiReportCheckRequest(report.Title, report.Description, ticked, report.CategoryId, kinds.Select(c => new AiCategory(c.Id, c.Name, c.Keywords ?? "")).ToList(), pictures);
                look = ReportCards.Read(await ai.CheckReportAsync(request, cancel), kinds.Select(c => c.Id).ToList());
                photoIds = ReportPhotos.Seen(own.Select(p => p.Id));
            }
        }
        else look = new(seen.Shows!, seen.PhotoMatch!, seen.WordsClear!, seen.PhotoQuality!, seen.Danger!, seen.CategoryId, seen.Priority!, seen.Advice!, "", seen.Confidence, seen.Model ?? "", seen.Outside);

        // "Accept" stands for photos that are clear and belong to the words. Anything else is not sure enough for a sentence.
        var usable = look?.Advice == Statuses.AiCardAdvice.Accept;
        var reply = usable
            ? await ai.WriteJobLineAsync(new AiJobLineRequest(report.Title, report.Description, kinds.FirstOrDefault(k => k.Id == report.CategoryId)?.Name ?? "", look!.Shows ?? ""), cancel) : null;

        await unitOfWork.LockedAsync(ReportPhotos.Lock(reportId), async () =>
        {
            var now = await cards.ListForJobsAsync([reportId]);
            // The report changed while the AI was writing: this sentence is about something else now. The next round starts from the new report.
            if (now.Where(c => c.Kind == Statuses.AiCardKind.Report).Max(c => (int?)c.Id) != before.Where(c => c.Kind == Statuses.AiCardKind.Report).Max(c => (int?)c.Id)) return false;
            var card = Current(now) is { } open ? await cards.FindAsync(open.Id) : null;
            if (card is null) cards.Add(card = new AiCard { Kind = Statuses.AiCardKind.Crew, ReportId = reportId, MunicipalityId = report.MunicipalityId, AskedAt = started });
            if (look is not null)
            {
                (card.PhotoIds, card.Shows, card.Outside) = (photoIds, look.Shows, look.Outside);
                (card.PhotoMatch, card.WordsClear, card.PhotoQuality, card.Danger) = (look.Match, look.Words, look.Quality, look.Danger);
                (card.CategoryId, card.Priority, card.Advice, card.Confidence) = (look.CategoryId, look.Priority, look.Advice, (byte?)look.Confidence);
            }
            if (reply is not null || noPhoto || (look is not null && !usable))
            {
                var line = Read(reply);
                (card.FinishedAt, card.NextTryAt, card.Explanation) = (Now, null, line);
                card.Result = line is null ? Statuses.AiCardResult.Failed : Statuses.AiCardResult.Done;
            }
            else
            {
                // The AI is off or older than this page. It is asked again as long as the job is open, less and less often.
                card.Tries++;
                card.NextTryAt = Now.AddMinutes(card.Tries >= ReportCards.MaxTries ? 60 : Math.Min((int)card.Tries, 10));
            }
            await unitOfWork.SaveChangesAsync();
            return true;
        });
    }

    /// <summary>The service checked the sentence already; this only holds back what must never be on the page.</summary>
    private static string? Read(AiJobLineReply? reply) =>
        reply?.Line?.Trim() is { Length: > 0 and <= MaxLength } line && !line.Any(char.IsDigit) ? line : null;

    /// <summary>The newest look at the photos that was finished, by the reviewer's card or for the crew.</summary>
    private static AiCard? Seen(IEnumerable<AiCard> all) => all.Where(c => c.Shows is not null && c.Danger is not null).MaxBy(c => c.Id);

    /// <summary>The crew's card about the report as it is now: every change of a report starts a new card for the reviewer, so an older one is about something else.</summary>
    private static AiCard? Current(IEnumerable<AiCard> all)
    {
        var list = all.ToList();
        return list.Where(c => c.Kind == Statuses.AiCardKind.Crew).MaxBy(c => c.Id) is { } crew && IsForNow(crew, list) ? crew : null;
    }

    private static bool IsForNow(AiCard card, IEnumerable<AiCard> all) => !all.Any(c => c.Kind == Statuses.AiCardKind.Report && c.Id > card.Id);
}
