using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Palitra.Core;
using Palitra.Tools.Vector;
using Xunit;

namespace Palitra.App.Tests;

public class ShapeIconTests
{
    [Fact]
    public Task Every_shape_has_its_own_picture_inside_the_icon_square() => Ui.Run(() =>
    {
        var kinds = Enum.GetValues<ShapeKind>();

        Assert.Equal(kinds.Length, kinds.Select(ShapeTool.IconPath).Distinct().Count());
        Assert.All(kinds, kind =>
        {
            // Skia's own measure: the headless renderer counts a curve's control points.
            using var path = SkiaSharp.SKPath.ParseSvgPathData(ShapeTool.IconPath(kind));
            var bounds = path.TightBounds;
            Assert.InRange(bounds.Left, 2, 6);
            Assert.InRange(bounds.Top, 2, 6);
            Assert.InRange(bounds.Right, 18, 22);
            Assert.InRange(bounds.Bottom, 18, 22);
        });
    });

    [Fact]
    public Task The_shape_list_shows_a_picture_beside_each_name() => Ui.Run(() =>
    {
        var window = new MainWindow(new Engine(), new FakeDialogs(), new FakeClipboard()) { Width = 1200, Height = 800 };
        window.Show();
        window.SelectTool("shapes");
        Dispatcher.UIThread.RunJobs();
        var list = window.OptionControls.SelectMany(c => c.GetSelfAndVisualDescendants().OfType<ComboBox>())
            .Single(b => b.ItemCount == Enum.GetValues<ShapeKind>().Length);

        var item = list.ItemTemplate!.Build(ShapeKind.Heart)!;

        Assert.Single(item.GetSelfAndLogicalDescendants().OfType<Viewbox>(), v => v.Child is Avalonia.Controls.Shapes.Path);
        Assert.Equal("Heart", item.GetSelfAndLogicalDescendants().OfType<TextBlock>().Single().Text);
    });
}
