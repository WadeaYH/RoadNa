using System.Globalization;
using System.Text.RegularExpressions;

namespace RoadNa.Web.Services.LiveRecords;

/// <summary>
/// Checks what the model wrote about live records: every number in it must stand in the records.
/// It cannot see that a right number stands beside the wrong thing, so the records are always one press away under the answer.
/// </summary>
public static partial class LiveNumbers
{
    // "one" and "واحد" are left out: "one of them" is not a count.
    private static readonly Dictionary<string, decimal> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zero"] = 0, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10,
        ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16, ["seventeen"] = 17, ["eighteen"] = 18,
        ["nineteen"] = 19, ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50, ["hundred"] = 100, ["dozen"] = 12, ["half"] = 50,
        ["صفر"] = 0, ["اثنان"] = 2, ["اثنين"] = 2, ["ثلاث"] = 3, ["ثلاثة"] = 3, ["أربع"] = 4, ["أربعة"] = 4, ["خمس"] = 5, ["خمسة"] = 5, ["ست"] = 6, ["ستة"] = 6,
        ["سبع"] = 7, ["سبعة"] = 7, ["ثمان"] = 8, ["ثماني"] = 8, ["ثمانية"] = 8, ["تسع"] = 9, ["تسعة"] = 9, ["عشر"] = 10, ["عشرة"] = 10,
    };

    /// <param name="count">How many things the list has, when it counts one kind of thing: then "there are none" is wrong.</param>
    public static bool Fit(string answer, string records, int? count)
    {
        var plain = ListNumber().Replace(Western(answer), "");
        if (count > 0 && SaysNone().IsMatch(plain)) return false;
        if (count > 1 && SaysOne().IsMatch(plain)) return false;
        // A report number is one name, not three numbers: "RN-2026-0007" must not make "7 jobs" look right.
        var source = Western(records);
        if (!Code().Matches(plain).All(c => source.Contains(c.Value, StringComparison.OrdinalIgnoreCase))) return false;
        plain = Code().Replace(plain, "");
        var known = Read(Code().Replace(source, "")).ToHashSet();
        return Read(plain).All(known.Contains) && Word().Matches(plain).All(w => !Words.TryGetValue(w.Value, out var n) || known.Contains(n));
    }

    /// <summary>
    /// An answer that names some of the things and not how many there are would hide the others: at most five rows, and the full count before them.
    /// </summary>
    /// <param name="first">The first sentence of the records: it has the count.</param>
    public static string Complete(string answer, string first, int? count)
    {
        var lines = answer.Split('\n');
        var rows = lines.Count(IsRow);
        if (rows == 0) return answer;
        var kept = 0;
        var text = string.Join('\n', lines.Where(l => !IsRow(l) || ++kept <= MostRows)).Trim();
        if (count is not { } all || Math.Min(rows, MostRows) >= all || Read(Code().Replace(ListNumber().Replace(Western(answer), ""), "")).Contains(all)) return text;
        return $"{(Arabic().IsMatch(answer) ? $"العدد الكلي: {all}." : first)}\n{text}";
    }

    private const int MostRows = 5;
    private static bool IsRow(string line) => line.TrimStart().StartsWith("- ", StringComparison.Ordinal) || ListNumber().IsMatch(line);

    private static IEnumerable<decimal> Read(string text) => Digits().Matches(text)
        .Select(m => decimal.TryParse(m.Value.Replace(",", ""), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) ? n : -1);

    /// <summary>Arabic digits become 0 to 9, and the Arabic marks inside a number become "." and ",".</summary>
    private static string Western(string text) => string.Concat(text.Select(c => char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c switch { '\u066B' => '.', '\u066C' => ',', _ => c }));

    [GeneratedRegex(@"[0-9]+(?:,[0-9]{3})*(?:\.[0-9]+)?")] private static partial Regex Digits();
    [GeneratedRegex(@"\b[A-Z]{2}-[0-9]{4}-[0-9]{3,}\b", RegexOptions.IgnoreCase)] private static partial Regex Code();
    [GeneratedRegex(@"[\u0600-\u06FF]{2,}\s")] private static partial Regex Arabic();
    // "One job waits" while there are four. "One of them" says nothing about how many there are.
    [GeneratedRegex(@"^\W*(there (is|are) |you have )?(currently |now |only |just )?(one|1)\s+(?!of\b|day\b|h\b|hour\b|min\b)\p{L}", RegexOptions.IgnoreCase)] private static partial Regex SaysOne();
    [GeneratedRegex(@"\p{L}+")] private static partial Regex Word();
    [GeneratedRegex(@"^\s*[0-9]{1,2}[.)]\s+", RegexOptions.Multiline)] private static partial Regex ListNumber();
    [GeneratedRegex(@"^\W*(none\b|nothing\b|no\s+\w|there (is|are)( currently| now| right now)? (no|none|nothing)\b|لا يوجد|لا توجد|ليس هناك|ليس لديك)", RegexOptions.IgnoreCase)]
    private static partial Regex SaysNone();
}
