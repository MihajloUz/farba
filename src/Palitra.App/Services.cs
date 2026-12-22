using Avalonia.Input.Platform;
using Palitra.Core;
using Palitra.IO;
using Palitra.Tools.Drawing;
using Palitra.Tools.Moving;
using Palitra.Tools.Selecting;
using Palitra.Tools.Vector;

namespace Palitra.App;

/// <summary>File and tool access, behind an interface so tests can make them fail.</summary>
public interface IBackend
{
    Task<Document> Load(string path);
    /// <summary>Writes the file. Only a complete save marks the document clean.</summary>
    Task<SaveResult> Save(Document document, string path, SaveOptions options);
    ITool? CreateTool(string id, ToolContext context);
}

public sealed class Engine : IBackend
{
    public Task<Document> Load(string path) => Task.Run(() => ImageFile.Load(path));

    public Task<SaveResult> Save(Document document, string path, SaveOptions options) =>
        Task.Run(() => ImageFile.Save(document, path, options));

    public ITool? CreateTool(string id, ToolContext context) => id switch
    {
        "pencil" => new PencilTool(context),
        "brush" => new BrushTool(context),
        "eraser" => new EraserTool(context),
        "fill" => new FillTool(context),
        "color-picker" => new ColorPickerTool(context),
        "select-rectangle" => new RectangleSelectTool(context),
        "select-ellipse" => new EllipseSelectTool(context),
        "select-lasso" => new LassoSelectTool(context),
        "magic-wand" => new MagicWandTool(context),
        "move-pixels" => new MovePixelsTool(context),
        "move-selection" => new MoveSelectionTool(context),
        "text" => new TextTool(context),
        "gradient" => new GradientTool(context),
        "clone-stamp" => new CloneStampTool(context),
        "recolor" => new RecolorTool(context),
        "line" => new LineTool(context),
        "shapes" => new ShapeTool(context),
        _ => null,
    };
}

public interface IImageClipboard
{
    Task Set(Surface pixels);
    Task<Surface?> Get();
    Task SetText(string text);
    Task<string?> GetText();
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

    public async Task SetText(string text)
    {
        if (clipboard() is { } c) await c.SetTextAsync(text);
    }

    public async Task<string?> GetText() => clipboard() is { } c ? await c.TryGetTextAsync() : null;
}
