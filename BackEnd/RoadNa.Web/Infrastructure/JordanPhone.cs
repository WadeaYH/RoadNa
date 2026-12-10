namespace RoadNa.Web.Infrastructure;

/// <summary>"79 123 4567", "0791234567" and "+962791234567" all become "+962791234567".</summary>
public static class JordanPhone
{
    public static string Normalize(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("962")) digits = digits[3..];
        digits = digits.TrimStart('0');
        return "+962" + digits;
    }
}
