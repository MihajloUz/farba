using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class PickerSampleSizeTests
{
    private readonly Canvas _canvas = new();

    private Bgra Pick(int size, double x, double y, bool ctrl = false)
    {
        _canvas.Context.PickerSampleSize = size;
        new ColorPickerTool(_canvas.Context).PointerDown(At(x, y, ctrl: ctrl));
        return _canvas.Context.Primary;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Averages_the_square_around_the_click(bool composite)
    {
        for (int y = 0; y < 10; y++) _canvas.Surface.Row(y).Fill(new Bgra(0, 0, 0, 255));
        _canvas.Surface[5, 5] = new Bgra(90, 180, 255, 255);

        Assert.Equal(new Bgra(10, 20, 28, 255), Pick(3, 4.5, 4.5, ctrl: composite));
    }

    [Fact]
    public void Transparent_pixels_lower_alpha_without_darkening()
    {
        _canvas.Surface[5, 5] = Red;

        Assert.Equal(new Bgra(0, 0, 255, 28), Pick(3, 5.5, 5.5));
    }

    [Fact]
    public void Square_is_clipped_at_the_edge()
    {
        _canvas.Surface[0, 0] = Red;
        _canvas.Surface[1, 0] = Red;

        Assert.Equal(new Bgra(0, 0, 255, 128), Pick(3, 0.5, 0.5));
    }
}
