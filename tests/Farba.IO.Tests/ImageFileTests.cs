using System.IO.Compression;
using Farba.Core;
using Xunit;

namespace Farba.IO.Tests;

public sealed class ImageFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("farba-io-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string File_(string name) => Path.Combine(_folder, name);

    private static Bgra[] Pixels(Surface s)
    {
        var all = new Bgra[s.Width * s.Height];
        for (int y = 0; y < s.Height; y++) s.Row(y).CopyTo(all.AsSpan(y * s.Width));
        return all;
    }

    /// <summary>Every alpha value, including colored pixels that are fully transparent.</summary>
    private static Document Sample(int w = 64, int h = 48)
    {
        var d = new Document(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                d.Layers[0].Surface[x, y] = new Bgra((byte)(x * 5), (byte)(y * 3), 200, (byte)(x + y * w));
        return d;
    }

    private static void Save(Document d, string path) => ImageFile.Save(d, path, new SaveOptions());

    [Fact]
    public void Png_round_trip_is_exact_including_alpha()
    {
        var d = Sample();
        Save(d, File_("a.png"));
        var loaded = ImageFile.Load(File_("a.png"));

        Assert.Equal((64, 48), (loaded.Width, loaded.Height));
        Assert.Equal(Pixels(d.Layers[0].Surface), Pixels(loaded.Layers[0].Surface));
        Assert.Equal("Background", Assert.Single(loaded.Layers).Name);
        Assert.False(loaded.IsDirty);
    }

    [Fact]
    public void Png_holds_the_visible_layers_flattened()
    {
        var d = new Document(2, 1);
        d.Layers[0].Surface[0, 0] = new Bgra(0, 0, 255, 255);
        d.AddLayer();
        d.Layers[1].Surface[1, 0] = new Bgra(255, 0, 0, 255);
        d.AddLayer();
        d.Layers[2].Surface[0, 0] = new Bgra(0, 255, 0, 255);
        d.SetLayerProperties(2, new("Hidden", false, 255, BlendMode.Normal));

        Save(d, File_("a.png"));

        var s = ImageFile.Load(File_("a.png")).Layers[0].Surface;
        Assert.Equal(new Bgra(0, 0, 255, 255), s[0, 0]);
        Assert.Equal(new Bgra(255, 0, 0, 255), s[1, 0]);
    }

    [Fact]
    public void Native_format_keeps_every_layer_and_property()
    {
        var d = Sample();
        d.AddLayer();
        d.Layers[1].Surface[3, 3] = new Bgra(9, 8, 7, 6);
        d.SetLayerProperties(1, new("Ink ✓", false, 123, BlendMode.ColorDodge));
        d.AddLayer();
        d.ActiveLayerIndex = 1;

        Save(d, File_("a.farba"));
        var loaded = ImageFile.Load(File_("a.farba"));

        Assert.Equal((d.Width, d.Height, 1), (loaded.Width, loaded.Height, loaded.ActiveLayerIndex));
        Assert.Equal(3, loaded.Layers.Count);
        foreach (var (expected, actual) in d.Layers.Zip(loaded.Layers))
        {
            Assert.Equal(
                (expected.Name, expected.Visible, expected.Opacity, expected.BlendMode),
                (actual.Name, actual.Visible, actual.Opacity, actual.BlendMode));
            Assert.Equal(Pixels(expected.Surface), Pixels(actual.Surface));
        }
        Assert.False(loaded.IsDirty);
    }

    [Fact]
    public void Saving_marks_the_document_saved()
    {
        var d = new Document(4, 4);
        d.AddLayer();
        Assert.True(d.IsDirty);
        Save(d, File_("a.farba"));
        Assert.False(d.IsDirty);
    }

    [Theory]
    [InlineData("a.png", "wrong.jpg")]
    [InlineData("a.farba", "wrong.png")]
    public void The_type_comes_from_the_content(string saved, string renamed)
    {
        var d = Sample();
        Save(d, File_(saved));
        File.Move(File_(saved), File_(renamed));
        Assert.Equal(Pixels(d.Layers[0].Surface), Pixels(ImageFile.Load(File_(renamed)).Layers[0].Surface));
    }

    [Theory]
    [InlineData("a.png", 0.5)]
    [InlineData("a.png", 0.01)]
    [InlineData("a.farba", 0.5)]
    [InlineData("a.farba", 0.0)]
    public void A_truncated_file_is_reported(string name, double keep)
    {
        Save(Sample(), File_(name));
        var bytes = File.ReadAllBytes(File_(name));
        File.WriteAllBytes(File_(name), bytes[..(int)(bytes.Length * keep)]);

        var error = Assert.Throws<ImageFormatException>(() => ImageFile.Load(File_(name)));
        Assert.Contains(name, error.Message);
    }

    [Fact]
    public void A_file_of_unknown_type_is_reported()
    {
        File.WriteAllText(File_("notes.png"), "just text");
        Assert.Throws<ImageFormatException>(() => ImageFile.Load(File_("notes.png")));
    }

    [Fact]
    public void A_missing_file_stays_a_file_error() =>
        Assert.Throws<FileNotFoundException>(() => ImageFile.Load(File_("none.png")));

    [Theory]
    [InlineData("""{"version":99,"width":2,"height":2,"layers":[]}""")]
    [InlineData("""{"version":1,"width":2,"height":2,"layers":[]}""")]
    [InlineData("""{"version":1,"width":2,"height":2}""")]
    [InlineData("""{"version":1,"width":900000,"height":900000,"layers":[{"name":"a","file":"x"}]}""")]
    [InlineData("""{"version":1,"width":2,"height":2,"layers":[{"name":"a","blendMode":"Normal","file":"missing.png"}]}""")]
    [InlineData("""{"version":1,"width":2,"height":2,"layers":[{"name":"a","blendMode":"Sparkle","file":"layers/0.png"}]}""")]
    [InlineData("""{"version":1,"width":3,"height":3,"layers":[{"name":"a","blendMode":"Normal","file":"layers/0.png"}]}""")]
    [InlineData("""{"version":1,"width":2,"height":2,"activeLayer":4,"layers":[{"name":"a","blendMode":"Normal","file":"layers/0.png"}]}""")]
    [InlineData("""{"version":1,"width":2,"height":2,"layers":[null]}""")]
    [InlineData("not json")]
    public void A_damaged_native_file_is_reported(string manifest)
    {
        Save(new Document(2, 2), File_("a.farba"));
        using (var zip = ZipFile.Open(File_("a.farba"), ZipArchiveMode.Update))
        {
            zip.GetEntry("manifest.json")!.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open());
            writer.Write(manifest);
        }
        Assert.Throws<ImageFormatException>(() => ImageFile.Load(File_("a.farba")));
    }

    [Fact]
    public void A_failed_save_leaves_the_old_file_and_no_leftovers()
    {
        var path = File_("a.png");
        Save(Sample(), path);
        var before = File.ReadAllBytes(path);

        Assert.Throws<IOException>(() => AtomicFile.Write(path, stream =>
        {
            stream.Write([1, 2, 3]);
            throw new IOException("disk full");
        }));

        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFileSystemEntries(_folder));
    }

    [Fact]
    public void The_temporary_file_is_never_more_open_than_the_target()
    {
        if (OperatingSystem.IsWindows()) return;
        var path = File_("a.png");
        Save(Sample(), path);
        const UnixFileMode mine = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        File.SetUnixFileMode(path, mine);

        UnixFileMode? duringWrite = null;
        AtomicFile.Write(path, _ =>
        {
            if (!OperatingSystem.IsWindows())
                duringWrite = File.GetUnixFileMode(Assert.Single(Directory.GetFiles(_folder, "*.tmp")));
        });

        Assert.Equal(mine, duringWrite);
    }

    [Fact]
    public void Saving_over_a_file_keeps_its_permissions_and_follows_links()
    {
        if (OperatingSystem.IsWindows()) return;
        var path = File_("a.png");
        Save(Sample(), path);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.CreateSymbolicLink(File_("link.png"), path);

        Save(new Document(3, 3), File_("link.png"));

        Assert.Equal(path, new FileInfo(File_("link.png")).LinkTarget);
        Assert.Equal(3, ImageFile.Load(path).Width);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
    }

    [Fact]
    public void An_unknown_extension_is_refused_without_creating_a_file()
    {
        var d = new Document(2, 2);
        d.AddLayer();
        Assert.Throws<ImageFormatException>(() => Save(d, File_("a.xyz")));
        Assert.Empty(Directory.GetFileSystemEntries(_folder));
        Assert.True(d.IsDirty);
    }

    [Fact]
    public void A_picture_saved_under_the_old_app_name_still_opens_and_saves()
    {
        var path = File_("old.palitra");
        var document = new Document(2, 2, [new Layer("One", new Surface(2, 2)), new Layer("Two", new Surface(2, 2))]);
        Assert.Equal(SaveResult.Complete, ImageFile.Save(document, path, new SaveOptions()));
        Assert.Equal(2, ImageFile.Load(path).Layers.Count);
    }
}
