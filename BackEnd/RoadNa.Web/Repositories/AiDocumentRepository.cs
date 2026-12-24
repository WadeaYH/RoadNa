using RoadNa.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

/// <summary>One line of the documents list. The text itself is left out (it can be long); <see cref="Characters"/> says how much there is.</summary>
public sealed record AiDocumentSummary(
    int Id, string Title, string? OriginalFileName, string? ContentType, long SizeBytes, int Characters,
    IReadOnlyList<int> CityIds, IReadOnlyList<string> CityNames, string Status, IReadOnlyList<string> Roles,
    string CreatedByName, string UpdatedByName, DateTime CreatedAt, DateTime UpdatedAt)
{
    /// <summary>An uploaded file (it has an original to download); false for text that was typed in.</summary>
    public bool HasFile => OriginalFileName is not null;
    /// <summary>No city chosen: every city's staff may read it.</summary>
    public bool AllCities => CityIds.Count == 0;
}

public interface IAiDocumentRepository : IRepository<AiDocument>
{
    /// <summary>One document with its roles and cities, ready to change.</summary>
    Task<AiDocument?> GetWithRolesAsync(int id);
    /// <summary>One page of the documents, newest change first, without their text.</summary>
    Task<Paged<AiDocumentSummary>> PageSummariesAsync(int page, int size);
    /// <summary>Every active document with its roles, cities and text: what the AI service gets.</summary>
    Task<List<AiDocument>> ListActiveWithRolesAsync();
}

public sealed class AiDocumentRepository(ApplicationDbContext db) : Repository<AiDocument>(db), IAiDocumentRepository
{
    public Task<AiDocument?> GetWithRolesAsync(int id) => Set.Include(d => d.Roles).Include(d => d.Cities).FirstOrDefaultAsync(d => d.Id == id);

    public async Task<Paged<AiDocumentSummary>> PageSummariesAsync(int page, int size)
    {
        var rows = await Set
            .OrderByDescending(d => d.UpdatedAt).ThenByDescending(d => d.Id)
            .Select(d => new
            {
                d.Id, d.Title, d.OriginalFileName, d.ContentType, d.SizeBytes, Characters = d.ExtractedText.Length,
                Cities = d.Cities.Select(c => new { c.MunicipalityId, c.Municipality.Name }).ToList(), d.Status,
                Roles = d.Roles.Select(r => r.Role).ToList(),
                CreatedBy = d.CreatedBy.FullName, UpdatedBy = d.UpdatedBy.FullName, d.CreatedAt, d.UpdatedAt,
            })
            .ToPagedAsync(page, size);
        return rows.With(rows.Items.Select(r => new AiDocumentSummary(
            r.Id, r.Title, r.OriginalFileName, r.ContentType, r.SizeBytes, r.Characters,
            r.Cities.OrderBy(c => c.Name).Select(c => c.MunicipalityId).ToList(), r.Cities.Select(c => c.Name).Order().ToList(), r.Status,
            r.Roles.OrderBy(role => Array.IndexOf(Infrastructure.Statuses.AiDocumentRoleRole.All, role)).ToList(),
            r.CreatedBy, r.UpdatedBy, r.CreatedAt, r.UpdatedAt)).ToList());
    }

    public Task<List<AiDocument>> ListActiveWithRolesAsync() =>
        Set.Include(d => d.Roles).Include(d => d.Cities).Where(d => d.Status == Infrastructure.Statuses.AiDocumentStatus.Active).OrderBy(d => d.Id).ToListAsync();
}
