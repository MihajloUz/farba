using Palitra.Core;
using Xunit;

namespace Palitra.IO.Tests;

/// <summary>Save and Load share <see cref="NativeFormat.CheckLimits"/>, so neither allows more than the other.</summary>
public sealed class LimitTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("palitra-io-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string In(string name) => Path.Combine(_folder, name);

    private static Document Layered(int count) => new(1, 1,
        Enumerable.Range(0, count).Select(i => new Layer($"{i}", new Surface(1, 1))));

    [Theory]
    [InlineData(1000, 1000, 1000)]     // 1000 layers
    [InlineData(20000, 10000, 5)]      // 1000 megapixels in total
    [InlineData(25000, 10000, 1)]      // 250 megapixels in one layer
    public void Sizes_at_the_limit_pass(int width, int height, int layers) =>
        NativeFormat.CheckLimits(width, height, layers);

    [Theory]
    [InlineData(1, 1, 1001, "Merge or delete layers")]
    [InlineData(20000, 10001, 5, "Merge or delete layers, or make the image smaller")]
    [InlineData(25000, 10001, 1, "make the image smaller")]
    [InlineData(65536, 1, 1, "make the image smaller")]
    public void Sizes_past_the_limit_are_refused_with_what_to_reduce(int width, int height, int layers, string advice)
    {
        var error = Assert.Throws<ImageFormatException>(() => NativeFormat.CheckLimits(width, height, layers));
        Assert.Contains(advice, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_most_layers_that_can_be_saved_can_be_opened_again()
    {
        ImageFile.Save(Layered(1000), In("a.palitra"), new SaveOptions());
        Assert.Equal(1000, ImageFile.Load(In("a.palitra")).Layers.Count);
    }

    [Fact]
    public void Saving_past_the_limit_leaves_the_old_file_and_the_unsaved_mark()
    {
        ImageFile.Save(new Document(2, 2), In("a.palitra"), new SaveOptions());
        var before = File.ReadAllBytes(In("a.palitra"));
        var d = Layered(1000);
        d.AddLayer();

        var error = Assert.Throws<ImageFormatException>(
            () => ImageFile.Save(d, In("a.palitra"), new SaveOptions()));

        Assert.Contains("1001 layers", error.Message);
        Assert.Equal(before, File.ReadAllBytes(In("a.palitra")));
        Assert.Single(Directory.GetFileSystemEntries(_folder));
        Assert.True(d.IsDirty);
    }

    [Fact]
    public void Layer_names_too_long_to_reopen_are_refused_on_save()
    {
        var d = new Document(1, 1);
        d.SetLayerProperties(0, new(new string('n', 5_000_000), true, 255, BlendMode.Normal));

        var error = Assert.Throws<ImageFormatException>(
            () => ImageFile.Save(d, In("a.palitra"), new SaveOptions()));

        Assert.Contains("Shorten the layer names", error.Message);
        Assert.Empty(Directory.GetFileSystemEntries(_folder));
    }
}
