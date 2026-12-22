using Avalonia.Input;
using Avalonia.Threading;
using Palitra.Core;

namespace Palitra.App;

public sealed partial class MainWindow
{
    private int _untitled;
    private bool _closeConfirmed;
    private bool _asking;

    private Document Blank(int width, int height)
    {
        var document = new Document(width, height);
        var surface = document.Layers[0].Surface;
        for (var y = 0; y < height; y++) surface.Row(y).Fill(new Bgra(255, 255, 255, 255));
        return document;
    }

    private ImageTab AddTab(Document document, string? path)
    {
        var name = path is null ? $"Untitled {++_untitled}" : System.IO.Path.GetFileName(path);
        var tab = new ImageTab(document, path, name);
        tab.Invalidated += RefreshSoon;
        _tabs.Add(tab);
        Show(tab);
        return tab;
    }

    private async Task NewImage()
    {
        var clipboard = await _clipboard.Get();
        var size = await _dialogs.AskSize("New image", clipboard?.Width ?? 800, clipboard?.Height ?? 600);
        if (size is { } s) AddTab(Blank(s.Width, s.Height), null);
    }

    private async Task OpenPicked()
    {
        if (await _dialogs.PickOpen() is { } path) await Open(path);
    }

    public async Task Open(string path)
    {
        Document document;
        try
        {
            document = _backend.Load(path);
        }
        catch (Exception e)
        {
            await _dialogs.ShowError($"Could not open {System.IO.Path.GetFileName(path)}. {e.Message}");
            return;
        }
        AddTab(document, System.IO.Path.GetFullPath(path));
    }

    /// <summary>Returns false if the image was not written.</summary>
    private async Task<bool> TrySave(ImageTab tab, string? path)
    {
        path ??= await _dialogs.PickSave(SuggestedName(tab));
        if (path is null) return false;
        try
        {
            _backend.Save(tab.Document, path);
        }
        catch (Exception e)
        {
            await _dialogs.ShowError($"Could not save {System.IO.Path.GetFileName(path)}. {e.Message}");
            return false;
        }
        tab.Path = path;
        tab.Name = System.IO.Path.GetFileName(path);
        return true;
    }

    private static string SuggestedName(ImageTab tab) =>
        System.IO.Path.GetFileNameWithoutExtension(tab.Name) + (tab.Document.Layers.Count > 1 ? ".palitra" : ".png");

    private Task Save(ImageTab tab) => TrySave(tab, tab.Path);

    private async Task SaveAs(ImageTab tab)
    {
        if (await _dialogs.PickSave(tab.Path is null ? SuggestedName(tab) : tab.Name) is { } path)
            await TrySave(tab, path);
    }

    private async Task SaveAll()
    {
        foreach (var tab in _tabs.Where(t => t.Document.IsDirty).ToList())
        {
            Show(tab);
            if (!await TrySave(tab, tab.Path)) return;
        }
    }

    /// <summary>Returns true if the tab's work is saved or the user chose to drop it.</summary>
    private async Task<bool> MayClose(ImageTab tab)
    {
        if (!tab.Document.IsDirty) return true;
        Show(tab);
        return await _dialogs.AskUnsaved(tab.Name) switch
        {
            CloseChoice.Save => await TrySave(tab, tab.Path),
            CloseChoice.Discard => true,
            _ => false,
        };
    }

    private async Task CloseTab(ImageTab tab)
    {
        if (_asking || !_tabs.Contains(tab)) return;
        _asking = true;
        try
        {
            if (!await MayClose(tab)) return;
        }
        finally
        {
            _asking = false;
        }
        var index = _tabs.IndexOf(tab);
        tab.Invalidated -= RefreshSoon;
        _tabs.Remove(tab);
        if (_tabs.Count == 0) AddTab(Blank(800, 600), null);
        else if (tab == ActiveTab) Show(_tabs[Math.Min(index, _tabs.Count - 1)]);
        RefreshAll();
    }

    private async Task ConfirmClose()
    {
        _asking = true;
        try
        {
            foreach (var tab in _tabs.ToList())
                if (!await MayClose(tab)) return;
        }
        finally
        {
            _asking = false;
        }
        _closeConfirmed = true;
        Close();
    }

