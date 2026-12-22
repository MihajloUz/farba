namespace Palitra.Core;

public sealed partial class Document
{
    /// <summary>
    /// The pixels inside the selection's bounds, or the whole canvas without a selection.
    /// Partly selected pixels get proportionally less alpha.
    /// </summary>
    public Surface CopySelection(bool merged)
    {
        var area = Selection.IsEmpty ? CanvasBounds : Selection.Bounds;
        Surface result;
        if (merged)
        {
            result = new Surface(area.Width, area.Height);
            Compositor.Render(this, area, result);
        }
        else
        {
            result = Copy(_layers[ActiveLayerIndex].Surface, area);
        }

        if (!Selection.IsEmpty) Mask(result, area, Selection.Mask);
        return result;
    }

    /// <summary>Puts <paramref name="replacement"/> in the selected pixels and deselects.</summary>
    public void EraseSelection(Bgra replacement)
    {
        if (Selection.IsEmpty) return;
        Overwrite("Erase selection", replacement, deselect: true);
    }

    /// <summary>Colors the selected pixels, or the whole layer without a selection.</summary>
    public void FillSelection(Bgra color) => Overwrite("Fill selection", color, deselect: false);

    /// <summary>Blends pixels into the active layer at (x, y) and selects where they landed.</summary>
    public void Paste(Surface pixels, int x, int y)
    {
        var area = new RectI(x, y, pixels.Width, pixels.Height).Intersect(CanvasBounds);
        if (area.IsEmpty) return;

        using var edit = BeginEdit("Paste");
        edit.Touch(area);
        for (int row = area.Y; row < area.Y + area.Height; row++)
            Blending.BlendRow(
                edit.Target.Row(row).Slice(area.X, area.Width),
                pixels.Row(row - y).Slice(area.X - x, area.Width),
                BlendMode.Normal, 255);

        SetMask(SelectionData.Create(Width, Height, (px, py) =>
            px >= area.X && py >= area.Y && px < area.X + area.Width && py < area.Y + area.Height
                ? (byte)255 : (byte)0));
        edit.Commit();
    }

    private void Overwrite(string name, Bgra color, bool deselect)
    {
        var selection = Selection.Mask;
        var area = Selection.IsEmpty ? CanvasBounds : Selection.Bounds;

        using var edit = BeginEdit(name);
        edit.Touch(area);
        for (int y = area.Y; y < area.Y + area.Height; y++)
        {
            var row = edit.Target.Row(y);
            for (int x = area.X; x < area.X + area.Width; x++)
                row[x] = Mix(row[x], color, selection.Coverage(x, y));
        }
        if (deselect) SetMask(SelectionData.None);
        edit.Commit();
    }

    /// <summary>Goes from one pixel to another by <paramref name="amount"/> out of 255, weighting color by alpha.</summary>
    private static Bgra Mix(Bgra from, Bgra to, byte amount)
    {
        if (amount == 0) return from;
        if (amount == 255) return to;

        int fromWeight = from.A * (255 - amount);
        int toWeight = to.A * amount;
        int total = fromWeight + toWeight;
        if (total == 0) return from;

        byte Channel(byte a, byte b) => (byte)((a * fromWeight + b * toWeight + total / 2) / total);
        return new Bgra(
            Channel(from.B, to.B), Channel(from.G, to.G), Channel(from.R, to.R),
            (byte)((total + 127) / 255));
    }

    private static void Mask(Surface pixels, RectI area, SelectionData selection)
    {
        for (int y = 0; y < area.Height; y++)
        {
            var row = pixels.Row(y);
            for (int x = 0; x < area.Width; x++)
            {
                byte coverage = selection.Coverage(area.X + x, area.Y + y);
                row[x] = row[x] with { A = (byte)((row[x].A * coverage + 127) / 255) };
            }
        }
    }
}
