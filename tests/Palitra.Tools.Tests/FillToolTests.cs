using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class FillToolTests
{
    private readonly Canvas _canvas = new();
    private Surface? _image;

    public FillToolTests()
    {
        // White canvas split by a black wall at x = 10.
        for (int y = 0; y < 10; y++)
        {
            _canvas.Surface.Row(y).Fill(White);
            _canvas.Surface[10, y] = Black;
        }
        _canvas.Context.Primary = Red;
        _canvas.Context.Tolerance = 0;
    }

    private FillTool Tool() => new(_canvas.Context, _canvas.Begin, _canvas.Coverage, _ => _image!);

    private int Reds => _canvas.Count(p => p == Red);

    private FillTool Click(double x, double y, bool secondary = false, bool shift = false)
    {
        var tool = Tool();
        tool.PointerDown(At(x, y, secondary, shift: shift));
        tool.PointerUp(At(x, y, secondary, shift: shift));
        return tool;
    }

    [Fact]
    public void Contiguous_fill_stops_at_the_wall()
    {
        Click(2, 2).Finish();

        Assert.Equal(100, Reds);
        Assert.True(Assert.Single(_canvas.Edits).Committed);
    }

    [Theory]
    [InlineData(FloodMode.Global, false, 190)]
    [InlineData(FloodMode.Contiguous, true, 190)]
    [InlineData(FloodMode.Global, true, 100)]
    public void Shift_flips_the_flood_mode(FloodMode mode, bool shift, int filled)
    {
        _canvas.Context.FloodMode = mode;

        Click(2, 2, shift: shift);

        Assert.Equal(filled, Reds);
    }

    [Fact]
    public void Contiguous_fill_follows_a_winding_path()
    {
        for (int y = 0; y < 9; y++) _canvas.Surface[3, y] = Black;
        for (int y = 1; y < 10; y++) _canvas.Surface[6, y] = Black;

        Click(0, 0);

        Assert.Equal(100 - 18, Reds);
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(12, 2)]
    public void Tolerance_is_a_percentage_of_the_channel_range(int tolerance, int filled)
    {
        _canvas.Surface[0, 0] = new Bgra(200, 200, 200, 255);
        _canvas.Surface[1, 0] = new Bgra(200, 200, 170, 255); // 30 of 255 away, about 11.8%
        _canvas.Context.Tolerance = tolerance;
        _canvas.Context.FloodMode = FloodMode.Global;

        Click(0, 0);

        Assert.Equal(filled, Reds);
    }

    [Fact]
    public void Transparent_pixels_match_whatever_color_they_hide()
    {
        _canvas.Surface[0, 0] = new Bgra(10, 20, 30, 0);
        _canvas.Surface[1, 0] = new Bgra(200, 100, 50, 0);

        Click(0, 0);

        Assert.Equal(2, Reds);
    }

    [Fact]
    public void Right_button_uses_secondary_color()
    {
        _canvas.Context.Secondary = new Bgra(255, 0, 0, 255);

        Click(2, 2, secondary: true);

        Assert.Equal(new Bgra(255, 0, 0, 255), _canvas.Surface[2, 2]);
    }

    [Fact]
    public void Fill_stays_inside_the_selection()
    {
        _canvas.Selection = (x, _) => x < 4 ? (byte)255 : (byte)0;

        Click(2, 2);

        Assert.Equal(40, Reds);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(25, 2)]
    [InlineData(15, 2)]
    public void Click_outside_canvas_or_selection_does_nothing(double x, double y)
    {
        _canvas.Selection = (column, _) => column < 4 ? (byte)255 : (byte)0;

        var tool = Click(x, y);

        Assert.False(tool.HasLiveEdit);
        Assert.Equal(0, Reds);
        Assert.DoesNotContain(_canvas.Edits, e => e.Committed);
    }

    [Fact]
    public void Color_change_repaints_the_live_fill()
    {
        var tool = Click(2, 2);
        Assert.True(tool.HasLiveEdit);
        Assert.False(_canvas.Edits[0].Committed);

        _canvas.Context.Primary = new Bgra(0, 255, 0, 128);

        Assert.Equal(new Bgra(127, 255, 127, 255), _canvas.Surface[2, 2]);
    }

    [Fact]
    public void A_new_tolerance_repaints_and_can_shrink_the_fill()
    {
        _canvas.Context.Tolerance = 100;
        var tool = Click(2, 2);
        Assert.Equal(200, Reds);

        _canvas.Context.Tolerance = 0;

        Assert.Equal(100, Reds);
        Assert.Equal(Black, _canvas.Surface[10, 0]);
        Assert.Equal(White, _canvas.Surface[15, 0]);
    }

    [Fact]
    public void Nudge_moves_the_click_point()
    {
        var tool = Click(9, 2);

        Assert.True(tool.Nudge(2, 0));

        Assert.Equal(White, _canvas.Surface[2, 2]);
        Assert.Equal(90, Reds);
    }

    [Fact]
    public void Next_click_commits_the_previous_fill()
    {
        var tool = Click(2, 2);

        tool.PointerDown(At(15, 2));

        Assert.True(_canvas.Edits[0].Committed);
        Assert.False(_canvas.Edits[1].Committed);
        Assert.Equal(190, Reds);
    }

    [Fact]
    public void Cancel_restores_pixels_and_stops_listening()
    {
        var tool = Click(2, 2);

        tool.Cancel();
        _canvas.Context.Primary = Black;

        Assert.False(tool.HasLiveEdit);
        Assert.False(tool.Nudge(1, 0));
        Assert.Equal(190, _canvas.Count(p => p == White));
    }

    [Fact]
    public void Image_sampling_follows_the_composite()
    {
        _image = new Surface(20, 10);
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 20; x++)
                _image[x, y] = x < 5 ? Black : White;
        _canvas.Context.SampleSource = SampleSource.Image;

        Click(2, 2);

        Assert.Equal(50, Reds);
    }

    [Fact]
    public void Flood_mode_change_repaints_the_live_fill()
    {
        Click(2, 2);

        _canvas.Context.FloodMode = FloodMode.Global;

        Assert.Equal(190, Reds);
        Assert.Single(_canvas.Edits);
    }

    [Fact]
    public void Finished_fill_ignores_later_settings()
    {
        Click(2, 2).Finish();

        _canvas.Context.FloodMode = FloodMode.Global;
        _canvas.Context.Primary = Black;

        Assert.Equal(100, Reds);
    }
}
