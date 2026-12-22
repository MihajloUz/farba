using System.Runtime.InteropServices;
using Palitra.Core;
using Palitra.Tools.Drawing;

namespace Palitra.Tools.Vector;

/// <summary>
/// Fills the selection, or the whole layer, with a gradient whose two ends stay adjustable
/// until <see cref="Finish"/>. In transparency mode it fades the layer and keeps its colors.
/// </summary>
public sealed class GradientTool(ToolContext context) : ITool
{
    // Screen pixels.
    private const double Reach = 8;
    private const double MoveOffset = 16;

    private sealed class Live
    {
        public required Document Document;
        public required bool Reversed;
        public (double X, double Y) Start, End;
        public IEditTransaction? Edit;
        public Surface? Original;

        public (double X, double Y) MoveHandle(double offset) =>
            ((Start.X + End.X) / 2 + offset, (Start.Y + End.Y) / 2 + offset);
    }

    private enum Gesture { Draw, Start, End, Move }

    private Live? _live;
    private (Gesture Gesture, double X, double Y, (double X, double Y) Start, (double X, double Y) End)? _drag;

    public string Id => "gradient";
    public bool HasLiveEdit => _live?.Edit is not null;

    public ToolOverlay? Overlay
    {
        get
        {
            if (_live is not { Edit: not null } live) return null;
            var move = live.MoveHandle(MoveOffset * context.ImagePixelsPerScreenPixel);
            return new ToolOverlay(
                [live.Start, live.End],
                [
                    new ToolHandle(live.Start.X, live.Start.Y, HandleKind.Point),
                    new ToolHandle(live.End.X, live.End.Y, HandleKind.Point),
                    new ToolHandle(move.X, move.Y, HandleKind.Move),
                ])
            { OpenOutline = true };
        }
    }

    public void PointerDown(ToolInput input)
    {
        if (_drag is not null) return;
        if (_live is { } live)
        {
            double screen = context.ImagePixelsPerScreenPixel;
            bool Near((double X, double Y) p) =>
                Math.Abs(p.X - input.X) <= Reach * screen && Math.Abs(p.Y - input.Y) <= Reach * screen;
            Gesture? hit = Near(live.End) ? Gesture.End
                : Near(live.Start) ? Gesture.Start
                : Near(live.MoveHandle(MoveOffset * screen)) ? Gesture.Move
                : null;
            if (hit is { } gesture)
            {
                // The right button on a nub swaps the two colors.
                if (input.Secondary && gesture != Gesture.Move)
                {
                    live.Reversed = !live.Reversed;
                    Redraw();
                }
                else _drag = (gesture, input.X, input.Y, live.Start, live.End);
                return;
            }
        }

        Finish();
        _live = new Live { Document = context.Document, Reversed = input.Secondary };
        _live.Start = _live.End = (input.X, input.Y);
        _drag = (Gesture.Draw, input.X, input.Y, _live.Start, _live.End);
    }

    public void PointerMove(ToolInput input)
    {
        if (_drag is not { } drag || _live is not { } live) return;
        double dx = input.X - drag.X, dy = input.Y - drag.Y;
        var (start, end) = (drag.Start, drag.End);
        switch (drag.Gesture)
        {
            case Gesture.Draw:
                end = Snapped(start, (input.X, input.Y), input.Shift);
                break;
            case Gesture.End:
                end = Snapped(start, (end.X + dx, end.Y + dy), input.Shift);
                break;
            case Gesture.Start:
                start = Snapped(end, (start.X + dx, start.Y + dy), input.Shift);
                break;
            case Gesture.Move:
                (start, end) = ((start.X + dx, start.Y + dy), (end.X + dx, end.Y + dy));
                break;
        }
        Change(live, start, end);
    }

    public void PointerUp(ToolInput input)
    {
        if (_drag is null) return;
        PointerMove(input);
        _drag = null;
        if (_live is { Edit: null }) _live = null; // a click, not a gradient
    }

