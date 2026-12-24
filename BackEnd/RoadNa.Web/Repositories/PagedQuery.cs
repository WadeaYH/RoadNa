using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>The database does the paging: one query counts, one reads the page. The query must already have a fixed order.</summary>
public static class PagedQuery
{
    public static async Task<Paged<T>> ToPagedAsync<T>(this IQueryable<T> ordered, int page, int size)
    {
        var total = await ordered.CountAsync();
        page = Paging.Clamp(page, total, size);
        var items = total == 0 ? [] : await ordered.Skip((page - 1) * size).Take(size).ToListAsync();
        return new Paged<T>(items, total, page, size);
    }

    /// <summary>The words of a search box, trimmed and cut to a safe length; null when there is nothing to look for.</summary>
    public static string? Words(string? q) => string.IsNullOrWhiteSpace(q) ? null : q.Trim()[..Math.Min(q.Trim().Length, 80)];
}
