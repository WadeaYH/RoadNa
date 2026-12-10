using System.Text.RegularExpressions;

namespace RoadNa.Web.Infrastructure;

// Turns controller and action names into the lowercase addresses the screens use:
// CheckWork becomes check-work, so /admin/check-work finds CheckWorkController.
public sealed partial class SlugifyParameterTransformer : IOutboundParameterTransformer
{
    public string? TransformOutbound(object? value) =>
        value is null ? null : Humps().Replace(value.ToString()!, "$1-$2").ToLowerInvariant();

    [GeneratedRegex("([a-z0-9])([A-Z])")]
    private static partial Regex Humps();
}
