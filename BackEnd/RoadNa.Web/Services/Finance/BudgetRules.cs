using System.Globalization;
using System.Text.RegularExpressions;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Finance;

/// <summary>How a department stands with its money. The order is the order of the page: the one that needs something first.</summary>
public enum MoneyState { NoBudget, Over, NothingLeft, TooFast, Well }

/// <summary>The rules about money, in one place: the budget page, the AI card and the City view all ask here.</summary>
public static partial class BudgetRules
{
    /// <summary>A department spends too fast when its share of the budget is more than this many points ahead of the year.</summary>
    public const int PointsAhead = 10;

    /// <summary>How much of a year has passed, in percent. A finished year is 100, a year that did not start is 0.</summary>
    public static int YearGone(int year, DateOnly today) =>
        year < today.Year ? 100 : year > today.Year ? 0 : Percent(today.DayOfYear, DateTime.IsLeapYear(year) ? 366 : 365);

    public static int Percent(decimal part, decimal whole) => whole <= 0 ? 0 : (int)Math.Round(100 * part / whole);

    public static MoneyState State(decimal? budget, decimal spent, int yearGone) => budget switch
    {
        null => MoneyState.NoBudget,
        { } b when spent > b => MoneyState.Over,
        0 => MoneyState.Well,
        { } b when spent == b => MoneyState.NothingLeft,
        { } b when Percent(spent, b) > yearGone + PointsAhead => MoneyState.TooFast,
        _ => MoneyState.Well,
    };

    /// <summary>"4,815" or "4,815.50": whole amounts without the zeros, and never a cent that is missing.</summary>
    public static string Amount(decimal amount) => amount.ToString(amount == decimal.Truncate(amount) ? "N0" : "N2", CultureInfo.InvariantCulture);

    public static string Jod(decimal amount) => $"{Amount(amount)} JOD";

    /// <summary>"Roads" for "Roads Department". Other names stay as they are.</summary>
    public static string Short(string department) => Ending().Replace(department, "");

    [GeneratedRegex(" (Department|Division)$")]
    private static partial Regex Ending();
}
