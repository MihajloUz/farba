using Palitra.Core;

namespace Palitra.Tools.Moving;

/// <summary>
/// Move, scale and rotate with handles. One history step covers everything from the first
/// change to <see cref="Finish"/>, and every change is computed from the originals.
/// </summary>
public abstract class MoveTool : ITool
{
    // Screen pixels.
    private const double HandleRadius = 6;
    private const double RotateMargin = 24;

    private static readonly (int X, int Y)[] HandleSides =
        [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];

    private enum Gesture { Move, Scale, Rotate, Pivot }

    private protected sealed class Session
    {
        public required Document Document;
        public required RectI Box;
        public BoxTransform Transform;
        /// <summary>Null while the rotation center stays in the middle of the box.</summary>
        public (double X, double Y)? Pivot;
        public IEditTransaction? Edit;
        public bool Copy;
        /// <summary>The settings the edit was last drawn with.</summary>
        public object? Settings;

        public BoxTransform Start => new(Box.X + Box.Width / 2.0, Box.Y + Box.Height / 2.0, 1, 1, 0);
        public bool Unchanged => Transform == Start;
    }

    private sealed record Drag(
        Gesture Gesture, double X, double Y, BoxTransform From, (double X, double Y)? Pivot, int SideX, int SideY,
        bool Ctrl, bool WasCopy);

    private Session? _session;
    private Drag? _drag;

    private protected MoveTool(ToolContext context) => Context = context;

    public abstract string Id { get; }
    private protected ToolContext Context { get; }

    public bool HasLiveEdit => _session?.Edit is not null;

    public double? Angle => _session is { Edit: not null } s ? s.Transform.Angle * 180 / Math.PI : null;

    /// <summary>The box this tool would act on, or null when there is nothing to move.</summary>
    private protected abstract RectI? BoxOf(Document document);

    /// <summary>Takes copies of the originals. Called once, just after the edit begins.</summary>
    private protected abstract void Capture(Session session);

    /// <summary>The tool settings that change the result. A live edit is redrawn when they do.</summary>
    private protected abstract object Settings { get; }

    /// <summary>Called on every change, including during a drag.</summary>
    private protected virtual void Preview(Session session) { }

    /// <summary>Called when a drag or nudge ends.</summary>
    private protected abstract void Settle(Session session);

    private protected abstract string EntryName { get; }

    public ToolOverlay? Overlay
    {
        get
        {
            if (Current() is not { } s) return null;
            var t = s.Transform;
            double halfW = s.Box.Width * t.ScaleX / 2, halfH = s.Box.Height * t.ScaleY / 2;
            var handles = HandleSides
                .Select(side => t.ToImage(side.X * halfW, side.Y * halfH))
                .Select(p => new ToolHandle(p.X, p.Y, HandleKind.Scale))
                .ToList();
            var pivot = s.Pivot ?? (t.CenterX, t.CenterY);
            handles.Add(new ToolHandle(pivot.X, pivot.Y, HandleKind.RotationCenter));
            return new ToolOverlay(
                [t.ToImage(-halfW, -halfH), t.ToImage(halfW, -halfH), t.ToImage(halfW, halfH), t.ToImage(-halfW, halfH)],
                handles);
        }
    }

    public void PointerDown(ToolInput input)
    {
        if (_drag is not null || Current() is not { } s) return;
        _session = s;
        var t = s.Transform;
        double halfW = s.Box.Width * t.ScaleX / 2, halfH = s.Box.Height * t.ScaleY / 2;
        var (localX, localY) = t.Unturn(input.X - t.CenterX, input.Y - t.CenterY);
        double outsideX = Math.Abs(localX) - Math.Abs(halfW), outsideY = Math.Abs(localY) - Math.Abs(halfH);
        bool inside = outsideX <= 0 && outsideY <= 0;

        double screen = Context.ImagePixelsPerScreenPixel;
        double radius = HandleRadius * screen;
        // Inside a small box the handles must leave room to take hold of the middle.
        if (inside) radius = Math.Min(radius, Math.Min(Math.Abs(halfW), Math.Abs(halfH)) / 3);
        bool Near((double X, double Y) p) => Math.Abs(p.X - input.X) <= radius && Math.Abs(p.Y - input.Y) <= radius;

        var gesture = Gesture.Move;
        var side = (X: 0, Y: 0);
        var pivot = s.Pivot ?? (t.CenterX, t.CenterY);
        if (!input.Secondary && Near(pivot)) gesture = Gesture.Pivot;
        else if (!input.Secondary && HandleSides.FirstOrDefault(h => Near(t.ToImage(h.X * halfW, h.Y * halfH))) is var hit && hit != default)
            (gesture, side) = (Gesture.Scale, hit);
        else if (input.Secondary || (!inside && Math.Max(outsideX, outsideY) <= RotateMargin * screen))
            gesture = Gesture.Rotate;

        _drag = new Drag(gesture, input.X, input.Y, t, s.Pivot, side.X, side.Y, input.Ctrl, s.Copy);
    }

    public void PointerMove(ToolInput input)
    {
        if (_drag is not { } drag || _session is not { } s) return;
        double dx = input.X - drag.X, dy = input.Y - drag.Y;
        switch (drag.Gesture)
        {
            case Gesture.Pivot:
                var start = drag.Pivot ?? (drag.From.CenterX, drag.From.CenterY);
                s.Pivot = (start.X + dx, start.Y + dy);
                break;
            case Gesture.Move:
                // Whole pixels, so that a plain move copies pixels exactly.
                (dx, dy) = (Math.Round(dx), Math.Round(dy));
                // A Ctrl-click, or a Ctrl drag brought back, leaves the mode as it was.
                s.Copy = drag.WasCopy || (drag.Ctrl && (dx, dy) != (0, 0));
                Change(s, drag.From with { CenterX = drag.From.CenterX + dx, CenterY = drag.From.CenterY + dy });
                if (drag.Pivot is { } p) s.Pivot = (p.X + dx, p.Y + dy);
                break;
            case Gesture.Scale:
                Change(s, Scaled(s.Box, drag, input));
                break;
            case Gesture.Rotate:
                Change(s, Rotated(drag, input));
                break;
        }
    }

