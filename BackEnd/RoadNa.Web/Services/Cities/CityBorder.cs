using System.Text.Json;
using System.Text.Json.Nodes;
using NetTopologySuite.Geometries;
using NetTopologySuite.Simplify;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Cities;

/// <summary>
/// A city's border: read from GeoJSON (a file, or a line drawn on the map), written back for the maps, and asked whether a
/// place is inside. Coordinates are longitude, latitude (SRID 4326), like GeoJSON and SQL Server's geography.
/// </summary>
public static class CityBorder
{
    /// <summary>The biggest text a border file may have, and the most corners a border keeps (every map page draws them).</summary>
    public const int MaxText = 3_000_000;
    public const int MaxPoints = 5_000;

    // Jordan, the same box the reports use.
    private const double West = 34.8, East = 39.4, South = 29.0, North = 33.5;
    private const double MetersPerDegree = 111_320;
    // In degrees: about 5, 10, 25 and 50 metres.
    private static readonly double[] Simpler = [0.00005, 0.0001, 0.00025, 0.0005];

    private const string NotGeoJson = "This is not a GeoJSON border. Use a file with one area (Polygon or MultiPolygon).";

    private static readonly GeometryFactory Factory = new(new PrecisionModel(), 4326);

    /// <summary>Checks a GeoJSON text and turns it into a border. <paramref name="simplified"/>: it had too many corners, so it was made simpler.</summary>
    public static Result<Geometry> Read(string? text, out bool simplified)
    {
        simplified = false;
        if (string.IsNullOrWhiteSpace(text)) return Result<Geometry>.Fail("Choose a border first.");
        if (text.Length > MaxText) return Result<Geometry>.Fail("This file is too big. A border file can be up to 3 MB.");

        List<JsonElement> shapes;
        Geometry border;
        try
        {
            using var json = JsonDocument.Parse(text);
            shapes = [];
            Collect(json.RootElement, shapes);
            if (shapes.Count == 0) return Result<Geometry>.Fail(NotGeoJson);
            if (shapes.Count > 1) return Result<Geometry>.Fail($"This file has {shapes.Count} areas. Use a file with only this city's border.");
            border = Shape(shapes[0]);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or ArgumentException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return Result<Geometry>.Fail(NotGeoJson);
        }

        if (border.Coordinates.Any(c => c.X is not (>= West and <= East) || c.Y is not (>= South and <= North)))
            return Result<Geometry>.Fail("The border must be inside Jordan.");
        if (!border.IsValid || border.Area == 0) return Result<Geometry>.Fail("The border crosses itself or is not closed. Draw it again or use another file.");

        foreach (var step in Simpler)
        {
            if (border.NumPoints <= MaxPoints) break;
            border = TopologyPreservingSimplifier.Simplify(border, step);
            simplified = true;
        }
        if (border.NumPoints > MaxPoints || !border.IsValid) return Result<Geometry>.Fail("This border has too many corners. Use a simpler file.");
        return Result<Geometry>.Ok(Turned(border));
    }

    public static Result<Geometry> Read(string? text) => Read(text, out _);

    public static bool Contains(Geometry border, decimal lat, decimal lng) =>
        border.Intersects(Factory.CreatePoint(new Coordinate((double)lng, (double)lat)));

    /// <summary>
    /// Inside, or so near that the person may be inside: a phone knows its place only to within <paramref name="accuracyMeters"/>.
    /// </summary>
    public static bool MayContain(Geometry border, decimal lat, decimal lng, int accuracyMeters) =>
        Contains(border, lat, lng) || MetersTo(border, lat, lng) <= accuracyMeters;