    public bool Nudge(int dx, int dy)
    {
        if (_live is not { Edit: not null } live) return false;
        Change(live, (live.Start.X + dx, live.Start.Y + dy), (live.End.X + dx, live.End.Y + dy));
        return true;
    }

    /// <summary>Adds a history step, unless no pixel ended up different.</summary>
    public void Finish()
    {
        if (_live is { Edit: { } edit, Original: { } original } && Differs(edit.Target, original))
            edit.Commit();
        End();
    }

    public void Cancel() => End();

    private void End()
    {
        if (_live?.Edit is { } edit)
        {
            context.SettingsChanged -= Redraw;
            context.ColorsChanged -= Redraw;
            edit.Dispose();
        }
        _live = null;
        _drag = null;
    }

    private static bool Differs(Surface now, Surface before)
    {
        for (int y = 0; y < now.Height; y++)
            if (!now.Row(y).SequenceEqual(before.Row(y)))
                return true;
        return false;
    }

    private static (double X, double Y) Snapped((double X, double Y) from, (double X, double Y) to, bool snap)
    {
        if (!snap) return to;
        double dx = to.X - from.X, dy = to.Y - from.Y;
        double step = Math.PI / 12, angle = Math.Round(Math.Atan2(dy, dx) / step) * step;
        double length = Math.Sqrt(dx * dx + dy * dy);
        return (from.X + length * Math.Cos(angle), from.Y + length * Math.Sin(angle));
    }

    private void Change(Live live, (double X, double Y) start, (double X, double Y) end)
    {
        if ((start, end) == (live.Start, live.End)) return;
        (live.Start, live.End) = (start, end);
        if (live.Edit is null)
        {
            if (Math.Abs(end.X - start.X) < 1 && Math.Abs(end.Y - start.Y) < 1) return;
            live.Edit = live.Document.BeginEdit("Gradient");
            live.Original = live.Edit.Target.Clone();
            context.SettingsChanged += Redraw;
            context.ColorsChanged += Redraw;
        }
        Redraw();
    }

    private void Redraw()
    {
        if (_live is not { Edit: { } edit, Original: { } original } live) return;
        var selection = live.Document.Selection;
        var area = selection.IsEmpty
            ? new RectI(0, 0, live.Document.Width, live.Document.Height)
            : selection.Bounds;
        edit.Touch(area);

        var first = live.Reversed ? context.Secondary : context.Primary;
        var last = live.Reversed ? context.Primary : context.Secondary;
        bool fade = context.GradientChannel == GradientChannel.Transparency;
        var ramp = fade ? AlphaRamp(first, last) : ColorRamp(first, last);
        var field = new GradientField(context.GradientShape, context.GradientRepeat, live.Start, live.End);
        var mode = context.BlendMode;
        bool overwrite = context.Overwrite, whole = selection.IsEmpty;
        // An opaque gradient replaces what is under it, so it can be written straight down.
        bool solid = !fade && (overwrite || (first.A == 255 && last.A == 255 && mode == BlendMode.Normal));

        // The common cases have their own loops, for runs of fully selected pixels.
        bool over = !fade && !solid && !overwrite && mode == BlendMode.Normal;
        var prepared = over ? Array.ConvertAll(ramp, Prepare) : [];

        var target = edit.Target;
        Parallel.For(area.Y, area.Y + area.Height, () => new int[area.Width], (y, _, places) =>
        {
            field.Row(y, area.X, places);
            var row = target.Row(y).Slice(area.X, area.Width);
            var before = original.Row(y).Slice(area.X, area.Width);
            if (whole) Full(row, before, places);
            else
                for (int i = 0; i < row.Length;)
                {
                    byte coverage = selection.Coverage(area.X + i, y);
                    if (coverage != 255)
                    {
                        row[i] = coverage == 0 ? before[i] : One(before[i], ramp[places[i]], coverage);
                        i++;
                        continue;
                    }
                    int end = i + 1;
                    while (end < row.Length && selection.Coverage(area.X + end, y) == 255) end++;
                    Full(row[i..end], before[i..end], places.AsSpan(i, end - i));
                    i = end;
                }
            return places;
        }, _ => { });

        void Full(Span<Bgra> row, ReadOnlySpan<Bgra> before, ReadOnlySpan<int> places)
        {
            // A local: reading a captured variable for every pixel is slow.
            var colors = ramp;
            if (solid)
                for (int i = 0; i < row.Length; i++) row[i] = colors[places[i]];
            else if (over)
                Over(row, before, places, prepared, ramp);
            else if (fade)
                for (int i = 0; i < row.Length; i++)
                {
                    var p = before[i];
                    row[i] = p with { A = (byte)((p.A * colors[places[i]].A + 127) / 255) };
                }
            else
                for (int i = 0; i < row.Length; i++) row[i] = One(before[i], ramp[places[i]], 255);
        }

        Bgra One(Bgra under, Bgra color, byte coverage)
        {
            if (fade)
            {
                // The ramp holds how much of the layer's own alpha is kept.
                int keep = 255 - (255 - color.A) * coverage / 255;
                return under with { A = (byte)((under.A * keep + 127) / 255) };
            }
            return overwrite
                ? PixelMath.Mix(under, color, coverage / 255f)
                : Blending.Blend(under, color, mode, coverage);
        }
    }

