using Palitra.Core;
using SkiaSharp;

namespace Palitra.Tools.Vector;

/// <summary>Skia paints for drawing coverage: only alpha matters. The caller disposes them.</summary>
internal static class Pens
{
    public static SKPaint Fill(ToolContext context) =>
        new() { Color = SKColors.White, IsAntialias = context.Antialias, Style = SKPaintStyle.Fill };

    /// <summary>An outline as wide as the brush, with the chosen dash pattern.</summary>
    public static SKPaint Stroke(ToolContext context)
    {
        float width = (float)Math.Max(1, context.BrushSize);
        var paint = Fill(context);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = width;
        float[]? pattern = context.LineDash switch
        {
            LineDash.Dash => [3, 2],
            LineDash.Dot => [1, 1],
            LineDash.DashDot => [3, 1, 1, 1],
            LineDash.DashDotDot => [3, 1, 1, 1, 1, 1],
            _ => null,
        };
        if (pattern is not null)
        {
            // The paint keeps its own hold on the effect, so ours can go at once.
            using var dash = SKPathEffect.CreateDash([.. pattern.Select(v => v * width)], 0);
            paint.PathEffect = dash;
        }
        return paint;
    }
}
