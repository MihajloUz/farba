using Avalonia;
using Palitra.App;
using Xunit;

namespace Palitra.App.Tests;

public class ViewportTests
{
    [Fact]
    public void Zooming_keeps_the_image_point_under_the_pointer()
    {
        var view = new Viewport { Zoom = 1, Offset = new Point(10, 20) };
        var pointer = new Point(110, 220);
        var before = view.ToImage(pointer);

        view.ZoomAt(pointer, 4);

        Assert.Equal(before, view.ToImage(pointer));
        Assert.Equal(4, view.Zoom);
    }

    [Theory]
    [InlineData(1000, 64)]
    [InlineData(0.00001, 0.01)]
    public void Zoom_is_limited(double requested, double expected)
    {
        var view = new Viewport();
        view.ZoomAt(default, requested);
        Assert.Equal(expected, view.Zoom);
    }

    [Fact]
    public void Fit_shrinks_a_large_image_and_centres_it()
    {
        var view = new Viewport();
        view.Fit(new Size(2000, 1000), new Size(1000, 1000));

        Assert.Equal(0.5, view.Zoom);
        Assert.Equal(new Point(0, 250), view.Offset);
    }

    [Fact]
    public void Fit_does_not_enlarge_a_small_image()
    {
        var view = new Viewport();
        view.Fit(new Size(100, 100), new Size(1000, 1000));

        Assert.Equal(1, view.Zoom);
        Assert.Equal(new Point(450, 450), view.Offset);
    }
}
