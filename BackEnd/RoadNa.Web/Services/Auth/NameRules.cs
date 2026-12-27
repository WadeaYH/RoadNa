using System.Globalization;
using System.Text;

namespace RoadNa.Web.Services.Auth;

/// <summary>
/// What a full name looks like, for residents: 2 to 5 words of Arabic or Latin letters. js/account/name-rules.js holds the same rules, so the page can say it at once.
/// Real people have unusual names, so these rules stop only what cannot be a full name.
/// </summary>
public static class NameRules
{
    public const int MostWords = 5, MostLetters = 120;

    // Small words that belong to the next one ("Abd Al Rahman" is one name). They do not count as words, so a long real name passes.
    private static readonly HashSet<string> Small = new(StringComparer.OrdinalIgnoreCase)
    {
        "Abd", "Abdul", "Abdel", "Abu", "Abou", "Abo", "Al", "El", "Ul", "Bani", "Beni", "Bin", "Ben", "Ibn", "Bint", "Um", "Umm", "Om", "Ed", "Ad", "Ar", "Er", "As", "Es", "Az", "Ez", "Ash",
        "Van", "Von", "Der", "Den", "De", "Da", "Di", "Del", "La", "Le", "Dos", "عبد", "أبو", "ابو", "أبا", "أم", "ام", "آل", "ال", "بني", "بن", "ابن", "بنت", "ذو",
    };

    /// <summary>One space between the words, one kind of apostrophe, and nothing invisible.</summary>
    public static string Tidy(string? name)
    {
        var clean = new StringBuilder();
        foreach (var c in (name ?? "").Normalize(NormalizationForm.FormC))
        {
            if (c is '’' or '‘' or '`' or '´') clean.Append('\'');
            else if (c is '‐' or '‑') clean.Append('-');
            else if (char.IsWhiteSpace(c)) clean.Append(' ');
            else if (c != 'ـ' && char.GetUnicodeCategory(c) is not (UnicodeCategory.Format or UnicodeCategory.Control)) clean.Append(c);   // ـ only makes an Arabic word longer
        }
        return string.Join(' ', clean.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Why a tidy name cannot be a full name, in kind words, or null when it can.</summary>
    public static string? Problem(string name)
    {
        if (name.Length == 0) return "Enter your full name.";
        if (name.Any(c => !IsLetter(c) && !IsMark(c) && c is not (' ' or '-' or '\''))) return "Write your name with letters only, in Arabic or English.";
        var words = name.Split(' ');
        if (words.Count(w => w.Count(IsLetter) >= 2) < 2) return "Write your first name and your family name.";
        if (words.Any(w => w.StartsWith('-') || w.EndsWith('-') || w.Contains("--") || !w.Any(IsLetter)) || HasThreeInARow(name)) return "Check the letters of your name.";
        if (name.Length > MostLetters || words.Count(w => !Small.Contains(w)) > MostWords) return "Write up to five names, please.";
        return null;
    }

    private static bool HasThreeInARow(string name)
    {
        var letters = name.Where(c => !IsMark(c)).Select(char.ToLowerInvariant).ToArray();
        for (var i = 2; i < letters.Length; i++)
            if (letters[i] == letters[i - 1] && letters[i] == letters[i - 2]) return true;
        return false;
    }

    private static bool IsLetter(char c) => char.IsLetter(c) && c is (<= 'ɏ' and not ('ª' or 'º')) or (>= '\u1E00' and <= '\u1EFF')
        or (>= '\u0620' and <= '\u06D5') or (>= '\u06EE' and <= '\u06FF') or (>= '\u0750' and <= '\u077F') or (>= '\u08A0' and <= '\u08C9') or (>= '\uFB50' and <= '\uFDFF') or (>= '\uFE70' and <= '\uFEFC');

    // Arabic vowel marks, and accents that stand as a mark of their own
    private static bool IsMark(char c) => char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark;
}
