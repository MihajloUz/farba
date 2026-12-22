using System.Buffers.Binary;
using System.IO.Compression;
using Palitra.Core;
using Xunit;

namespace Palitra.IO.Tests;

public sealed class RasterFormatTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("palitra-io-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string In(string name) => Path.Combine(_folder, name);

    private static readonly Bgra Red = new(0, 0, 255, 255);
    private static readonly Bgra Blue = new(255, 0, 0, 255);
    private static readonly Bgra White = new(255, 255, 255, 255);

    /// <summary>Red left half, blue right half. Width 13 makes BMP rows need padding.</summary>
    private static Document Halves(int w = 13, int h = 8)
    {
        var d = new Document(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                d.Layers[0].Surface[x, y] = x < w / 2 ? Red : Blue;
        return d;
    }

    private Document RoundTrip(Document d, string name, SaveOptions? options = null)
    {
        ImageFile.Save(d, In(name), options ?? new SaveOptions());
        return ImageFile.Load(In(name));
    }

    private static void Near(Bgra expected, Bgra actual, int within = 8)
    {
        Assert.InRange(actual.R, expected.R - within, expected.R + within);
        Assert.InRange(actual.G, expected.G - within, expected.G + within);
        Assert.InRange(actual.B, expected.B - within, expected.B + within);
        Assert.Equal(expected.A, actual.A);
    }

    [Theory]
    [InlineData("a.jpg")]
    [InlineData("a.jpeg")]
    [InlineData("a.bmp")]
    [InlineData("a.webp")]
    public void Round_trip_keeps_the_picture(string name)
    {
        var s = RoundTrip(Halves(64, 48), name).Layers[0].Surface;
        Assert.Equal((64, 48), (s.Width, s.Height));
        Near(Red, s[5, 40]);
        Near(Blue, s[60, 2]);
    }

    [Fact]
    public void Bmp_is_exact_for_opaque_pixels()
    {
        var d = Halves();
        d.Layers[0].Surface[12, 7] = new Bgra(1, 2, 3, 255);
        var s = RoundTrip(d, "a.bmp").Layers[0].Surface;
        for (int y = 0; y < 8; y++) Assert.True(d.Layers[0].Surface.Row(y).SequenceEqual(s.Row(y)));
    }

    [Theory]
    [InlineData("a.jpg")]
    [InlineData("a.bmp")]
    public void Formats_without_transparency_put_it_on_white(string name)
    {
        var d = new Document(8, 8);
        Near(White, RoundTrip(d, name).Layers[0].Surface[3, 3], within: 1);
    }

    [Fact]
    public void Lossless_webp_keeps_exact_pixels_and_alpha()
    {
        var d = Halves();
        d.Layers[0].Surface[0, 0] = new Bgra(10, 77, 200, 128);
        d.Layers[0].Surface[1, 0] = new Bgra(3, 2, 1, 1);
        var s = RoundTrip(d, "a.webp", new SaveOptions { Lossless = true }).Layers[0].Surface;
        for (int y = 0; y < 8; y++) Assert.True(d.Layers[0].Surface.Row(y).SequenceEqual(s.Row(y)));
    }

    [Fact]
    public void Quality_changes_the_file_size()
    {
        var d = new Document(128, 128);
        var noise = new Random(1);
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
                d.Layers[0].Surface[x, y] = new Bgra((byte)noise.Next(256), (byte)x, (byte)y, 255);

        foreach (var extension in new[] { "jpg", "webp" })
        {
            ImageFile.Save(d, In("low." + extension), new SaveOptions { Quality = 10 });
            ImageFile.Save(d, In("high." + extension), new SaveOptions { Quality = 100 });
            Assert.True(new FileInfo(In("low." + extension)).Length < new FileInfo(In("high." + extension)).Length);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Quality_outside_1_to_100_is_refused(int quality) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SaveOptions { Quality = quality });

    [Theory]
    [InlineData("a.jpg", "a.png")]
    [InlineData("a.bmp", "a.jpg")]
    [InlineData("a.webp", "a.bmp")]
    public void The_type_comes_from_the_content(string saved, string renamed)
    {
        ImageFile.Save(Halves(), In(saved), new SaveOptions());
        File.Move(In(saved), In(renamed));
        Near(Blue, ImageFile.Load(In(renamed)).Layers[0].Surface[10, 4], within: 40);
    }

    [Theory]
    [InlineData("a.jpg")]
    [InlineData("a.bmp")]
    [InlineData("a.webp")]
    public void A_truncated_file_is_reported(string name)
    {
        ImageFile.Save(Halves(64, 64), In(name), new SaveOptions());
        var bytes = File.ReadAllBytes(In(name));
        File.WriteAllBytes(In(name), bytes[..(bytes.Length / 2)]);
        Assert.Throws<ImageFormatException>(() => ImageFile.Load(In(name)));
    }

    [Fact]
    public void A_header_claiming_a_huge_image_is_refused()
    {
        var bmp = new byte[54];
        "BM"u8.CopyTo(bmp);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(10), 54);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(18), 60000);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(22), 60000);
        BinaryPrimitives.WriteInt16LittleEndian(bmp.AsSpan(26), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bmp.AsSpan(28), 24);
        File.WriteAllBytes(In("huge.bmp"), bmp);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<ImageFormatException>(() => ImageFile.Load(In("huge.bmp")));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000);
    }

    [Theory]
    [InlineData(1, 13, 8, 0, 0)]
    [InlineData(2, 13, 8, 12, 0)]
    [InlineData(3, 13, 8, 12, 7)]
    [InlineData(4, 13, 8, 0, 7)]
    [InlineData(5, 8, 13, 0, 0)]
    [InlineData(6, 8, 13, 7, 0)]
    [InlineData(7, 8, 13, 7, 12)]
    [InlineData(8, 8, 13, 0, 12)]
    public void Camera_orientation_is_applied(int orientation, int width, int height, int x, int y)
    {
        var d = new Document(13, 8);
        for (int py = 0; py < 8; py++) d.Layers[0].Surface.Row(py).Fill(Blue);
        // A red block in the top left corner, large enough to survive JPEG.
        for (int py = 0; py < 3; py++) d.Layers[0].Surface.Row(py)[..3].Fill(Red);
        ImageFile.Save(d, In("a.jpg"), new SaveOptions { Quality = 100 });

        var jpeg = File.ReadAllBytes(In("a.jpg"));
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
            0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0, 0, 0, 0, 0,
        ];
        File.WriteAllBytes(In("a.jpg"), [.. jpeg[..2], .. exif, .. jpeg[2..]]);

        var loaded = ImageFile.Load(In("a.jpg"));
        Assert.Equal((width, height), (loaded.Width, loaded.Height));
        Near(Red, loaded.Layers[0].Surface[x, y], within: 90);
    }

    [Fact]
    public void A_native_file_with_too_many_layer_pixels_is_refused()
    {
        ImageFile.Save(new Document(2, 2), In("a.palitra"), new SaveOptions());
        using (var zip = ZipFile.Open(In("a.palitra"), ZipArchiveMode.Update))
        {
            zip.GetEntry("manifest.json")!.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open());
            var layer = """{"name":"a","blendMode":"Normal","file":"layers/0.png"}""";
            writer.Write($$"""{"version":1,"width":20000,"height":10000,"layers":[{{string.Join(",", Enumerable.Repeat(layer, 6))}}]}""");
        }
        var error = Assert.Throws<ImageFormatException>(() => ImageFile.Load(In("a.palitra")));
        Assert.Contains("too many pixels", error.Message);
    }
}
