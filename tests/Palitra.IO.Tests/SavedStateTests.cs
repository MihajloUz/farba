using Palitra.Core;
using Xunit;

namespace Palitra.IO.Tests;

public sealed class SavedStateTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("palitra-io-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string In(string name) => Path.Combine(_folder, name);

    private static SaveResult Save(Document d, string path) => ImageFile.Save(d, path, new SaveOptions());

    public static TheoryData<string> Flat => new("a.png", "a.jpg", "a.bmp", "a.webp");

    private static Document Changed(Action<Document> change)
    {
        var d = new Document(4, 4);
        for (int y = 0; y < 4; y++) d.Layers[0].Surface.Row(y).Fill(new Bgra(255, 255, 255, 255));
        using (var edit = d.BeginEdit("Paint"))
        {
            edit.Touch(new RectI(0, 0, 1, 1));
            edit.Target[0, 0] = new Bgra(1, 2, 3, 255);
            edit.Commit();
        }
        change(d);
        return d;
    }

    private static readonly Dictionary<string, Action<Document>> LosesSomething = new()
    {
        ["two layers"] = d => d.AddLayer(),
        ["hidden layer"] = d => d.SetLayerProperties(0, new("Background", false, 255, BlendMode.Normal)),
        ["faded layer"] = d => d.SetLayerProperties(0, new("Background", true, 200, BlendMode.Normal)),
        ["blend mode"] = d => d.SetLayerProperties(0, new("Background", true, 255, BlendMode.Multiply)),
    };

    [Theory]
    [MemberData(nameof(Flat))]
    public void A_single_plain_layer_is_fully_saved(string name)
    {
        var d = Changed(_ => { });
        Assert.Equal(SaveResult.Complete, Save(d, In(name)));
        Assert.False(d.IsDirty);
    }

    [Theory]
    [InlineData("two layers")]
    [InlineData("hidden layer")]
    [InlineData("faded layer")]
    [InlineData("blend mode")]
    public void A_flattened_save_that_loses_layer_work_stays_unsaved(string what)
    {
        foreach (var name in new[] { "a.png", "a.jpg", "a.bmp", "a.webp" })
        {
            var d = Changed(LosesSomething[what]);
            Assert.Equal(SaveResult.LayersLost, Save(d, In(name)));
            Assert.True(d.IsDirty);
            Assert.True(File.Exists(In(name)));
        }

        var kept = Changed(LosesSomething[what]);
        Assert.Equal(SaveResult.Complete, Save(kept, In("a.palitra")));
        Assert.False(kept.IsDirty);
    }

    [Theory]
    [InlineData("a.jpg", SaveResult.TransparencyLost)]
    [InlineData("a.jpeg", SaveResult.TransparencyLost)]
    [InlineData("a.bmp", SaveResult.TransparencyLost)]
    [InlineData("a.png", SaveResult.Complete)]
    [InlineData("a.webp", SaveResult.Complete)]
    [InlineData("a.palitra", SaveResult.Complete)]
    public void Transparency_is_lost_only_in_formats_put_on_white(string name, SaveResult expected)
    {
        // One pixel that is not quite opaque is enough.
        var d = Changed(d => d.Layers[0].Surface[3, 3] = new Bgra(9, 9, 9, 254));

        Assert.Equal(expected, Save(d, In(name)));

        Assert.Equal(expected != SaveResult.Complete, d.IsDirty);
    }

    [Fact]
    public void Lost_layers_are_reported_before_lost_transparency()
    {
        var d = new Document(2, 2);
        d.AddLayer();
        Assert.Equal(SaveResult.LayersLost, Save(d, In("a.jpg")));
        Assert.True(d.IsDirty);
    }

    [Theory]
    [MemberData(nameof(Flat))]
    public void A_size_that_could_not_be_opened_again_is_refused_in_every_format(string name)
    {
        Save(new Document(2, 2), In(name));
        var before = File.ReadAllBytes(In(name));
        // One pixel wider than a side may be, without allocating a huge image.
        var d = new Document(65536, 1);

        var error = Assert.Throws<ImageFormatException>(() => Save(d, In(name)));

        Assert.Contains("make the image smaller", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, File.ReadAllBytes(In(name)));
        Assert.Single(Directory.GetFileSystemEntries(_folder));
    }
}
