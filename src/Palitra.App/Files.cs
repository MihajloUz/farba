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
            document = _ops.Load(path);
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
            _ops.Save(tab.Document, path);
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
        foreach (var tab in _tabs.Where(t => _ops.IsDirty(t.Document)).ToList())
        {
            Show(tab);
            if (!await TrySave(tab, tab.Path)) return;
        }
    }

    /// <summary>Returns true if the tab's work is saved or the user chose to drop it.</summary>
    private async Task<bool> MayClose(ImageTab tab)
    {
        if (!_ops.IsDirty(tab.Document)) return true;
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

    private async Task Copy(bool merged) => await _clipboard.Set(_ops.Copy(ActiveDocument, merged));

    private async Task Cut()
    {
        await Copy(false);
        _ops.Erase(ActiveDocument, new Bgra(255, 255, 255, 0));
    }

    private async Task Paste(bool newLayer)
    {
        if (await _clipboard.Get() is not { } pixels) return;
        _ops.Paste(ActiveDocument, pixels, newLayer);
        SelectTool("move-pixels");
    }

    private async Task PasteAsImage()
    {
        if (await _clipboard.Get() is not { } pixels) return;
        var document = new Document(pixels.Width, pixels.Height);
        for (var y = 0; y < pixels.Height; y++) pixels.Row(y).CopyTo(document.Layers[0].Surface.Row(y));
        AddTab(document, null);
    }

    private async Task ImportLayer()
    {
        if (await _dialogs.PickOpen() is not { } path) return;
        var source = _ops.Load(path);
        _ops.Paste(ActiveDocument, _ops.Copy(source, merged: true), newLayer: true);
    }

    private async Task AskSize(string title, Action<Document, int, int> apply)
    {
        var document = ActiveDocument;
        if (await _dialogs.AskSize(title, document.Width, document.Height) is { } size)
            apply(document, size.Width, size.Height);
    }

    private Task ToggleVisibility()
    {
        var document = ActiveDocument;
        var layer = document.Layers[document.ActiveLayerIndex];
        _ops.SetLayer(document, document.ActiveLayerIndex, Properties(layer) with { Visible = !layer.Visible });
        return Task.CompletedTask;
    }

    private async Task EditLayer()
    {
        var document = ActiveDocument;
        var index = document.ActiveLayerIndex;
        if (await _dialogs.AskLayer(Properties(document.Layers[index])) is { } properties)
            _ops.SetLayer(document, index, properties);
    }

    private Task GoToLayer(int by)
    {
        var document = ActiveDocument;
        document.ActiveLayerIndex = Math.Clamp(document.ActiveLayerIndex + by, 0, document.Layers.Count - 1);
        return Task.CompletedTask;
    }
}
