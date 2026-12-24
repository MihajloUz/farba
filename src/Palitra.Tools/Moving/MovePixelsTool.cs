using Palitra.Core;

namespace Palitra.Tools.Moving;

/// <summary>
/// Moves, scales and rotates the selected pixels of the active layer, or the whole layer
/// without a selection. Ctrl leaves the originals where they were.
/// </summary>
public sealed class MovePixelsTool(ToolContext context) : MoveTool(context)
{
    private SelectionSnapshot? _selection;
    private Surface? _original;
    private RectI _painted;
    private bool _solid;
    private bool _wholeLayer;

    public override string Id => "move-pixels";

    private protected override object Settings => Context.MoveResampling;

    private protected override string EntryName => "Move pixels";

    private protected override RectI? BoxOf(Document document) =>
        document.Selection.IsEmpty ? new RectI(0, 0, document.Width, document.Height) : document.Selection.Bounds;

    private protected override void Capture(Session session)
    {
        _wholeLayer = session.Document.Selection.IsEmpty;
        _selection = new SelectionSnapshot(session.Document.Selection, session.Box);
        _solid = _selection.IsSolid;
        _original = session.Edit!.Target.Clone();
        _painted = default;
    }

    private protected override void Settle(Session session)
    {
        // Back at the start with no selection to begin with: leave none.
        if (_wholeLayer && session.Unchanged)
            session.Document.Select(new SelectionMask(session.Document.Width, session.Document.Height), CombineMode.Replace);
        else
            _selection!.Apply(session.Document, session.Transform, Context.MoveResampling);
    }

    private protected override void Preview(Session session)
    {
        var edit = session.Edit!;
        var box = session.Box;
        var canvas = new RectI(0, 0, _original!.Width, _original.Height);
        var map = new InverseMap(box, session.Transform);
        var floating = map.Reach.Intersect(canvas);

        // Everything that was or will be different from the original.
        var changed = box.Union(_painted).Union(floating);
        _painted = floating;
        edit.Touch(changed);

        var target = edit.Target;
        // A move by whole pixels needs no resampling, which keeps dragging a large layer smooth.
        var t = session.Transform;
        double shiftX = t.CenterX - session.Start.CenterX, shiftY = t.CenterY - session.Start.CenterY;
        bool plain = t is { ScaleX: 1, ScaleY: 1, Angle: 0 }
            && double.IsInteger(shiftX) && double.IsInteger(shiftY);
        Parallel.For(changed.Y, changed.Y + changed.Height, y =>
        {
            var row = target.Row(y);
            _original.Row(y).Slice(changed.X, changed.Width).CopyTo(row[changed.X..]);
            // Redrawing in place would not be exact for partly selected pixels.
            if (session.Unchanged) return;

            if (!session.Copy && y >= box.Y && y < box.Y + box.Height)
                for (int x = box.X; x < box.X + box.Width; x++)
                    row[x] = Remaining(row[x], _selection![x - box.X, y - box.Y]);

            if (y >= floating.Y && y < floating.Y + floating.Height)
            {
                if (plain) Shift(row, y, floating, box, (int)shiftX, (int)shiftY, session.Copy);
                else Draw(row, y, floating, box, map);
            }
        });
    }

    /// <summary>What stays behind where a pixel was lifted.</summary>
    private static Bgra Remaining(Bgra pixel, byte taken)
    {
        if (taken == 0) return pixel;
        int alpha = (pixel.A * (255 - taken) + 127) / 255;
        return alpha == 0 ? default : pixel with { A = (byte)alpha };
    }

    private void Shift(Span<Bgra> row, int y, RectI floating, RectI box, int shiftX, int shiftY, bool copy)
    {
        int sy = y - shiftY - box.Y;
        if (sy < 0 || sy >= box.Height) return;
        var source = _original!.Row(box.Y + sy);

        // Pixels landing where everything was lifted can be copied as they are.
        int cleared = 0, clearedEnd = 0;
        if (_solid && !copy && y >= box.Y && y < box.Y + box.Height)
        {
            cleared = Math.Max(floating.X, box.X);
            clearedEnd = Math.Max(cleared, Math.Min(floating.X + floating.Width, box.X + box.Width));
            if (clearedEnd > cleared)
                source.Slice(cleared - shiftX, clearedEnd - cleared).CopyTo(row[cleared..]);
        }

        for (int x = floating.X; x < floating.X + floating.Width; x++)
        {
            if (x == cleared && clearedEnd > cleared)
            {
                x = clearedEnd - 1;
                continue;
            }
            var p = source[x - shiftX];
            byte coverage = _selection![x - shiftX - box.X, sy];
            if (coverage == 0) continue;
            row[x] = Blending.Blend(row[x], p with { A = (byte)((p.A * coverage + 127) / 255) }, BlendMode.Normal, 255);
        }
    }

    private void Draw(Span<Bgra> row, int y, RectI floating, RectI box, InverseMap map)
    {
        for (int x = floating.X; x < floating.X + floating.Width; x++)
        {
            var (u, v) = map.Source(x, y);
            float edge = map.EdgeCoverage(u, v);
            var mode = Context.MoveResampling;
            if (mode == Resampling.Nearest) edge = edge >= 0.5f ? 1 : 0;
            if (edge == 0) continue;

            var sum = new Weighted(_original!, _selection!, box);
            Sampler.Visit(u, v, box.Width, box.Height, mode, ref sum);
            if (sum.A < 0.5f) continue;

            var color = new Bgra(
                Byte(sum.B / sum.A), Byte(sum.G / sum.A), Byte(sum.R / sum.A), Byte(sum.A * edge));
            row[x] = Blending.Blend(row[x], color, BlendMode.Normal, 255);
        }

        static byte Byte(float value) => (byte)Math.Clamp(value + 0.5f, 0, 255);
    }

    /// <summary>Adds up colors weighted by alpha, so invisible pixels do not tint the result.</summary>
    private struct Weighted(Surface original, SelectionSnapshot selection, RectI box) : Sampler.ISink
    {
        public float B, G, R, A;

        public void Add(int x, int y, float weight)
        {
            var p = original[box.X + x, box.Y + y];
            float alpha = p.A * selection[x, y] / 255f * weight;
            B += p.B * alpha;
            G += p.G * alpha;
            R += p.R * alpha;
            A += alpha;
        }
    }
}
