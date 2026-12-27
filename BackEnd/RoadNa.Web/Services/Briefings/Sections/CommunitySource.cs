using RoadNa.Web.Services.Community;

namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>Community: closed votes that wait for the municipality's decision, and votes that are still open (their results stay secret).</summary>
public sealed class CommunitySource(IProposalBoardService board) : IBriefingSource
{
    public string Key => BriefingSections.Community;

    public async Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now)
    {
        // A cancelled vote has no result and waits for nothing, so it is not part of any figure or sentence.
        var cards = (await board.GetBoardAsync(null)).Where(c => c.State != ProposalState.Cancelled).ToList();
        if (cards.Count == 0) return BriefingFigures.None(BriefingSections.Community);

        var waiting = cards.Where(c => c.State == ProposalState.Closed).OrderBy(c => c.ClosesAt).ToList();
        var open = cards.Where(c => c.State == ProposalState.Open).OrderBy(c => c.ClosesAt).ToList();
        var decided = cards.Count(c => c.State == ProposalState.Decided);
        var facts = new List<BriefingFact>();
        foreach (var (p, i) in waiting.Take(3).Select((p, i) => (p, i + 1)))
        {
            var since = now - p.ClosesAt;
            var votes = p.TotalVotes ?? 0;
            var first = p.Choices.MaxBy(c => c.Votes ?? 0);
            var result = votes == 0 || first is null ? "nobody voted"
                : p.Choices.Count(c => c.Votes == first.Votes) > 1 ? $"{Say.Count(votes, "vote", "votes")}, no clear winner"
                : $"{Say.Count(votes, "vote", "votes")}, {Say.Percent(first.Votes ?? 0, votes)}% for {Say.Title(first.Label)}";
            facts.Add(new($"C{i}", since.TotalDays >= 7 ? BriefingLevel.Urgent : BriefingLevel.Watch,
                $"The vote on {Say.Title(p.Question)} closed {Say.Ago(since)} ago ({result}) and residents still wait for the decision.", $"Decide on {Say.Title(p.Question)} and publish the answer", [StepKey.Of(StepKey.Decide, p.Id)]));
        }
        if (waiting.Count == 0) facts.Add(new("C5", BriefingLevel.Good, "Every closed vote has a published decision."));
        if (open.FirstOrDefault() is { } next)
            facts.Add(new("C6", BriefingLevel.Info, $"{Say.Count(open.Count, "vote is", "votes are")} open, the first to close is {Say.Title(next.Question)} on {Say.Date(next.ClosesAt)}."));

        var shown = waiting.FirstOrDefault(p => p.TotalVotes > 0);
        return new(BriefingSections.Community, facts,
            [new("Waiting for a decision", waiting.Count.ToString(), waiting.Count > 0 ? BriefingLevel.Watch : BriefingLevel.Good, Better: BriefingMetric.Lower), new("Votes open", open.Count.ToString()), new("Decided", decided.ToString())],
            shown is null ? "" : $"How residents voted: {shown.Question}",
            shown is null ? [] : shown.Choices.Select(c => new BriefingBar(c.Label, Say.Percent(c.Votes ?? 0, shown.TotalVotes!.Value), Say.Count(c.Votes ?? 0, "vote", "votes"))).ToList())
        { Steps = waiting.ToDictionary(p => StepKey.Of(StepKey.Decide, p.Id), _ => (string?)null) };
    }
}