    /// <summary>A color's share of a blend, with blue and red side by side in one number.</summary>
    private static (uint BlueRed, uint Green, uint Under) Prepare(Bgra color) =>
        ((uint)(color.B | color.R << 16) * color.A, (uint)color.G * color.A, 255u - color.A);

    private static void Over(
        Span<Bgra> row, ReadOnlySpan<Bgra> before, ReadOnlySpan<int> places,
        (uint BlueRed, uint Green, uint Under)[] prepared, Bgra[] ramp)
    {
        var below = MemoryMarshal.Cast<Bgra, uint>(before);
        var into = MemoryMarshal.Cast<Bgra, uint>(row);
        for (int i = 0; i < into.Length; i++)
        {
            uint under = below[i];
            if (under < 0xFF000000u)
            {
                row[i] = Blending.Blend(before[i], ramp[places[i]], BlendMode.Normal, 255);
                continue;
            }
            var (blueRed, green, keep) = prepared[places[i]];
            // Both halves are divided by 255 with rounding at once.
            uint rb = (under & 0x00FF00FFu) * keep + blueRed + 0x00800080u;
            rb = (rb + ((rb >> 8) & 0x00FF00FFu)) >> 8 & 0x00FF00FFu;
            uint g = ((under >> 8) & 0xFFu) * keep + green + 128;
            g = (g + (g >> 8)) >> 8;
            into[i] = 0xFF000000u | rb | g << 8;
        }
    }

    /// <summary>The colors in equal steps, mixed with alpha multiplied in.</summary>
    private static Bgra[] ColorRamp(Bgra first, Bgra last) =>
        [.. Enumerable.Range(0, GradientField.Steps).Select(i =>
        {
            float t = i / (GradientField.Steps - 1f);
            return PixelMath.Mix(first, last, t);
        })];

    /// <summary>
    /// The share of the layer's alpha to keep, from the primary color's alpha down to what
    /// the secondary color's alpha leaves, so two opaque colors fade to nothing.
    /// </summary>
    private static Bgra[] AlphaRamp(Bgra first, Bgra last)
    {
        float from = first.A, to = 255 - last.A;
        return [.. Enumerable.Range(0, GradientField.Steps).Select(i =>
            new Bgra(0, 0, 0, (byte)(from + (to - from) * i / (GradientField.Steps - 1f) + 0.5f)))];
    }
}
