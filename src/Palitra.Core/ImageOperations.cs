namespace Palitra.Core;

public enum Rotation { Clockwise90, CounterClockwise90, Half }

public enum Anchor { TopLeft, Top, TopRight, Left, Center, Right, BottomLeft, Bottom, BottomRight }

public enum Resampling { Smooth, Nearest }

/// <summary>Operations on the whole image. All of them clear the selection.</summary>
public sealed partial class Document
{
    public const int MaxDimension = 65535;
    public const long MaxPixels = 250_000_000;

    public static bool IsValidSize(int width, int height) =>
        width is > 0 and <= MaxDimension && height is > 0 and <= MaxDimension
        && (long)width * height <= MaxPixels;

    public void Crop(RectI area)
    {
        area = area.Intersect(CanvasBounds);
        if (area.IsEmpty || area == CanvasBounds) return;
        Replace("Crop", area.Width, area.Height, (layer, _) => Copy(layer.Surface, area));
    }

    /// <summary>Crops to the selection's bounds and makes unselected pixels transparent.</summary>
    public void CropToSelection()
    {
        if (Selection.IsEmpty) return;
        var selection = Selection.Mask;
        var area = selection.Bounds;
        Replace("Crop to selection", area.Width, area.Height, (layer, _) =>
        {
            var result = Copy(layer.Surface, area);
            for (int y = 0; y < area.Height; y++)
                for (int x = 0; x < area.Width; x++)
                {
                    var p = result[x, y];
                    byte coverage = selection.Coverage(area.X + x, area.Y + y);
                    result[x, y] = p with { A = (byte)((p.A * coverage + 127) / 255) };
                }
            return result;
        });
    }

    public void ResizeImage(int width, int height, Resampling resampling = Resampling.Smooth)
    {
        CheckSize(width, height);
        if (width == Width && height == Height) return;
        Replace("Resize image", width, height, (layer, _) => Resampler.Resize(layer.Surface, width, height, resampling));
    }

    /// <summary>Changes the canvas without scaling. New space on the bottom layer gets <paramref name="fill"/>.</summary>
    public void ResizeCanvas(int width, int height, Anchor anchor, Bgra fill)
    {
        CheckSize(width, height);
        if (width == Width && height == Height) return;
        int left = (width - Width) * ((int)anchor % 3) / 2;
        int top = (height - Height) * ((int)anchor / 3) / 2;

        Replace("Canvas size", width, height, (layer, index) =>
        {
            var result = new Surface(width, height);
            if (index == 0)
                for (int y = 0; y < height; y++) result.Row(y).Fill(fill);

            var kept = new RectI(left, top, Width, Height).Intersect(new RectI(0, 0, width, height));
            for (int y = kept.Y; y < kept.Y + kept.Height; y++)
                layer.Surface.Row(y - top).Slice(kept.X - left, kept.Width).CopyTo(result.Row(y)[kept.X..]);
            return result;
        });
    }

    public void Rotate(Rotation rotation)
    {
        var inverse = rotation switch
        {
            Rotation.Clockwise90 => Rotation.CounterClockwise90,
            Rotation.CounterClockwise90 => Rotation.Clockwise90,
            _ => Rotation.Half,
        };
        Reversible("Rotate", d => d.RotateAll(rotation), d => d.RotateAll(inverse));
    }

    public void FlipImage(bool horizontal)
    {
        Reversible(horizontal ? "Flip horizontal" : "Flip vertical", Flip, Flip);

        void Flip(Document d)
        {
            foreach (var layer in d._layers) layer.Surface.Flip(horizontal);
        }
    }

    private void RotateAll(Rotation rotation)
    {
        foreach (var layer in _layers) layer.Surface.Rotate(rotation);
        if (rotation != Rotation.Half) (Width, Height) = (Height, Width);
    }

    private void Replace(string name, int width, int height, Func<Layer, int, Surface> make)
    {
        CancelPendingEdit();
        Surface[] surfaces = [.. _layers.Select(make)];
        ChangeStructure(name, () =>
        {
            for (int i = 0; i < surfaces.Length; i++) _layers[i].Surface = surfaces[i];
            Width = width;
            Height = height;
            SetMask(SelectionMask.None);
        });
    }

    private static Surface Copy(Surface source, RectI area)
    {
        var result = new Surface(area.Width, area.Height);
        for (int y = 0; y < area.Height; y++)
            source.Row(area.Y + y).Slice(area.X, area.Width).CopyTo(result.Row(y));
        return result;
    }

    private static void CheckSize(int width, int height)
    {
        if (!IsValidSize(width, height))
            throw new ArgumentOutOfRangeException(nameof(width),
                $"{width} x {height} is not a usable image size. Each side can be 1 to {MaxDimension} pixels, "
                + $"{MaxPixels / 1_000_000} megapixels in total.");
    }
}
