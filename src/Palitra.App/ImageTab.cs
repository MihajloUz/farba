using Avalonia.Media.Imaging;
using Palitra.Core;

namespace Palitra.App;

/// <summary>One open image: the document, its view and the composited pixels.</summary>
public sealed class ImageTab
{
    private RectI _pending;

    public ImageTab(Document document, string? path, string name)
    {
        Document = document;
        Path = path;
        Name = name;
        Composite = new Surface(document.Width, document.Height);
        _pending = Whole;
        document.Invalidated += Invalidate;
    }

    public Document Document { get; }
    public string? Path { get; set; }
    public string Name { get; set; }
    public Viewport View { get; } = new();
    /// <summary>True for content that never came from a file and was not written yet.</summary>
    public bool Unsaved { get; set; }
    public bool IsDirty => Unsaved || Document.IsDirty;

    /// <summary>The last save that left something out, and the history step it was made at.</summary>
    public (Palitra.IO.SaveResult Result, string Path, object? Step)? Loss { get; set; }
    public object? Step => Document.History.Position == 0 ? null : Document.History.Entries[Document.History.Position - 1];
    public bool Placed { get; set; }
    /// <summary>True while the view is still the automatic fit, so it may be fitted again.</summary>
    public bool Fitted { get; set; }
    /// <summary>The settings this file was last saved with, so Ctrl+S does not ask again.</summary>
    public Palitra.IO.SaveOptions? SaveOptions { get; set; }
    public Surface Composite { get; private set; }
    public RectI Whole => new(0, 0, Document.Width, Document.Height);

    /// <summary>Only collects the area. Compositing happens on the next frame.</summary>
    public void Invalidate(RectI area)
    {
        _pending = _pending.Union(area);
        Invalidated?.Invoke();
    }

    public event Action? Invalidated;

    /// <summary>Composites what changed and returns that area.</summary>
    public RectI Compose()
    {
        if (Composite.Width != Document.Width || Composite.Height != Document.Height)
        {
            Composite = new Surface(Document.Width, Document.Height);
            _pending = Whole;
        }
        var area = _pending.Intersect(Whole);
        _pending = default;
        if (area.IsEmpty) return area;

        if (area == Whole)
        {
            Compositor.Render(Document, area, Composite);
            return area;
        }
        var part = new Surface(area.Width, area.Height);
        Compositor.Render(Document, area, part);
        for (var y = 0; y < area.Height; y++) part.Row(y).CopyTo(Composite.Row(area.Y + y)[area.X..]);
        return area;
    }

    public WriteableBitmap Thumbnail(int size)
    {
        var scale = Math.Min(1.0, (double)size / Math.Max(Composite.Width, Composite.Height));
        var small = new Surface(Math.Max(1, (int)(Composite.Width * scale)), Math.Max(1, (int)(Composite.Height * scale)));
        for (var y = 0; y < small.Height; y++)
            for (var x = 0; x < small.Width; x++)
                small[x, y] = Composite[x * Composite.Width / small.Width, y * Composite.Height / small.Height];
        return Bitmaps.FromSurface(small);
    }
}
