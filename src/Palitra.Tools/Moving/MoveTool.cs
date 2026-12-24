using Palitra.Core;
using Palitra.Tools.Handles;

namespace Palitra.Tools.Moving;

/// <summary>
/// Move, scale and rotate with handles. One history step covers everything from the first
/// change to <see cref="Finish"/>, and every change is computed from the originals.
/// </summary>
public abstract class MoveTool : ITool
{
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
        BoxGesture Gesture, double X, double Y, BoxTransform From, (double X, double Y)? Pivot, int SideX, int SideY,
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
            return BoxHandles.Overlay(s.Box, t, s.Pivot ?? (t.CenterX, t.CenterY));
        }
    }

    public void PointerDown(ToolInput input)
    {
        if (_drag is not null || Current() is not { } s) return;
        _session = s;
        var t = s.Transform;
        var (gesture, sideX, sideY) = BoxHandles.HitTest(
            s.Box, t, s.Pivot ?? (t.CenterX, t.CenterY), input, Context.ImagePixelsPerScreenPixel);
        _drag = new Drag(gesture, input.X, input.Y, t, s.Pivot, sideX, sideY, input.Ctrl, s.Copy);
    }

    public void PointerMove(ToolInput input)
    {
        if (_drag is not { } drag || _session is not { } s) return;
        double dx = input.X - drag.X, dy = input.Y - drag.Y;
        switch (drag.Gesture)
        {
            case BoxGesture.Pivot:
                var start = drag.Pivot ?? (drag.From.CenterX, drag.From.CenterY);
                s.Pivot = (start.X + dx, start.Y + dy);
                break;
            case BoxGesture.Move:
                // Whole pixels, so that a plain move copies pixels exactly.
                (dx, dy) = (Math.Round(dx), Math.Round(dy));
                // A Ctrl-click, or a Ctrl drag brought back, leaves the mode as it was.
                s.Copy = drag.WasCopy || (drag.Ctrl && (dx, dy) != (0, 0));
                Change(s, drag.From with { CenterX = drag.From.CenterX + dx, CenterY = drag.From.CenterY + dy });
                if (drag.Pivot is { } p) s.Pivot = (p.X + dx, p.Y + dy);
                break;
            case BoxGesture.Scale:
                Change(s, BoxHandles.Scaled(s.Box, drag.From, drag.SideX, drag.SideY, input));
                break;
            case BoxGesture.Rotate:
                Change(s, BoxHandles.Rotated(drag.From, drag.Pivot, drag.X, drag.Y, input));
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
}
