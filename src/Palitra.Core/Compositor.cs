namespace Palitra.Core;

public static class Compositor
{
    private const int ParallelThreshold = 256 * 256;

    /// <summary>
    /// Writes the visible layers inside <paramref name="area"/> to <paramref name="target"/>,
    /// with pixel (area.X, area.Y) at target[0, 0].
    /// </summary>
    public static void Render(Document document, RectI area, Surface target)
    {
        if (area.IsEmpty) return;
        if (area.Intersect(document.CanvasBounds) != area)
            throw new ArgumentException("The area reaches outside the document.", nameof(area));
        if (target.Width < area.Width || target.Height < area.Height)
            throw new ArgumentException("The target is smaller than the area.", nameof(target));

        var layers = document.Layers.Where(l => l.Visible && l.Opacity > 0).ToArray();

        void RenderRow(int y)
        {
            var row = target.Row(y - area.Y)[..area.Width];
            row.Clear();
            foreach (var layer in layers)
                Blending.BlendRow(row, layer.Surface.Row(y).Slice(area.X, area.Width), layer.BlendMode, layer.Opacity);
        }

        if ((long)area.Width * area.Height >= ParallelThreshold)
            Parallel.For(area.Y, area.Y + area.Height, RenderRow);
        else
            for (int y = area.Y; y < area.Y + area.Height; y++) RenderRow(y);
    }
}
