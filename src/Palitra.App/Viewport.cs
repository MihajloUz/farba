using Avalonia;

namespace Palitra.App;

/// <summary>Maps between image pixels and view coordinates.</summary>
public sealed class Viewport
{
    public static readonly double[] Steps =
    [
        .01, .02, .03, .05, .08, .12, .16, .20, .25, .33, .50, .67, 1, 1.5, 2, 3, 4, 5, 6, 8, 10,
        12, 14, 16, 20, 24, 28, 32, 40, 48, 56, 64,
    ];

    public double Zoom { get; set; } = 1;
    public Point Offset { get; set; }

    public Point ToImage(Point view) => (view - Offset) / Zoom;
    public Point ToView(Point image) => image * Zoom + Offset;

    public void ZoomAt(Point anchor, double zoom)
    {
        var image = ToImage(anchor);
        Zoom = Math.Clamp(zoom, Steps[0], Steps[^1]);
        Offset = anchor - image * Zoom;
    }

    public void Step(Point anchor, int direction) => ZoomAt(anchor, direction > 0
        ? Steps.FirstOrDefault(s => s > Zoom * 1.001, Steps[^1])
        : Steps.LastOrDefault(s => s < Zoom * .999, Steps[0]));

    public void Center(Size image, Size view) =>
        Offset = new Point((view.Width - image.Width * Zoom) / 2, (view.Height - image.Height * Zoom) / 2);

    /// <summary>Shows the whole image, never larger than its real size.</summary>
    public void Fit(Size image, Size view)
    {
        var fit = Math.Min(view.Width / image.Width, view.Height / image.Height);
        Zoom = Math.Clamp(Math.Min(1, fit), Steps[0], Steps[^1]);
        Center(image, view);
    }
}
