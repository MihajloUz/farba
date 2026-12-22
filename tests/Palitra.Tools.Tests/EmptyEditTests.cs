using Palitra.Core;
using Palitra.Tools.Vector;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

/// <summary>A vector tool that changes no pixel adds no history step.</summary>
public class EmptyEditTests
{
    public static TheoryData<string> Tools => ["shapes", "line", "text"];

    private readonly Canvas _canvas = new(200, 100);

    private void Use(string id)
    {
        ITool tool = id switch
        {
            "shapes" => new ShapeTool(_canvas.Context),
            "line" => new LineTool(_canvas.Context),
            _ => new TextTool(_canvas.Context),
        };
        Drag(tool, 120, 30, 180, 70);
        if (tool is ITextTool text) text.TypeText("hello");
        tool.Finish();
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void Drawing_outside_the_selection_leaves_no_step(string id)
    {
        _canvas.Select((x, _) => x < 20 ? (byte)255 : (byte)0);
        _canvas.Document.MarkSaved();

        Use(id);

        Assert.Equal(0, _canvas.Edits);
        Assert.False(_canvas.Document.IsDirty);
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void Drawing_what_is_already_there_leaves_no_step(string id)
    {
        for (int y = 0; y < 100; y++) _canvas.Surface.Row(y).Fill(Black);

        Use(id);

        Assert.Equal(0, _canvas.Edits);
    }
}
