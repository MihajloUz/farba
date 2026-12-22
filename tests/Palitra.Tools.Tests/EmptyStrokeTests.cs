using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

/// <summary>A stroke or fill that changes no pixel adds no step and keeps what can be redone.</summary>
public class EmptyStrokeTests
{
    public static TheoryData<string> Cases =>
    [
        "brush with a clear color", "pencil over its own color", "eraser on empty pixels",
        "fill with the color already there", "clone reading outside the image", "clone of what is already there",
        "recolor with no matching pixel", "brush outside the selection",
    ];

    [Theory]
    [MemberData(nameof(Cases))]
    public void Changing_nothing_keeps_the_redo_step(string what)
    {
        var canvas = new Canvas(60, 20);
        var context = canvas.Context;
        context.BrushSize = 4;
        if (what != "eraser on empty pixels")
            for (int y = 0; y < 20; y++) canvas.Surface.Row(y).Fill(Red);
        // Something to redo.
        var document = canvas.Document;
        document.AddLayer();
        document.History.Undo();
        document.MarkSaved();

        ITool tool = what.Split(' ')[0] switch
        {
            "brush" => new BrushTool(context),
            "pencil" => new PencilTool(context),
            "eraser" => new EraserTool(context),
            "fill" => new FillTool(context),
            "clone" => new CloneStampTool(context),
            _ => new RecolorTool(context),
        };
        context.Primary = what switch
        {
            "brush with a clear color" => default,
            "pencil over its own color" or "fill with the color already there" => Red,
            _ => Black,
        };
        if (what == "brush outside the selection") canvas.Select((x, _) => x < 5 ? (byte)255 : (byte)0);
        if (what.StartsWith("clone", StringComparison.Ordinal))
        {
            var source = what == "clone reading outside the image" ? At(-30, 5, ctrl: true) : At(5, 5, ctrl: true);
            tool.PointerDown(source);
            tool.PointerUp(source);
        }
        if (what == "recolor with no matching pixel") context.RecolorSampling = RecolorSampling.SecondaryColor;
        if (what == "recolor with no matching pixel") context.Secondary = White;
        bool redo = document.History.CanRedo;

        Drag(tool, 30, 10, 40, 10);
        tool.Finish();

        Assert.Equal(redo, document.History.CanRedo);
        if (what != "brush outside the selection")
        {
            Assert.True(document.History.CanRedo);
            Assert.False(document.IsDirty);
        }
        Assert.DoesNotContain(document.History.Entries.Take(document.History.Position),
            e => e.Name is "Brush" or "Pencil" or "Eraser" or "Fill" or "Clone stamp" or "Recolor");
    }
}
