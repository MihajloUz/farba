using Palitra.Core;

namespace Palitra.Tools.Handles;

/// <summary>What a press on or around a box takes hold of.</summary>
internal enum BoxGesture { Move, Scale, Rotate, Pivot }

/// <summary>
/// The handles of a box that can be moved, scaled and turned: where they are, what a press
/// hits, and the transform a drag produces.
/// </summary>
internal static class BoxHandles
{
    // Screen pixels.
    private const double HandleRadius = 6;
    private const double RotateMargin = 24;

    private static readonly (int X, int Y)[] HandleSides =
        [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];

    /// <summary>The outline, the eight scale handles and the rotation center.</summary>
    public static ToolOverlay Overlay(RectI box, BoxTransform t, (double X, double Y) pivot)
    {
        double halfW = box.Width * t.ScaleX / 2, halfH = box.Height * t.ScaleY / 2;
        var handles = HandleSides
            .Select(side => t.ToImage(side.X * halfW, side.Y * halfH))
            .Select(p => new ToolHandle(p.X, p.Y, HandleKind.Scale))
            .ToList();
        handles.Add(new ToolHandle(pivot.X, pivot.Y, HandleKind.RotationCenter));
        return new ToolOverlay(
            [t.ToImage(-halfW, -halfH), t.ToImage(halfW, -halfH), t.ToImage(halfW, halfH), t.ToImage(-halfW, halfH)],
            handles);
    }

    /// <summary>True when the point is beyond the box and the margin around it that rotates.</summary>
    public static bool IsFar(RectI box, BoxTransform t, double x, double y, double imagePixelsPerScreenPixel)
    {
        var (localX, localY) = t.Unturn(x - t.CenterX, y - t.CenterY);
        double margin = RotateMargin * imagePixelsPerScreenPixel;
        return Math.Abs(localX) > Math.Abs(box.Width * t.ScaleX / 2) + margin
            || Math.Abs(localY) > Math.Abs(box.Height * t.ScaleY / 2) + margin;
    }

    /// <summary>The side is (0, 0) unless the gesture is a scale.</summary>
    public static (BoxGesture Gesture, int SideX, int SideY) HitTest(
        RectI box, BoxTransform t, (double X, double Y) pivot, ToolInput input, double imagePixelsPerScreenPixel)
    {
        double halfW = box.Width * t.ScaleX / 2, halfH = box.Height * t.ScaleY / 2;
        var (localX, localY) = t.Unturn(input.X - t.CenterX, input.Y - t.CenterY);
        double outsideX = Math.Abs(localX) - Math.Abs(halfW), outsideY = Math.Abs(localY) - Math.Abs(halfH);
        bool inside = outsideX <= 0 && outsideY <= 0;

        double screen = imagePixelsPerScreenPixel;
        double radius = HandleRadius * screen;
        // Inside a small box the handles must leave room to take hold of the middle.
        if (inside) radius = Math.Min(radius, Math.Min(Math.Abs(halfW), Math.Abs(halfH)) / 3);
        bool Near((double X, double Y) p) => Math.Abs(p.X - input.X) <= radius && Math.Abs(p.Y - input.Y) <= radius;

        if (!input.Secondary && Near(pivot)) return (BoxGesture.Pivot, 0, 0);
        if (!input.Secondary && HandleSides.FirstOrDefault(h => Near(t.ToImage(h.X * halfW, h.Y * halfH))) is var hit && hit != default)
            return (BoxGesture.Scale, hit.X, hit.Y);
        if (input.Secondary || (!inside && Math.Max(outsideX, outsideY) <= RotateMargin * screen))
            return (BoxGesture.Rotate, 0, 0);
        return (BoxGesture.Move, 0, 0);
    }

        /// <summary>The transform after dragging the handle on side (sideX, sideY) to the pointer.</summary>
    public static BoxTransform Scaled(RectI box, BoxTransform start, int sideX, int sideY, ToolInput input)
    {
        var (localX, localY) = start.Unturn(input.X - start.CenterX, input.Y - start.CenterY);
        // With Alt the middle stays put; otherwise the opposite side does.
        double anchorX = input.Alt ? 0 : -sideX * box.Width * start.ScaleX / 2;
        double anchorY = input.Alt ? 0 : -sideY * box.Height * start.ScaleY / 2;
        double reach = input.Alt ? 0.5 : 1;

        double scaleX = sideX == 0 ? start.ScaleX : (localX - anchorX) * sideX / (box.Width * reach);
        double scaleY = sideY == 0 ? start.ScaleY : (localY - anchorY) * sideY / (box.Height * reach);

        if (input.Shift)
        {
            double x = Math.Abs(scaleX / start.ScaleX), y = Math.Abs(scaleY / start.ScaleY);
            double factor = sideX == 0 ? y : sideY == 0 ? x : Math.Max(x, y);
            scaleX = Math.CopySign(start.ScaleX * factor, sideX == 0 ? start.ScaleX : scaleX);
            scaleY = Math.CopySign(start.ScaleY * factor, sideY == 0 ? start.ScaleY : scaleY);
        }

        // Never thinner than one pixel, which also avoids dividing by zero.
        scaleX = Math.CopySign(Math.Max(Math.Abs(scaleX), 1.0 / box.Width), scaleX);
        scaleY = Math.CopySign(Math.Max(Math.Abs(scaleY), 1.0 / box.Height), scaleY);

        double middleX = input.Alt || sideX == 0 ? 0 : anchorX + sideX * box.Width * scaleX / 2;
        double middleY = input.Alt || sideY == 0 ? 0 : anchorY + sideY * box.Height * scaleY / 2;
        var (centerX, centerY) = start.ToImage(middleX, middleY);
        return start with { CenterX = centerX, CenterY = centerY, ScaleX = scaleX, ScaleY = scaleY };
    }

    /// <summary>The transform after turning about the pivot from (fromX, fromY) to the pointer.</summary>
    public static BoxTransform Rotated(
        BoxTransform start, (double X, double Y)? pivot, double fromX, double fromY, ToolInput input)
    {
        var (px, py) = pivot ?? (start.CenterX, start.CenterY);
        double angle = start.Angle
            + Math.Atan2(input.Y - py, input.X - px) - Math.Atan2(fromY - py, fromX - px);
        if (input.Shift) angle = Math.Round(angle / (Math.PI / 12)) * (Math.PI / 12);
        angle = Math.IEEERemainder(angle, 2 * Math.PI);

        var (dx, dy) = (start with { Angle = angle - start.Angle }).Turn(start.CenterX - px, start.CenterY - py);
        return start with { CenterX = px + dx, CenterY = py + dy, Angle = angle };
    }
}
