using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace RoadNa.Web.Repositories;

/// <summary>
/// Names are found the way the dropdowns find them (js/select.js): "Al-Husn" by "husn", "al husn" or "alhusn", and in Arabic
/// the forms of alef are one letter. The database does it: <see cref="Folded"/> becomes a chain of REPLACE in the query,
/// so it needs no column, function or migration.
/// </summary>
public static class NameSearch
{
    // Dashes, spaces and apostrophes go; the forms of alef become one.
    private static readonly (string From, string To)[] Changes =
    [
        ("-", ""), ("‐", ""), ("–", ""), ("—", ""), ("_", ""), (" ", ""), ("'", ""), ("’", ""),
        ("أ", "ا"), ("إ", "ا"), ("آ", "ا"), ("ٱ", "ا"),
    ];

    /// <summary>A stored name as it is compared. Only for use inside a database query.</summary>
    public static string Folded(string? text) => throw new InvalidOperationException("Only inside a database query.");

    /// <summary>The same rule for a short list that is already in memory: every word is in one of the names.</summary>
    public static bool Matches(string words, params string?[] names)
    {
        var folded = names.Select(name => Changes.Aggregate(name ?? "", (text, change) => text.Replace(change.From, change.To))).ToList();
        return Parts(words).All(part => folded.Any(name => name.Contains(part, StringComparison.OrdinalIgnoreCase)));
    }

    public static void Register(ModelBuilder model)
    {
        var method = typeof(NameSearch).GetMethod(nameof(Folded), BindingFlags.Public | BindingFlags.Static)!;
        model.HasDbFunction(method).HasTranslation(arguments => Changes.Aggregate(arguments[0], (text, change) =>
            new SqlFunctionExpression("REPLACE", [text, Literal(change.From), Literal(change.To)],
                nullable: true, argumentsPropagateNullability: [true, false, false], typeof(string), arguments[0].TypeMapping)));
    }

    private static SqlFragmentExpression Literal(string value) => new($"N'{value.Replace("'", "''")}'");

    /// <summary>The words to look for, folded like the names, without "Al" before a name.</summary>
    public static IReadOnlyList<string> Parts(string words)
    {
        var parts = words.Split([' ', '-', '‐', '–', '—', '_'], StringSplitOptions.RemoveEmptyEntries)
            .Select(part => Changes.Aggregate(part, (text, change) => text.Replace(change.From, change.To)))
            .Where(part => part.Length > 0).ToList();
        return parts.Where((part, i) => i == parts.Count - 1
            || !(part.Equals("al", StringComparison.OrdinalIgnoreCase) || part.Equals("el", StringComparison.OrdinalIgnoreCase))).ToList();
    }

    /// <summary>
    /// The rows that the words find: <paramref name="code"/> matches them exactly as typed (a number or an email), or every
    /// word is in one of the names that <paramref name="named"/> looks at.
    /// </summary>
    public static IQueryable<T> WhereFound<T>(this IQueryable<T> rows, string words,
        Expression<Func<T, bool>>? code, Func<string, Expression<Func<T, bool>>> named, int most = 8)
    {
        Expression<Func<T, bool>>? found = null;
        foreach (var part in Parts(words).Take(most)) found = Join(found, named(part), Expression.AndAlso);
        if (code is not null) found = Join(found, code, Expression.OrElse);
        return found is null ? rows : rows.Where(found);
    }

    private static Expression<Func<T, bool>> Join<T>(Expression<Func<T, bool>>? left, Expression<Func<T, bool>> right,
        Func<Expression, Expression, BinaryExpression> both)
    {
        if (left is null) return right;
        var body = new Swap(right.Parameters[0], left.Parameters[0]).Visit(right.Body);
        return Expression.Lambda<Func<T, bool>>(both(left.Body, body), left.Parameters);
    }

    private sealed class Swap(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
