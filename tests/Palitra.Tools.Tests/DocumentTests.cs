using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

/// <summary>Every editing tool against history: undo, redo, and cancel.</summary>
public class DocumentTests
{
    public static TheoryData<string> Tools => ["pencil", "brush", "eraser", "fill"];

    private readonly Canvas _canvas = new(200, 100);

    public DocumentTests()
    {
        for (int y = 0; y < 100; y++) _canvas.Surface.Row(y).Fill(White);
        _canvas.Context.BrushSize = 5;
    }

    private ITool Tool(string id) => id switch
    {
        "pencil" => new PencilTool(_canvas.Context),
        "brush" => new BrushTool(_canvas.Context),
        "eraser" => new EraserTool(_canvas.Context),
        _ => new FillTool(_canvas.Context),
    };

    [Theory]
    [MemberData(nameof(Tools))]
    public void Edit_undoes_and_redoes_exactly(string id)
    {
        var before = _canvas.Pixels();
        var tool = Tool(id);

        Drag(tool, 10.5, 10.5, 150.5, 80.5);
        tool.Finish();
        var after = _canvas.Pixels();

        Assert.NotEqual(before, after);
        Assert.Equal(1, _canvas.Edits);
        _canvas.Document.History.Undo();
        Assert.Equal(before, _canvas.Pixels());
        _canvas.Document.History.Redo();
        Assert.Equal(after, _canvas.Pixels());
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void Events_after_cancel_change_nothing(string id)
    {
        var before = _canvas.Pixels();
        var tool = Tool(id);

        tool.PointerDown(At(10.5, 10.5));
        tool.PointerMove(At(100.5, 50.5));
        tool.Cancel();
        tool.PointerMove(At(150.5, 80.5));
        tool.PointerUp(At(150.5, 80.5));
        tool.Finish();
        Assert.False(tool.Nudge(1, 1));
        _canvas.Context.Primary = Red;

        Assert.Equal(before, _canvas.Pixels());
        Assert.Empty(_canvas.Document.History.Entries);
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void Events_after_the_edit_ends_change_nothing(string id)
    {
        var tool = Tool(id);
        Drag(tool, 10.5, 10.5, 100.5, 50.5);
        tool.Finish();
        var after = _canvas.Pixels();

        tool.PointerMove(At(150.5, 80.5));
        tool.PointerUp(At(150.5, 80.5));
        tool.Cancel();
        _canvas.Context.Primary = Red;

        Assert.Equal(after, _canvas.Pixels());
        Assert.Equal(1, _canvas.Edits);
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void Finish_commits_so_a_command_can_follow_mid_drag(string id)
    {
        ITool tool = Tool(id);
        tool.PointerDown(At(10.5, 10.5));
        tool.PointerMove(At(100.5, 50.5));

        tool.Finish();
        _canvas.Document.AddLayer();
        var after = _canvas.Pixels();
        tool.PointerMove(At(150.5, 80.5));
        tool.PointerUp(At(150.5, 80.5));

        Assert.Equal(after, _canvas.Pixels());
        Assert.Equal(2, _canvas.Edits); // the tool's edit and the new layer
    }

    [Fact]
    public void Picker_reads_the_composite_of_all_layers()
    {
        _canvas.Document.AddLayer();
        var tool = new ColorPickerTool(_canvas.Context);

        tool.PointerDown(At(2.5, 2.5, ctrl: true));

        Assert.Equal(White, _canvas.Context.Primary);
    }
}
