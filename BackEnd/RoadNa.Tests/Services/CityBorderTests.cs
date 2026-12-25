using NetTopologySuite.Geometries;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Cities;

namespace RoadNa.Tests.Services;

/// <summary>Reading a border, and asking whether a place is inside it. No database.</summary>
public class CityBorderTests
{
    // Corners clockwise on purpose: SQL Server would read such a ring as "everywhere except here".
    private const string Clockwise = """{"type":"Polygon","coordinates":[[[35.9,31.9],[35.9,32.1],[36.1,32.1],[36.1,31.9],[35.9,31.9]]]}""";

    [Fact]
    public void The_outer_line_always_goes_counter_clockwise_and_holes_the_other_way()
    {
        var border = (Polygon)CityBorder.Read(Clockwise).Value;
        Assert.True(((LinearRing)border.ExteriorRing).IsCCW);
        Assert.Equal(4326, border.SRID);

        var holed = (Polygon)CityBorder.Read("""{"type":"Polygon","coordinates":[[[35.9,31.9],[36.1,31.9],[36.1,32.1],[35.9,32.1],[35.9,31.9]],[[35.98,31.98],[36.02,31.98],[36.02,32.02],[35.98,32.02],[35.98,31.98]]]}""").Value;
        Assert.False(((LinearRing)holed.InteriorRings[0]).IsCCW);
        Assert.False(CityBorder.Contains(holed, 32m, 36m));
    }

    [Theory]
    [InlineData("""{"type":"Feature","properties":{},"geometry":GEO}""")]
    [InlineData("""{"type":"FeatureCollection","features":[{"type":"Feature","geometry":{"type":"Point","coordinates":[36,32]}},{"type":"Feature","geometry":GEO}]}""")]
    [InlineData("""{"type":"GeometryCollection","geometries":[GEO]}""")]
    public void Every_common_kind_of_file_is_read(string file) =>
        Assert.True(CityBorder.Contains(CityBorder.Read(file.Replace("GEO", Clockwise)).Value, 32m, 36m));

    [Fact]
    public void A_line_that_was_not_closed_is_closed() =>
        Assert.True(CityBorder.Read("""{"type":"Polygon","coordinates":[[[35.9,31.9],[36.1,31.9],[36.1,32.1],[35.9,32.1]]]}""").Succeeded);

    [Theory]
    [InlineData("", "Choose a border")]
    [InlineData("not json", "not a GeoJSON border")]
    [InlineData("[]", "not a GeoJSON border")]
    [InlineData("""{"type":"Polygon"}""", "not a GeoJSON border")]
    [InlineData("""{"type":"Polygon","coordinates":[]}""", "not a GeoJSON border")]
    [InlineData("""{"type":"Polygon","coordinates":[[[36],[36]]]}""", "not a GeoJSON border")]
    [InlineData("""{"type":"Polygon","coordinates":[[["a","b"],["c","d"],["e","f"]]]}""", "not a GeoJSON border")]
    [InlineData("""{"type":"LineString","coordinates":[[35.9,31.9],[36.1,31.9]]}""", "not a GeoJSON border")]
    [InlineData("""{"type":"Polygon","coordinates":[[[35.9,31.9],[36.1,32.1],[36.1,31.9],[35.9,32.1],[35.9,31.9]]]}""", "crosses itself")]
    [InlineData("""{"type":"Polygon","coordinates":[[[2.2,48.8],[2.4,48.8],[2.4,48.9],[2.2,48.8]]]}""", "inside Jordan")]
    public void A_file_that_is_not_a_border_is_refused_with_a_reason(string file, string reason)
    {
        var read = CityBorder.Read(file);
        Assert.False(read.Succeeded);
        Assert.Contains(reason, read.Error);
    }

    [Fact]
    public void A_file_with_many_areas_is_refused_instead_of_guessing_one()
    {
        var read = CityBorder.Read($$"""{"type":"FeatureCollection","features":[{"type":"Feature","geometry":{{Clockwise}}},{"type":"Feature","geometry":{{Clockwise}}}]}""");
        Assert.Contains("2 areas", read.Error);
    }

    [Fact]
    public void A_border_with_far_too_many_corners_is_made_simpler()
    {
        var points = Enumerable.Range(0, 20_000).Select(i => 2 * Math.PI * i / 20_000)
            .Select(a => FormattableString.Invariant($"[{36 + 0.1 * Math.Cos(a)},{32 + 0.1 * Math.Sin(a)}]")).ToList();
        var read = CityBorder.Read($$"""{"type":"Polygon","coordinates":[[{{string.Join(",", points.Append(points[0]))}}]]}""", out var simplified);

        Assert.True(read.Succeeded, read.Error);
        Assert.True(simplified);
        Assert.True(read.Value.NumPoints <= CityBorder.MaxPoints);
        Assert.True(CityBorder.Contains(read.Value, 32.099m, 36m));
    }

    [Theory]   // the east side of the square is at 36.1; one thousandth of a degree there is about 94 metres
    [InlineData(36.05, 5, true)]
    [InlineData(36.1005, 60, true)]     // 47 m outside, and the phone is only sure to 60 m
    [InlineData(36.1005, 20, false)]    // 47 m outside, and the phone is sure to 20 m
    [InlineData(36.12, 100, false)]
    public void The_accuracy_of_the_phone_counts_near_the_border(double lng, int accuracy, bool accepted) =>
        Assert.Equal(accepted, CityBorder.MayContain(CityBorder.Read(Clockwise).Value, 32m, (decimal)lng, accuracy));

    [Fact]
    public void Every_governorate_has_an_outline_with_its_own_city_inside_and_no_other()
    {
        string[] codes = ["IR", "AM", "ZA", "AQ", "SA", "MA", "JE", "AJ", "MF", "KA", "TF", "MN"];
        Assert.Equal(codes.Order(), CityOutlines.All.Select(o => o.Code).Order());
        foreach (var code in codes)
        {
            var (lat, lng) = CityCenters.Find(code)!.Value;
            Assert.Equal([code], CityOutlines.All.Where(o => CityBorder.Contains(o.Border, (decimal)lat, (decimal)lng)).Select(o => o.Code));
        }
        Assert.All(CityOutlines.All, o => Assert.Contains("OpenStreetMap", o.Source));
    }

    [Fact]
    public void What_a_page_gets_can_be_read_back_as_the_same_border()
    {
        var border = CityOutlines.Find("IR")!.Border;
        Assert.True(CityBorder.Read(CityBorder.ToGeoJson(border).ToJsonString()).Value.EqualsTopologically(border));
    }
}
