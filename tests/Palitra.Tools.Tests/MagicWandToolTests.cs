using Palitra.Core;
using Palitra.Tools.Selecting;
using Xunit;

namespace Palitra.Tools.Tests;

public class MagicWandToolTests
{
    private readonly Document _document = new(100, 10);
    private readonly ToolContext _context;
    private readonly MagicWandTool _tool;

    public MagicWandToolTests()
    {
        var surface = _document.Layers[0].Surface;
        for (int y = 0; y < 10; y++)
        {
            surface.Row(y).Fill(Canvas.White);
            surface[50, y] = Canvas.Black;
        }
        _context = new ToolContext(_document) { Tolerance = 0 };
        _tool = new MagicWandTool(_context);
    }

    private static ToolInput At(double x, double y, bool ctrl = false, bool shift = false) =>
        new(x, y, false, ctrl, shift, false, 1);

    private void Click(double x, double y, bool ctrl = false, bool shift = false)
    {
        _tool.PointerDown(At(x, y, ctrl, shift));
        _tool.PointerUp(At(x, y, ctrl, shift));
    }

    private int Selected()
    {
        if (_document.Selection.IsEmpty) return 0;
        int n = 0;
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 100; x++)
                if (_document.Selection.Coverage(x, y) == 255) n++;
        return n;
    }

    [Fact]
    public void Click_selects_the_connected_area_as_one_step()
    {
        Click(10, 5);
        _tool.Finish();

        Assert.Equal(500, Selected());
        Assert.Single(_document.History.Entries);
        _document.History.Undo();
        Assert.True(_document.Selection.IsEmpty);
    }

    [Fact]
    public void Shift_selects_every_matching_pixel()
    {
        Click(10, 5, shift: true);

        Assert.Equal(990, Selected());
    }

    [Fact]
    public void Ctrl_adds_to_the_selection_and_the_wand_is_not_limited_by_it()
    {
        Click(10, 5);

        Click(70, 5, ctrl: true);
        _tool.Finish();

        Assert.Equal(990, Selected());
        Assert.Equal(2, _document.History.Entries.Count);
    }

    [Fact]
    public void Tolerance_reapplies_to_the_last_click_without_piling_up()
    {
        _context.CombineMode = CombineMode.Xor;
        Click(10, 5);

        _context.Tolerance = 100;
        Assert.Equal(1000, Selected());
        _context.Tolerance = 0;

        Assert.Equal(500, Selected());
        _tool.Finish();
        Assert.Single(_document.History.Entries);
    }

    [Fact]
    public void Finished_selection_ignores_later_settings()
    {
        Click(10, 5);
        _tool.Finish();

        _context.Tolerance = 100;

        Assert.False(_tool.HasLiveEdit);
        Assert.Equal(500, Selected());
    }

    [Fact]
    public void Cancel_restores_the_old_selection()
    {
        Click(10, 5);

        _tool.Cancel();

        Assert.True(_document.Selection.IsEmpty);
        Assert.Empty(_document.History.Entries);
        Assert.Null(_tool.Overlay);
    }

    [Fact]
    public void Handle_shows_at_the_click_point_and_dragging_it_reapplies()
    {
        Click(10, 5);
        Assert.Equal(new ToolHandle(10.5, 5.5, HandleKind.Move), Assert.Single(_tool.Overlay!.Handles));

        _tool.PointerDown(At(13, 5)); // within reach of the handle
        _tool.PointerMove(At(73, 5));
        _tool.PointerUp(At(73, 5));

        Assert.Equal(490, Selected());
        _tool.Finish();
        Assert.Single(_document.History.Entries);
    }

    [Fact]
    public void Handle_reach_follows_the_zoom()
    {
        _context.ImagePixelsPerScreenPixel = 0.1;
        Click(10, 5);

        Click(13, 5); // 3 image pixels is 30 screen pixels away: a new click

        Assert.Equal(1, _document.History.Position);
    }

    [Fact]
    public void Nudge_moves_the_click_point()
    {
        Click(49, 5);

        Assert.True(_tool.Nudge(2, 0));

        Assert.Equal(490, Selected());
    }

    [Fact]
    public void Image_sampling_sees_all_layers()
    {
        _document.AddLayer();
        _context.SampleSource = SampleSource.Image;

        Click(10, 5);

        Assert.Equal(500, Selected());
    }

    [Fact]
    public void Click_outside_the_canvas_deselects()
    {
        Click(10, 5);

        Click(-20, 5);

        Assert.True(_document.Selection.IsEmpty);
        Assert.False(_tool.HasLiveEdit);
    }
}
