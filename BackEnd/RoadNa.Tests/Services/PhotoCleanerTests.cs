using System.Text;
using RoadNa.Web.Services.Uploads;
using static RoadNa.Tests.Services.TestPhoto;

namespace RoadNa.Tests.Services;

public class PhotoCleanerTests
{
    private static byte[] Text(string words) => Encoding.ASCII.GetBytes(words);

    // An Exif part as a phone writes it: the turn, and a place somewhere after it.
    private static byte[] Exif(byte turn, bool little)
    {
        byte[] list = little ? [1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, turn, 0, 0, 0] : [0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, turn, 0, 0];
        byte[] head = little ? [(byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0] : [(byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8];
        return Part(0xE1, [.. Text("Exif\0\0"), .. head, .. list, 0, 0, 0, 0, .. Text("GPS 32.5568 35.8469")]);
    }

    [Fact]
    public void The_place_the_phone_and_notes_are_taken_out_and_the_picture_stays()
    {
        var photo = Jpeg(Part(0xE0, Text("JFIF\0 size")), Exif(1, true), Part(0xE1, Text("http://ns.adobe.com/xap/1.0/\0 GPS")), Part(0xED, Text("Photoshop GPS")), Part(0xFE, Text("GPS note")),
            Part(0xE2, Text("ICC_PROFILE\0 colours")), Part(0xE2, Text("MPF\0 GPS")));
        var clean = PhotoCleaner.Clean(photo, png: false)!;

        Assert.True(Has(photo, "GPS"));
        Assert.False(Has(clean, "GPS"));
        Assert.False(Has(clean, "Exif"));                    // it was not turned, so nothing has to be said
        Assert.True(Has(clean, "JFIF") && Has(clean, "ICC_PROFILE"));
        Assert.True(clean.AsSpan().IndexOf(Scan) > 0);
        Assert.Equal(clean, PhotoCleaner.Clean(clean, png: false));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(3, false)]
    public void A_turned_photo_stays_turned(byte turn, bool little)
    {
        var clean = PhotoCleaner.Clean(Jpeg(Exif(turn, little)), png: false)!;
        Assert.False(Has(clean, "GPS"));
        var at = clean.AsSpan().IndexOf(Text("Exif\0\0MM"));
        Assert.True(at > 0);
        Assert.Equal(turn, clean[at + 6 + 8 + 2 + 9]);
        Assert.Equal(clean, PhotoCleaner.Clean(clean, png: false));   // the new part is read the same way
    }

    [Fact]
    public void A_second_photo_or_a_film_behind_the_picture_is_cut_off()
    {
        var clean = PhotoCleaner.Clean([.. Jpeg(), .. Jpeg(Exif(1, true)), .. Text("ftypmp42 GPS")], png: false)!;
        Assert.Equal(Jpeg(), clean);
    }

    [Fact]
    public void A_png_loses_its_words_and_keeps_its_picture()
    {
        var clean = PhotoCleaner.Clean([.. Png(Chunk("eXIf", Text("GPS")), Chunk("tEXt", Text("GPS")), Chunk("iTXt", Text("GPS")), Chunk("gAMA", 1)), .. Text("GPS")], png: true)!;
        Assert.False(Has(clean, "GPS"));
        Assert.True(Has(clean, "IHDR") && Has(clean, "gAMA") && Has(clean, "IDAT") && Has(clean, "IEND"));
    }

    [Fact]
    public void A_damaged_photo_is_refused_and_one_that_stops_early_is_kept()
    {
        Assert.Null(PhotoCleaner.Clean([0xFF, 0xD8, 0xFF, 1, 2, 3], png: false));
        Assert.Null(PhotoCleaner.Clean([0xFF, 0xD8, 0xFF, 0xE1, 0xFF], png: false));
        Assert.Null(PhotoCleaner.Clean([.. Png().Take(8), .. Text("tEXt GPS and more words")], png: true));
        Assert.Null(PhotoCleaner.Clean(Png()[..12], png: true));
        Assert.Equal(Jpeg(), PhotoCleaner.Clean(Jpeg()[..^2], png: false));
        foreach (var length in Enumerable.Range(2, Jpeg(Exif(6, true)).Length - 2)) PhotoCleaner.Clean(Jpeg(Exif(6, true)).AsSpan(0, length), png: false);   // never throws
    }
}