    /// <summary>How far a place is from the nearest point of the border line, in metres.</summary>
    public static double MetersTo(Geometry border, decimal lat, decimal lng)
    {
        // A flat map around the place is exact enough: only the first few hundred metres matter.
        double x0 = (double)lng, y0 = (double)lat, perLng = MetersPerDegree * Math.Cos(y0 * Math.PI / 180), nearest = double.MaxValue;
        foreach (var ring in Rings(border))
        {
            var points = ring.Coordinates;
            for (var i = 1; i < points.Length; i++)
            {
                double ax = (points[i - 1].X - x0) * perLng, ay = (points[i - 1].Y - y0) * MetersPerDegree;
                double dx = (points[i].X - x0) * perLng - ax, dy = (points[i].Y - y0) * MetersPerDegree - ay;
                var length = dx * dx + dy * dy;
                var along = length == 0 ? 0 : Math.Clamp(-(ax * dx + ay * dy) / length, 0, 1);
                nearest = Math.Min(nearest, Math.Sqrt(Math.Pow(ax + along * dx, 2) + Math.Pow(ay + along * dy, 2)));
            }
        }
        return nearest;
    }

    /// <summary>The border as a GeoJSON MultiPolygon, for the page scripts.</summary>
    public static JsonNode ToGeoJson(Geometry border) => new JsonObject
    {
        ["type"] = "MultiPolygon",
        ["coordinates"] = new JsonArray([.. Polygons(border).Select(p => (JsonNode)new JsonArray(
            [.. new[] { p.ExteriorRing }.Concat(p.InteriorRings).Select(r => (JsonNode)new JsonArray(
                [.. r.Coordinates.Select(c => (JsonNode)new JsonArray(Math.Round(c.X, 6), Math.Round(c.Y, 6)))]))]))]),
    };

    // ---- reading ----

    // Every area in the file: a bare geometry, a feature, or a collection of either. Points and lines are ignored.
    private static void Collect(JsonElement at, List<JsonElement> shapes)
    {
        if (at.ValueKind != JsonValueKind.Object || !at.TryGetProperty("type", out var type)) return;
        switch (type.GetString())
        {
            case "Polygon" or "MultiPolygon": shapes.Add(at); break;
            case "Feature": if (at.TryGetProperty("geometry", out var geometry)) Collect(geometry, shapes); break;
            case "FeatureCollection": foreach (var one in at.GetProperty("features").EnumerateArray()) Collect(one, shapes); break;
            case "GeometryCollection": foreach (var one in at.GetProperty("geometries").EnumerateArray()) Collect(one, shapes); break;
        }
    }

    private static Geometry Shape(JsonElement shape)
    {
        var coordinates = shape.GetProperty("coordinates");
        if (shape.GetProperty("type").GetString() == "Polygon") return Polygon(coordinates);
        var parts = coordinates.EnumerateArray().Select(Polygon).ToArray();
        return parts.Length == 1 ? parts[0] : Factory.CreateMultiPolygon(parts);
    }

    private static Polygon Polygon(JsonElement rings)
    {
        var all = rings.EnumerateArray().Select(Ring).ToList();
        if (all.Count == 0) throw new FormatException("A polygon without a ring.");
        return Factory.CreatePolygon(all[0], [.. all.Skip(1)]);
    }

    private static LinearRing Ring(JsonElement points)
    {
        var line = points.EnumerateArray().Select(p => new Coordinate(p[0].GetDouble(), p[1].GetDouble())).ToList();
        if (line.Count > 2 && !line[0].Equals2D(line[^1])) line.Add(line[0].Copy());   // a file that forgot to close its line
        return Factory.CreateLinearRing([.. line]);
    }

    // SQL Server reads the side on the left of the line as the inside: outer rings go counter-clockwise, holes clockwise.
    private static Geometry Turned(Geometry border)
    {
        var parts = Polygons(border).Select(p => Factory.CreatePolygon(Way(p.ExteriorRing, true), [.. p.InteriorRings.Select(r => Way(r, false))])).ToArray();
        return parts.Length == 1 ? parts[0] : Factory.CreateMultiPolygon(parts);
    }

    private static LinearRing Way(LineString ring, bool counterClockwise)
    {
        var line = Factory.CreateLinearRing(ring.Coordinates);
        return line.IsCCW == counterClockwise ? line : (LinearRing)line.Reverse();
    }

    private static IEnumerable<Polygon> Polygons(Geometry border) =>
        Enumerable.Range(0, border.NumGeometries).Select(border.GetGeometryN).OfType<Polygon>();

    private static IEnumerable<LineString> Rings(Geometry border) =>
        Polygons(border).SelectMany(p => p.InteriorRings.Prepend(p.ExteriorRing));
}