    private async Task Copy(bool merged) => await _clipboard.Set(ActiveDocument.CopySelection(merged));

    private async Task Cut()
    {
        await Copy(false);
        ActiveDocument.EraseSelection(new Bgra(255, 255, 255, 0));
    }

    /// <summary>Where a paste lands: the top left visible pixel of the image.</summary>
    private (int X, int Y) PasteCorner()
    {
        var at = ActiveTab.View.ToImage(default);
        return ((int)Math.Clamp(Math.Ceiling(at.X), 0, ActiveDocument.Width - 1),
            (int)Math.Clamp(Math.Ceiling(at.Y), 0, ActiveDocument.Height - 1));
    }

    private async Task Paste(bool newLayer)
    {
        if (await _clipboard.Get() is not { } pixels) return;
        var (x, y) = PasteCorner();
        var document = ActiveDocument;
        if (newLayer) document.AddLayer($"Layer {document.Layers.Count + 1}", pixels, x, y);
        else document.Paste(pixels, x, y);
        SelectTool("move-pixels");
    }

    private async Task PasteAsImage()
    {
        if (await _clipboard.Get() is not { } pixels) return;
        AddTab(new Document(pixels.Width, pixels.Height, [new Layer("Background", pixels)]), null);
    }

    private async Task ImportLayer()
    {
        if (await _dialogs.PickOpen() is not { } path) return;
        var source = _backend.Load(path);
        var name = System.IO.Path.GetFileNameWithoutExtension(path);
        ActiveDocument.AddLayer(name, source.CopySelection(merged: true), 0, 0);
    }

    /// <summary>Shows the wait cursor while a long change runs on a large image.</summary>
    private async Task Busy(Action change)
    {
        var large = (long)ActiveDocument.Width * ActiveDocument.Height > 1_000_000;
        if (large)
        {
            Cursor = new Cursor(StandardCursorType.Wait);
            // Let the cursor reach the screen before the UI thread is taken.
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
        try
        {
            change();
        }
        finally
        {
            if (large) Cursor = Cursor.Default;
        }
    }

    private async Task ResizeImage()
    {
        var document = ActiveDocument;
        if (await _dialogs.AskResize(document.Width, document.Height) is { } r)
            await Busy(() => document.Resize(r.Width, r.Height, r.Mode));
    }

    private async Task ResizeCanvas()
    {
        var document = ActiveDocument;
        if (await _dialogs.AskCanvas(document.Width, document.Height) is not { } c) return;
        var fill = c.Fill switch
        {
            CanvasFill.Primary => Context.Primary,
            CanvasFill.Secondary => Context.Secondary,
            CanvasFill.White => new Bgra(255, 255, 255, 255),
            CanvasFill.Black => new Bgra(0, 0, 0, 255),
            _ => default,
        };
        await Busy(() => document.ResizeCanvas(c.Width, c.Height, c.Anchor, fill));
    }

    private Task DeleteLayer()
    {
        var document = ActiveDocument;
        if (document.Layers.Count > 1) document.DeleteLayer(document.ActiveLayerIndex);
        return Task.CompletedTask;
    }

    private Task MergeDown()
    {
        var document = ActiveDocument;
        if (document.ActiveLayerIndex > 0) document.MergeLayerDown(document.ActiveLayerIndex);
        return Task.CompletedTask;
    }

    private Task ToggleVisibility()
    {
        var document = ActiveDocument;
        var layer = document.Layers[document.ActiveLayerIndex];
        document.SetLayerProperties(document.ActiveLayerIndex, Properties(layer) with { Visible = !layer.Visible });
        return Task.CompletedTask;
    }

    private async Task EditLayer()
    {
        var document = ActiveDocument;
        var index = document.ActiveLayerIndex;
        if (await _dialogs.AskLayer(Properties(document.Layers[index])) is { } properties)
            document.SetLayerProperties(index, properties);
    }

    private Task GoToLayer(int by)
    {
        var document = ActiveDocument;
        document.ActiveLayerIndex = Math.Clamp(document.ActiveLayerIndex + by, 0, document.Layers.Count - 1);
        return Task.CompletedTask;
    }
}
