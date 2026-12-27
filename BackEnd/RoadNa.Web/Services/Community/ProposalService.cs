using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Community;

public enum ProposalState { Open, Closed, Decided, Cancelled }

public sealed record NewProposal(string Question, string? Details, DateTime ClosesAt, IReadOnlyList<string> Options, int? AreaId = null, string? PhotoUrl = null);
public sealed record OptionResult(int OptionId, string Label, int Votes);
public sealed record ProposalResults(int ProposalId, int TotalVotes, IReadOnlyList<OptionResult> Options);
/// <summary>A resident's own vote, and the first moment it can be changed.</summary>
public sealed record MyVote(int OptionId, DateTime NextChangeAt);

/// <summary>The community flow: the city asks, residents vote, the city reads the result and decides.</summary>
public interface IProposalService
{
    Task<Result<Proposal>> PublishAsync(int managerId, NewProposal request);
    /// <summary>Puts another picture on an open vote, or (null) none. The question, the answers and the votes stay. The value is the old picture.</summary>
    Task<Result<string?>> SetPictureAsync(int proposalId, int managerId, string? photoUrl);
    /// <summary>One vote per account. It can be changed before the end, at most once every 24 hours. The value says when it can be changed again.</summary>
    Task<Result<string>> VoteAsync(int proposalId, int userId, int optionId);
    /// <summary>Stops an open vote for good, with a reason that residents read (Statuses.ProposalEndKind). Early: the results count and the city decides. Cancelled: no result and no decision.
    /// Only a manager of that city, also when somebody else published it.</summary>
    Task<Result> EndAsync(int proposalId, int managerId, string kind, string reason);
    /// <summary>Counts are only shown after voting has closed, and never for a cancelled vote.</summary>
    Task<Result<ProposalResults>> GetResultsAsync(int proposalId);
    Task<Result> DecideAsync(int proposalId, int managerId, string choice, string message);
    Task<ProposalState?> GetStateAsync(int proposalId);
    Task<List<Proposal>> ListAsync(ProposalState state);
    Task<MyVote?> GetMyVoteAsync(int proposalId, int userId);
    Task<ProposalDecision?> GetDecisionAsync(int proposalId);
    Task<ProposalEnd?> GetEndAsync(int proposalId);
}

