using Palitra.Core;
using SkiaSharp;

namespace Palitra.Tools.Vector;

/// <summary>The caps at the two ends of a line, sized by its width, and the line to draw with them.</summary>
internal sealed class LineEnds : IDisposable
{
    private readonly SKPath? _shortened;

    private LineEnds(SKPath line, SKPath? shortened, List<(SKPath Path, SKPaint Pen)> heads) =>
        (Line, _shortened, Heads) = (shortened ?? line, shortened, heads);

    /// <summary>The line to stroke: the one given, or a shortened copy.</summary>
    public SKPath Line { get; }

    /// <summary>The shapes to draw over the line.</summary>
    public List<(SKPath Path, SKPaint Pen)> Heads { get; }

    public void Dispose()
    {
        _shortened?.Dispose();
        foreach (var (path, pen) in Heads)
        {
            path.Dispose();
            pen.Dispose();
        }
    }

    /// <summary>
    /// A filled head also shortens the line, so that its square end does not show beside the
    /// tip.
    /// </summary>
    public static LineEnds For(ToolContext context, SKPath line)
    {
        var shapes = new List<(SKPath, SKPaint)>();
        float width = (float)Math.Max(1, context.BrushSize);
        float length = Math.Max(6, width * 3), half = Math.Max(4, width * 2);

        using var measure = new SKPathMeasure(line);
        float total = measure.Length;
        float trimStart = 0, trimEnd = 0;

        void End(LineCap cap, float at, float outward, ref float trim)
        {
            if (cap == LineCap.Flat || !measure.GetPositionAndTangent(at, out var tip, out var along)) return;
            var forward = new SKPoint(along.X * outward, along.Y * outward);
            SKPoint Back(float distance, float side) => new(
                tip.X - forward.X * distance - forward.Y * side,
                tip.Y - forward.Y * distance + forward.X * side);

            var shape = new SKPath();
            if (cap == LineCap.Round)
            {
                shape.AddCircle(tip.X, tip.Y, width / 2);
                shapes.Add((shape, Pens.Fill(context)));
                return;
            }
            // A stroked head is pulled back so that its sharp outer corner ends at the tip.
            float inset = cap == LineCap.Arrow
                ? width / 2 * MathF.Sqrt(length * length + half * half) / half
                : 0;
            shape.MoveTo(Back(inset + length, half));
            shape.LineTo(Back(inset, 0));
            shape.LineTo(Back(inset + length, -half));
            if (cap == LineCap.FilledArrow)
            {
                shape.Close();
                shapes.Add((shape, Pens.Fill(context)));
                trim = length * 0.8f;
            }
            else
            {
                var pen = Pens.Stroke(context);
                pen.PathEffect = null; // heads stay whole on dashed lines
                shapes.Add((shape, pen));
                trim = inset;
            }
        }

        End(context.StartCap, 0, -1, ref trimStart);
        End(context.EndCap, total, 1, ref trimEnd);

        SKPath? shortened = null;
        if (trimStart > 0 || trimEnd > 0)
        {
            shortened = new SKPath();
            if (total - trimEnd > trimStart)
                measure.GetSegment(trimStart, total - trimEnd, shortened, true);
        }
        return new LineEnds(line, shortened, shapes);
    }
}
