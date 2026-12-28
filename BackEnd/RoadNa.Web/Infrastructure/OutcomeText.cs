namespace RoadNa.Web.Infrastructure;

/// <summary>How a closed report ended, in the words staff read: the Archive list, its Excel file and the chart above it. The values are the ones in the address (?outcome=).</summary>
public static class OutcomeText
{
    public static readonly IReadOnlyList<(string Value, string Name)> All =
        [("fixed", "Fixed"), ("rejected", "Rejected"), ("merged", "Same as another"), ("withdrawn", "Withdrawn")];

    public static string Of(string outcome) => All.FirstOrDefault(o => o.Value == outcome).Name ?? outcome;
}