public sealed class ProposalService(
    IProposalRepository proposals,
    IRepository<AppUser> users,
    IRepository<Area> areas,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock, ICurrentUser current) : IProposalService
{
    public async Task<Result<Proposal>> PublishAsync(int managerId, NewProposal request)
    {
        var manager = await users.FindAsync(managerId);
        if (CityManagers.CityOf(manager, current.MunicipalityId) is not int cityId) return Result<Proposal>.Fail("Only a city manager can publish a proposal.");

        var question = request.Question.Trim();
        var labels = request.Options.Select(o => o.Trim()).ToList();
        var now = clock.GetUtcNow().UtcDateTime;
        if (question.Length is < 5 or > 200) return Result<Proposal>.Fail("The question must be 5 to 200 characters.");
        if (request.Details is { Length: > 1000 }) return Result<Proposal>.Fail("The details are too long (up to 1000 characters).");
        if (labels.Count is < 2 or > 4) return Result<Proposal>.Fail("Give two to four answers.");
        if (labels.Any(l => l.Length is 0 or > 100) || labels.Distinct(StringComparer.OrdinalIgnoreCase).Count() != labels.Count)
            return Result<Proposal>.Fail("Each answer must be different and up to 100 characters.");
        if (request.ClosesAt <= now || request.ClosesAt > now.AddYears(1)) return Result<Proposal>.Fail("Voting must close in the future, within a year.");
        if (request.AreaId is int areaId && (await areas.FindAsync(areaId))?.MunicipalityId != cityId) return Result<Proposal>.Fail("That area does not belong to your city.");

        var proposal = new Proposal
        {
            MunicipalityId = cityId, AreaId = request.AreaId, CreatedById = managerId, Question = question,
            Details = request.Details?.Trim(), ClosesAt = request.ClosesAt, PhotoUrl = request.PhotoUrl, CreatedAt = now,
        };
        proposals.Add(proposal);
        for (var i = 0; i < labels.Count; i++)
            proposals.AddOption(new ProposalOption { Proposal = proposal, Label = labels[i], SortOrder = (byte)i });
        await unitOfWork.SaveChangesAsync();
        return Result<Proposal>.Ok(proposal);
    }

    public async Task<Result<string?>> SetPictureAsync(int proposalId, int managerId, string? photoUrl)
    {
        var proposal = await proposals.FindAsync(proposalId);
        if (proposal is null) return Result<string?>.Fail("Proposal not found.");
        if (!CityManagers.Manages(await users.FindAsync(managerId), proposal.MunicipalityId)) return Result<string?>.Fail("Only the manager of this city can change the picture.");
        if (await StateOfAsync(proposal) != ProposalState.Open) return Result<string?>.Fail("Voting has closed, so the picture stays.");
        var old = proposal.PhotoUrl;
        proposal.PhotoUrl = photoUrl;
        await unitOfWork.SaveChangesAsync();
        return Result<string?>.Ok(old);
    }

    // Voting, ending and deciding wait for each other, so a vote and a cancel cannot happen at the same moment.
    private async Task<Result<T>> OneAtATimeAsync<T>(int proposalId, Func<Task<Result<T>>> work)
    {
        try { return await unitOfWork.LockedAsync($"proposal-{proposalId}", work); }
        catch (BusyException) { return Result<T>.Fail("Many people are voting right now. Try again in a moment."); }
    }

    public Task<Result<string>> VoteAsync(int proposalId, int userId, int optionId) => OneAtATimeAsync(proposalId, async () =>
    {
        var proposal = await proposals.FindAsync(proposalId);
        var user = await users.FindAsync(userId);
        if (proposal is null || user is null) return Result<string>.Fail("Proposal not found.");
        if (user.Role != Statuses.AppUserRole.Resident || user.MunicipalityId != proposal.MunicipalityId) return Result<string>.Fail("Only residents of this city can vote.");
        var now = clock.GetUtcNow().UtcDateTime;
        if (await IsCancelledAsync(proposalId)) return Result<string>.Fail("This vote was cancelled.");
        if (now >= proposal.ClosesAt) return Result<string>.Fail("Voting has closed.");
        if (!(await proposals.ListOptionsAsync(proposalId)).Any(o => o.Id == optionId)) return Result<string>.Fail("Pick one of the answers.");

        var vote = await proposals.FindVoteAsync(proposalId, userId);
        if (vote is null)
            proposals.AddVote(vote = new ProposalVote { ProposalId = proposalId, UserId = userId, OptionId = optionId, VotedAt = now, CityFoundBy = user.CityFoundBy });
        else if (vote.OptionId != optionId)   // the same answer again changes nothing, and the 24 hours do not start again
        {
            var next = VoteRules.NextChange(vote);
            if (now < next) return Result<string>.Fail(VoteRules.After(next, proposal.ClosesAt, now));
            vote.OptionId = optionId;
            vote.ChangedAt = now;
            vote.CityFoundBy = user.CityFoundBy;
        }
        await unitOfWork.SaveChangesAsync();
        return Result<string>.Ok(VoteRules.After(VoteRules.NextChange(vote), proposal.ClosesAt, now));
    });

    public async Task<Result> EndAsync(int proposalId, int managerId, string kind, string reason) => await OneAtATimeAsync<bool>(proposalId, async () =>
    {
        var proposal = await proposals.FindAsync(proposalId);
        var manager = await users.FindAsync(managerId);
        if (proposal is null || manager is null) return Result<bool>.Fail("Proposal not found.");
        // Not CityManagers.Manages: that lets the super admin in too, and this belongs to the city alone.
        if (manager.Role != Statuses.AppUserRole.Manager || manager.MunicipalityId != proposal.MunicipalityId || !manager.IsActive)
            return Result<bool>.Fail("Only the manager of this city can end or cancel a vote.");
        if (!Statuses.ProposalEndKind.All.Contains(kind)) return Result<bool>.Fail("Choose to end the vote early or to cancel it.");
        switch (await StateOfAsync(proposal))
        {
            case ProposalState.Cancelled: return Result<bool>.Fail("This vote is already cancelled.");
            case ProposalState.Decided: return Result<bool>.Fail("This vote already has a decision.");
            case ProposalState.Closed: return Result<bool>.Fail("Voting has closed. Answer with a decision instead.");
        }
        reason = reason.Trim();
        if (reason.Length is < 5 or > 600) return Result<bool>.Fail("Write the reason for residents (5 to 600 characters).");

        var now = clock.GetUtcNow().UtcDateTime;
        proposals.AddEnd(new ProposalEnd { ProposalId = proposalId, Kind = kind, Reason = reason, EndedById = managerId, EndedAt = now, FirstClosesAt = proposal.ClosesAt });
        var early = kind == Statuses.ProposalEndKind.Early;
        if (early) proposal.ClosesAt = now;
        var message = Short(early
            ? $"Voting on \"{proposal.Question}\" ended early. The reason: {reason}"
            : $"The vote \"{proposal.Question}\" was cancelled, so it has no result. The reason: {reason}");
        foreach (var voterId in await proposals.ListVoterIdsAsync(proposalId))
            notifications.Send(voterId, null, early ? NotificationKinds.VoteEndedEarly : NotificationKinds.VoteCancelled, message);
        await unitOfWork.SaveChangesAsync();
        return Result<bool>.Ok(true);
    });

    // A message holds 300 characters. A longer reason stops after a whole word and says where the rest is.
    private static string Short(string message)
    {
        const string more = "... Read all of it on the votes page.";
        if (message.Length <= 300) return message;
        var cut = message[..(300 - more.Length)];
        return (cut.LastIndexOf(' ') is > 0 and var space ? cut[..space] : cut) + more;
    }

    public async Task<Result<ProposalResults>> GetResultsAsync(int proposalId)
    {
        var proposal = await proposals.FindAsync(proposalId);
        if (proposal is null) return Result<ProposalResults>.Fail("Proposal not found.");
        if (await IsCancelledAsync(proposalId)) return Result<ProposalResults>.Fail("This vote was cancelled, so it has no result.");
        if (clock.GetUtcNow().UtcDateTime < proposal.ClosesAt) return Result<ProposalResults>.Fail("The results are shown after voting closes.");

        var counts = await proposals.CountVotesAsync(proposalId);
        var options = (await proposals.ListOptionsAsync(proposalId))
            .Select(o => new OptionResult(o.Id, o.Label, counts.GetValueOrDefault(o.Id))).ToList();
        return Result<ProposalResults>.Ok(new ProposalResults(proposalId, options.Sum(o => o.Votes), options));
    }

    public async Task<Result> DecideAsync(int proposalId, int managerId, string choice, string message) => await OneAtATimeAsync<bool>(proposalId, async () =>
    {
        var proposal = await proposals.FindAsync(proposalId);
        var manager = await users.FindAsync(managerId);
        if (proposal is null || manager is null) return Result<bool>.Fail("Proposal not found.");
        if (!CityManagers.Manages(manager, proposal.MunicipalityId)) return Result<bool>.Fail("Only the manager of this city can decide.");
        if (await IsCancelledAsync(proposalId)) return Result<bool>.Fail("This vote was cancelled, so there is nothing to decide.");
        if (clock.GetUtcNow().UtcDateTime < proposal.ClosesAt) return Result<bool>.Fail("Wait until voting has closed.");
        if (await proposals.FindDecisionAsync(proposalId) is not null) return Result<bool>.Fail("This proposal already has a decision.");
        if (!Statuses.ProposalDecisionChoice.All.Contains(choice)) return Result<bool>.Fail("Choose one of the listed decisions.");
        message = message.Trim();
        if (message.Length is < 5 or > 600) return Result<bool>.Fail("Write the message for the voters (5 to 600 characters).");

        proposals.AddDecision(new ProposalDecision { ProposalId = proposalId, DecidedById = managerId, Choice = choice, Message = message, DecidedAt = clock.GetUtcNow().UtcDateTime });
        foreach (var voterId in await proposals.ListVoterIdsAsync(proposalId))
            notifications.Send(voterId, null, NotificationKinds.ProposalDecided, $"The city decided on \"{proposal.Question}\": {message}");
        await unitOfWork.SaveChangesAsync();
        return Result<bool>.Ok(true);
    });

    public async Task<ProposalState?> GetStateAsync(int proposalId)
    {
        var proposal = await proposals.FindAsync(proposalId);
        return proposal is null ? null : await StateOfAsync(proposal);
    }

    public async Task<List<Proposal>> ListAsync(ProposalState state)
    {
        var all = (await proposals.ListAsync()).OrderByDescending(p => p.CreatedAt).ToList();
        var decided = await proposals.ListDecidedIdsAsync(all.Select(p => p.Id));
        var cancelled = await proposals.ListCancelledIdsAsync();
        var now = clock.GetUtcNow().UtcDateTime;
        return all.Where(p => StateOf(p, decided.Contains(p.Id), cancelled.Contains(p.Id), now) == state).ToList();
    }

    public async Task<MyVote?> GetMyVoteAsync(int proposalId, int userId) =>
        await proposals.FindVoteAsync(proposalId, userId) is { } vote ? new MyVote(vote.OptionId, VoteRules.NextChange(vote)) : null;

    public Task<ProposalDecision?> GetDecisionAsync(int proposalId) => proposals.FindDecisionAsync(proposalId);

    public Task<ProposalEnd?> GetEndAsync(int proposalId) => proposals.FindEndAsync(proposalId);

    private async Task<bool> IsCancelledAsync(int proposalId) => (await proposals.FindEndAsync(proposalId))?.Kind == Statuses.ProposalEndKind.Cancelled;

    private async Task<ProposalState> StateOfAsync(Proposal proposal) =>
        StateOf(proposal, await proposals.FindDecisionAsync(proposal.Id) is not null, await IsCancelledAsync(proposal.Id), clock.GetUtcNow().UtcDateTime);

    // The same rule as the vw_proposal_status view: decided, else cancelled, else closed once the date has passed, else open.
    private static ProposalState StateOf(Proposal proposal, bool decided, bool cancelled, DateTime now) =>
        decided ? ProposalState.Decided : cancelled ? ProposalState.Cancelled : now >= proposal.ClosesAt ? ProposalState.Closed : ProposalState.Open;
}
