namespace Palitra.Core;

public static class Compositor
{
    private const int ParallelThreshold = 256 * 256;

    /// <summary>
    /// Writes the visible layers inside <paramref name="area"/> to a document-sized
    /// <paramref name="target"/>, at the same coordinates.
    /// </summary>
    public static void Render(Document document, RectI area, Surface target)
    {
        area = area.Intersect(document.CanvasBounds).Intersect(new RectI(0, 0, target.Width, target.Height));
        if (area.IsEmpty) return;

        var layers = document.Layers.Where(l => l.Visible && l.Opacity > 0).ToArray();

        void RenderRow(int y)
        {
            var row = target.Row(y).Slice(area.X, area.Width);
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
