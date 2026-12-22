using Palitra.Core;
using Palitra.Tools.Vector;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

/// <summary>The image may change size between the click and the first letter.</summary>
public class TextAfterResizeTests
{
    public static TheoryData<string, bool, int, int> Cases
    {
        get
        {
            var data = new TheoryData<string, bool, int, int>();
            foreach (var change in new[] { "rotate", "enlarge", "shrink", "crop" })
                foreach (bool redo in new[] { true, false })
                {
                    data.Add(change, redo, 10, 20);
                    // Outside the smaller of the two canvases.
                    data.Add(change, redo, 190, 90);
                }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Typing_works_at_the_new_size(string change, bool redo, int x, int y)
    {
        var canvas = new Canvas(200, 100);
        var document = canvas.Document;
        switch (change)
        {
            case "rotate": document.Rotate(Rotation.Clockwise90); break;
            case "enlarge": document.ResizeCanvas(500, 300, Anchor.TopLeft, default); break;
            case "shrink": document.ResizeCanvas(60, 50, Anchor.TopLeft, default); break;
            default:
                canvas.Select((px, py) => px < 60 && py < 50 ? (byte)255 : (byte)0);
                document.CropToSelection();
                break;
        }
        if (redo) document.History.Undo();
        var tool = new TextTool(canvas.Context);
        tool.PointerDown(At(x, y));
        tool.PointerUp(At(x, y));

        if (redo) document.History.Redo();
        else document.History.Undo();
        var before = canvas.Pixels();
        tool.TypeText("W");
        var typed = canvas.Pixels();
        tool.TypeText("W");
        tool.Finish();

        if (x < 60 && y < 50)
        {
            Assert.NotEqual(before, typed);
            document.History.Undo();
        }
        else if (!before.SequenceEqual(canvas.Pixels())) document.History.Undo();
        Assert.Equal(before, canvas.Pixels());
    }
}
