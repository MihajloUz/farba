using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class OverlayTests
{
    private sealed class Shown(ToolOverlay overlay) : ITool
    {
        public string Id => "brush";
        public ToolOverlay? Overlay => overlay;
        public void PointerDown(ToolInput input) { }
        public void PointerMove(ToolInput input) { }
        public void PointerUp(ToolInput input) { }
        public void Cancel() { }
    }

    /// <summary>What the canvas draws for an overlay, in view coordinates.</summary>
    private static List<Mark> Drawn(ToolOverlay overlay, double zoom = 1)
    {
        var rig = new Rig(new Shown(overlay));
        rig.Window.Canvas.ZoomTo(zoom);
        Dispatcher.UIThread.RunJobs();
        var view = rig.Window.Canvas.Tab!.View;
        // Back to image pixels, so that the expectations do not depend on where the image sits.
        return [.. OverlayArt.Of(overlay, view).Select(m => m with
        {
            From = view.ToImage(m.From), To = view.ToImage(m.To),
        })];
    }

    private static readonly (double, double)[] Corner = [(10, 10), (50, 10), (50, 40)];

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public Task An_open_outline_is_not_closed(bool open, int lines) => Ui.Run(() =>
    {
        var marks = Drawn(new ToolOverlay(Corner, []) { OpenOutline = open });

        Assert.Equal(lines, marks.Count(m => m.Kind == MarkKind.Outline));
    });

    [Theory]
    [InlineData(HandleKind.Point, MarkKind.Dot)]
    [InlineData(HandleKind.CloneSource, MarkKind.Target)]
    [InlineData(HandleKind.Move, MarkKind.Arrows)]
    [InlineData(HandleKind.Scale, MarkKind.Square)]
    [InlineData(HandleKind.RotationCenter, MarkKind.Pivot)]
    public Task Each_handle_keeps_its_size_at_any_zoom(HandleKind handle, MarkKind expected) => Ui.Run(() =>
    {
        foreach (double zoom in new[] { 0.25, 1, 8 })
        {
            var overlay = new ToolOverlay([], [new ToolHandle(20, 30, handle)]);
            var rig = new Rig(new Shown(overlay));
            rig.Window.Canvas.ZoomTo(zoom);
            var view = rig.Window.Canvas.Tab!.View;

            var mark = Assert.Single(OverlayArt.Of(overlay, view));

            Assert.Equal(expected, mark.Kind);
            Assert.Equal(view.ToView(new Point(20, 30)), mark.From);
        }
    });

    [Fact]
    public Task The_caret_and_highlights_follow_the_image() => Ui.Run(() =>
    {
        var marks = Drawn(new ToolOverlay([], [])
        {
            Caret = ((30, 10), (30, 34)),
            Highlights = [new OverlayRect(10, 10, 20, 24)],
        }, zoom: 4);

        var caret = Assert.Single(marks, m => m.Kind == MarkKind.Caret);
        Assert.Equal((new Point(30, 10), new Point(30, 34)), (caret.From, caret.To));
        var highlight = Assert.Single(marks, m => m.Kind == MarkKind.Highlight);
        Assert.Equal((new Point(10, 10), new Point(30, 34)), (highlight.From, highlight.To));
    });
}
