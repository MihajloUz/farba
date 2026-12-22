using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class FillToolTests
{
    private readonly Canvas _canvas = new();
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

    private FillTool Tool() => new(_canvas.Context);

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
        Assert.Equal(1, _canvas.Edits);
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
        _canvas.Select((x, _) => x < 4 ? (byte)255 : (byte)0);

        Click(2, 2);

        Assert.Equal(40, Reds);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(25, 2)]
    [InlineData(15, 2)]
    public void Click_outside_canvas_or_selection_does_nothing(double x, double y)
    {
        _canvas.Select((column, _) => column < 4 ? (byte)255 : (byte)0);

        var tool = Click(x, y);

        Assert.False(tool.HasLiveEdit);
        Assert.Equal(0, Reds);
        Assert.Equal(0, _canvas.Edits);
    }

    [Fact]
    public void Color_change_repaints_the_live_fill()
    {
        var tool = Click(2, 2);
        Assert.True(tool.HasLiveEdit);
        Assert.Equal(0, _canvas.Edits);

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

        Assert.Equal(1, _canvas.Edits);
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
        // A second layer shows black in the left five columns.
        _canvas.Document.AddLayer();
        _canvas.Document.ActiveLayerIndex = 0;
        var top = _canvas.Document.Layers[1].Surface;
        for (int y = 0; y < 10; y++) top.Row(y)[..5].Fill(Black);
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
        Assert.Equal(0, _canvas.Edits);
    }

    [Fact]
    public void Finished_fill_ignores_later_settings()
    {
        Click(2, 2).Finish();

        _canvas.Context.FloodMode = FloodMode.Global;
        _canvas.Context.Primary = Black;

        Assert.Equal(100, Reds);
    }

    [Fact]
    public void Switching_to_image_sampling_does_not_sample_the_live_fill_itself()
    {
        var c = new Canvas(3, 1);
        c.Surface[0, 0] = Canvas.Black;
        c.Surface[1, 0] = Canvas.Black;
        c.Surface[2, 0] = Canvas.Red;
        c.Context.Primary = Canvas.Red;
        c.Context.Tolerance = 0;
        new FillTool(c.Context).PointerDown(At(0, 0));

        c.Context.SampleSource = SampleSource.Image;
        var green = new Bgra(0, 255, 0, 255);
        c.Context.Primary = green;

        Assert.Equal([green, green, Canvas.Red], c.Surface.Row(0).ToArray());
    }
}

public class FillAgainstReferenceTests
{
    [Theory]
    [InlineData(FloodMode.Contiguous, false)]
    [InlineData(FloodMode.Contiguous, true)]
    [InlineData(FloodMode.Global, false)]
    [InlineData(FloodMode.Global, true)]
    public void Fill_matches_a_plain_flood_on_noise(FloodMode mode, bool selected)
    {
        var random = new Random(7);
        var c = new Canvas(150, 130);
        for (int y = 0; y < 130; y++)
            for (int x = 0; x < 150; x++)
                c.Surface[x, y] = random.Next(10) < 7 ? Canvas.White : Canvas.Black;
        c.Surface[70, 60] = Canvas.White;
        if (selected) c.Select((x, y) => x > 20 && x < 130 && y > 10 && y < 120 ? (byte)255 : (byte)0);
        c.Context.Primary = Canvas.Red;
        c.Context.Tolerance = 0;
        c.Context.FloodMode = mode;

        bool Open(int x, int y) =>
            x >= 0 && y >= 0 && x < 150 && y < 130 && c.Surface[x, y] == Canvas.White
            && c.Document.Selection.Coverage(x, y) > 0;
        var expected = new HashSet<(int, int)>();
        if (mode == FloodMode.Global)
        {
            for (int y = 0; y < 130; y++)
                for (int x = 0; x < 150; x++)
                    if (Open(x, y)) expected.Add((x, y));
        }
        else
        {
            var queue = new Queue<(int X, int Y)>([(70, 60)]);
            while (queue.TryDequeue(out var p))
            {
                if (!Open(p.X, p.Y) || !expected.Add(p)) continue;
                queue.Enqueue((p.X - 1, p.Y));
                queue.Enqueue((p.X + 1, p.Y));
                queue.Enqueue((p.X, p.Y - 1));
                queue.Enqueue((p.X, p.Y + 1));
            }
        }

        new FillTool(c.Context).PointerDown(Canvas.At(70.5, 60.5));

        for (int y = 0; y < 130; y++)
            for (int x = 0; x < 150; x++)
                Assert.Equal(expected.Contains((x, y)), c.Surface[x, y] == Canvas.Red);
    }
}
