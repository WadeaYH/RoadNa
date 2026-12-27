using System.Globalization;
using System.Text.RegularExpressions;

namespace RoadNa.Web.Infrastructure;

/// <summary>An amount in JOD as a person types it: "1250", "1,250", "1,250.50", also with Arabic digits.</summary>
public static partial class MoneyText
{
    public const string Help = "Write the amount like 45.50 or 1,250, with at most 2 numbers after the point.";

    /// <summary>The amount, or null when the text is not one. "12,5" is refused and not read as 125.</summary>
    public static decimal? Read(string? text)
    {
        var plain = string.Concat((text ?? "").Trim().Select(c => char.IsDigit(c) ? ((int)char.GetNumericValue(c)).ToString(CultureInfo.InvariantCulture) : c switch
        {
            '\u066B' => ".",   // the Arabic point
            '\u066C' => ",",   // and the Arabic comma between thousands
            _ => c.ToString(),
        }));
        return Shape().IsMatch(plain) && decimal.TryParse(plain, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var amount) ? amount : null;
    }

    [GeneratedRegex(@"^([0-9]+|[0-9]{1,3}(,[0-9]{3})+)(\.[0-9]{1,2})?$")]
    private static partial Regex Shape();
}
