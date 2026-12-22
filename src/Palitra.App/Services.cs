using Avalonia.Input.Platform;
using Palitra.Core;

namespace Palitra.App;

/// <summary>The parts of IO and Tools that the app cannot call directly yet.</summary>
public interface IBackend
{
    Document Load(string path);
    /// <summary>Writes the file and marks the document clean.</summary>
    void Save(Document document, string path);
    ITool? CreateTool(string id, ToolContext context);
}

/// <summary>Stand-in until the IO and Tools branches are merged.</summary>
public sealed class PendingBackend : IBackend
{
    private static NotSupportedException Missing(string what) =>
        new($"{what} is not available in this build yet.");

    public Document Load(string path) => throw Missing("Opening files");
    public void Save(Document document, string path) => throw Missing("Saving");
    public ITool? CreateTool(string id, ToolContext context) => null;
}

public interface IImageClipboard
{
    Task Set(Surface pixels);
    Task<Surface?> Get();
}

public sealed class SystemClipboard(Func<IClipboard?> clipboard) : IImageClipboard
{
    public async Task Set(Surface pixels)
    {
        // The clipboard can read the bitmap later, so it is not disposed here.
        if (clipboard() is { } c) await c.SetBitmapAsync(Bitmaps.FromSurface(pixels));
    }

    public async Task<Surface?> Get()
    {
        if (clipboard() is not { } c) return null;
        using var bitmap = await c.TryGetBitmapAsync();
        return bitmap is null ? null : Bitmaps.ToSurface(bitmap);
    }
}
