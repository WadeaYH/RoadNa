using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

/// <summary>The codes sent to emails before an account exists. Each change is one statement of its own, so two requests at once cannot get one try more.</summary>
public interface ISignUpCodeRepository
{
    /// <summary>The newest code of this email: the only one that counts.</summary>
    Task<SignUpCode?> NewestAsync(string email);
    Task<int> CountSinceAsync(string email, DateTime since);
    Task<SignUpCode> AddAsync(SignUpCode code);
    /// <summary>Its email could not be sent, so it never was.</summary>
    Task RemoveAsync(int id);
    /// <summary>Takes one of the tries. False: none was left.</summary>
    Task<bool> TakeTryAsync(int id, int most);
    Task ConfirmAsync(int id, DateTime now);
    /// <summary>False: an account was already made with it.</summary>
    Task<bool> UseAsync(int id, DateTime now);
    Task<int> RemoveOldAsync(DateTime before);
}

public sealed class SignUpCodeRepository(ApplicationDbContext db) : ISignUpCodeRepository
{
    public Task<SignUpCode?> NewestAsync(string email) =>
        db.SignUpCodes.AsNoTracking().Where(c => c.Email == email).OrderByDescending(c => c.SentAt).ThenByDescending(c => c.Id).FirstOrDefaultAsync();

    public Task<int> CountSinceAsync(string email, DateTime since) => db.SignUpCodes.CountAsync(c => c.Email == email && c.SentAt > since);

    public async Task<SignUpCode> AddAsync(SignUpCode code)
    {
        db.SignUpCodes.Add(code);
        await db.SaveChangesAsync();
        db.Entry(code).State = EntityState.Detached;
        return code;
    }

    public Task RemoveAsync(int id) => db.SignUpCodes.Where(c => c.Id == id).ExecuteDeleteAsync();

    public async Task<bool> TakeTryAsync(int id, int most) =>
        await db.SignUpCodes.Where(c => c.Id == id && c.Tries < most && c.ConfirmedAt == null).ExecuteUpdateAsync(c => c.SetProperty(x => x.Tries, x => (byte)(x.Tries + 1))) > 0;

    public Task ConfirmAsync(int id, DateTime now) =>
        db.SignUpCodes.Where(c => c.Id == id && c.ConfirmedAt == null).ExecuteUpdateAsync(c => c.SetProperty(x => x.ConfirmedAt, now));

    public async Task<bool> UseAsync(int id, DateTime now) =>
        await db.SignUpCodes.Where(c => c.Id == id && c.UsedAt == null).ExecuteUpdateAsync(c => c.SetProperty(x => x.UsedAt, now)) > 0;

    public Task<int> RemoveOldAsync(DateTime before) => db.SignUpCodes.Where(c => c.SentAt < before).ExecuteDeleteAsync();
}