    public void PointerUp(ToolInput input)
    {
        if (_drag is null) return;
        PointerMove(input);
        _drag = null;
        if (_session is { Edit: not null } s) Settle(s);
    }

    public bool Nudge(int dx, int dy)
    {
        if (Current() is not { } s) return false;
        _session = s;
        Change(s, s.Transform with { CenterX = s.Transform.CenterX + dx, CenterY = s.Transform.CenterY + dy });
        if (s.Pivot is { } p) s.Pivot = (p.X + dx, p.Y + dy);
        if (s.Edit is not null) Settle(s);
        return true;
    }

    public void Finish()
    {
        if (_session is { Edit: { } edit } s)
        {
            Settle(s);
            // Back where it started: restoring is exact, redrawing might not be.
            if (s.Unchanged) edit.Dispose();
            else edit.Commit();
        }
        End();
    }

    public void Cancel()
    {
        _session?.Edit?.Dispose();
        End();
    }

    private void End()
    {
        Context.SettingsChanged -= OnSettingsChanged;
        _session = null;
        _drag = null;
    }

    private void OnSettingsChanged()
    {
        if (_session is not { Edit: not null } s || Settings.Equals(s.Settings)) return;
        s.Settings = Settings;
        Preview(s);
        if (_drag is null) Settle(s);
    }

    /// <summary>The live session, or a fresh look at what could be moved.</summary>
    private Session? Current()
    {
        if (_session is { } live && (live.Edit is not null || _drag is not null)) return live;

        var document = Context.Document;
        if (BoxOf(document) is not { } box) return null;
        // An idle session only remembers the rotation center, and only for the same box.
        if (_session is { } idle && idle.Document == document && idle.Box == box) return idle;

        var fresh = new Session { Document = document, Box = box };
        fresh.Transform = fresh.Start;
        return fresh;
    }

    private void Change(Session s, BoxTransform transform)
    {
        if (transform == s.Transform) return;
        if (s.Edit is null)
        {
            s.Edit = s.Document.BeginEdit(EntryName);
            Capture(s);
            s.Settings = Settings;
            Context.SettingsChanged += OnSettingsChanged;
        }
        s.Transform = transform;
        Preview(s);
    }

    private static BoxTransform Scaled(RectI box, Drag drag, ToolInput input)
    {
        var start = drag.From;
        var (localX, localY) = start.Unturn(input.X - start.CenterX, input.Y - start.CenterY);
        // With Alt the middle stays put; otherwise the opposite side does.
        double anchorX = input.Alt ? 0 : -drag.SideX * box.Width * start.ScaleX / 2;
        double anchorY = input.Alt ? 0 : -drag.SideY * box.Height * start.ScaleY / 2;
        double reach = input.Alt ? 0.5 : 1;

        double scaleX = drag.SideX == 0 ? start.ScaleX : (localX - anchorX) * drag.SideX / (box.Width * reach);
        double scaleY = drag.SideY == 0 ? start.ScaleY : (localY - anchorY) * drag.SideY / (box.Height * reach);

        if (input.Shift)
        {
            double x = Math.Abs(scaleX / start.ScaleX), y = Math.Abs(scaleY / start.ScaleY);
            double factor = drag.SideX == 0 ? y : drag.SideY == 0 ? x : Math.Max(x, y);
            scaleX = Math.CopySign(start.ScaleX * factor, drag.SideX == 0 ? start.ScaleX : scaleX);
            scaleY = Math.CopySign(start.ScaleY * factor, drag.SideY == 0 ? start.ScaleY : scaleY);
        }

        // Never thinner than one pixel, which also avoids dividing by zero.
        scaleX = Math.CopySign(Math.Max(Math.Abs(scaleX), 1.0 / box.Width), scaleX);
        scaleY = Math.CopySign(Math.Max(Math.Abs(scaleY), 1.0 / box.Height), scaleY);

        double middleX = input.Alt || drag.SideX == 0 ? 0 : anchorX + drag.SideX * box.Width * scaleX / 2;
        double middleY = input.Alt || drag.SideY == 0 ? 0 : anchorY + drag.SideY * box.Height * scaleY / 2;
        var (centerX, centerY) = start.ToImage(middleX, middleY);
        return start with { CenterX = centerX, CenterY = centerY, ScaleX = scaleX, ScaleY = scaleY };
    }

    private static BoxTransform Rotated(Drag drag, ToolInput input)
    {
        var start = drag.From;
        var (px, py) = drag.Pivot ?? (start.CenterX, start.CenterY);
        double angle = start.Angle
            + Math.Atan2(input.Y - py, input.X - px) - Math.Atan2(drag.Y - py, drag.X - px);
        if (input.Shift) angle = Math.Round(angle / (Math.PI / 12)) * (Math.PI / 12);
        angle = Math.IEEERemainder(angle, 2 * Math.PI);

        var (dx, dy) = (start with { Angle = angle - start.Angle }).Turn(start.CenterX - px, start.CenterY - py);
        return start with { CenterX = px + dx, CenterY = py + dy, Angle = angle };
    }
}
