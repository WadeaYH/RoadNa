using Microsoft.AspNetCore.WebUtilities;

namespace RoadNa.Web.Infrastructure;

/// <summary>What the page bar needs to know about one page of a list.</summary>
public interface IPaged
{
    int Total { get; }
    int Page { get; }
    int Size { get; }
}

/// <summary>One page of a list. <see cref="Total"/> counts everything that fits the search and filters, not only this page.</summary>
public sealed record Paged<T>(IReadOnlyList<T> Items, int Total, int Page, int Size) : IPaged
{
    public Paged<TOut> With<TOut>(IReadOnlyList<TOut> items) => new(items, Total, Page, Size);
}

public static class Paging
{
    public const int Rows = 20, Cards = 12;

    public static int Pages(this IPaged p) => Math.Max(1, (p.Total + p.Size - 1) / p.Size);
    public static int From(this IPaged p) => p.Total == 0 ? 0 : (p.Page - 1) * p.Size + 1;
    public static int To(this IPaged p) => Math.Min(p.Total, p.Page * p.Size);

    /// <summary>A page number that does not exist opens the nearest one: below 1 the first, above the end the last.</summary>
    public static int Clamp(int page, int total, int size) => Math.Clamp(page, 1, Math.Max(1, (total + size - 1) / size));

    /// <summary>For a list that is already in memory and can never grow large (a city's crews or departments).</summary>
    public static Paged<T> Of<T>(IReadOnlyCollection<T> all, int page, int size)
    {
        page = Clamp(page, all.Count, size);
        return new(all.Skip((page - 1) * size).Take(size).ToList(), all.Count, page, size);
    }
}

/// <summary>The links of a list's chips and tabs: the same address with one value changed, back on page 1.</summary>
public static class ListLinks
{
    public static string With(HttpRequest request, string name, string? value, params string[] pageParams)
    {
        var drop = pageParams.Append("page").Append(name).ToHashSet();
        var query = request.Query.Where(p => !drop.Contains(p.Key) && p.Value.ToString() != "").ToDictionary(p => p.Key, p => (string?)p.Value.ToString());
        if (!string.IsNullOrEmpty(value)) query[name] = value;
        return QueryHelpers.AddQueryString(request.Path, query);
    }
}

/// <summary>The model of the shared page bar (Views/Shared/_Pager.cshtml). <paramref name="Param"/> is the name in the address.</summary>
public sealed record PagerModel(IPaged List, string Label, string Param = "page");
