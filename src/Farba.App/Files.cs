using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Farba.Core;
using Farba.IO;

namespace Farba.App;

public sealed partial class MainWindow
{
    private int _untitled;
    private bool _closeConfirmed;
    private bool _asking;
    private bool _busy;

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
        if (size is { } s && await Allowed(s.Width, s.Height)) AddTab(Blank(s.Width, s.Height), null);
    }

    private async Task<bool> Allowed(int width, int height)
    {
        if (Document.IsValidSize(width, height)) return true;
        await _dialogs.ShowError(
            $"{width} × {height} is too large. An image can be up to {Document.MaxDimension} pixels on a side "
            + $"and {Document.MaxPixels / 1_000_000} million pixels in total.");
        return false;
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
            document = await Blocking(() => _backend.Load(path));
        }
        catch (Exception e)
        {
            await _dialogs.ShowError($"Could not open {System.IO.Path.GetFileName(path)}. {e.Message}");
            return;
        }
        Remember(AddTab(document, System.IO.Path.GetFullPath(path)));
    }

    /// <summary>Returns false if nothing was written.</summary>
    /// <param name="path">Null asks for one.</param>
    /// <param name="suggested">The name the picker starts with.</param>
    /// <param name="offer">Whether to offer another format after a save that left something out.</param>
    private async Task<bool> TrySave(ImageTab tab, string? path, string? suggested = null, bool offer = true)
    {
        suggested ??= SuggestedName(tab);
        var asked = false;
        while (true)
        {
            path ??= await _dialogs.PickSave(suggested);
            if (path is null) return false;

            var extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
            // Once someone has agreed to flatten into a file, Ctrl+S does not ask again.
            if (tab.Document.Layers.Count == 1 || Farba.IO.ImageFile.IsLayered(extension) || tab.Loss?.Path == path) break;
            var choice = await _dialogs.AskFlatten(System.IO.Path.GetFileName(path));
            if (choice == FlatChoice.Cancel) return false;
            asked = true;
            if (choice == FlatChoice.Flatten) break;
            suggested = System.IO.Path.GetFileNameWithoutExtension(path) + ".farba";
            path = null;
        }

        var options = path == tab.Path ? tab.SaveOptions : null;
        var kind = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (options is null && kind is ".jpg" or ".jpeg" or ".webp")
        {
            options = await _dialogs.AskSaveOptions(kind, new SaveOptions());
            if (options is null) return false;
        }
        options ??= new SaveOptions();

        SaveResult result;
        try
        {
            result = await Blocking(() => _backend.Save(tab.Document, path, options));
        }
        catch (Exception e)
        {
            await _dialogs.ShowError($"Could not save {System.IO.Path.GetFileName(path)}. {Reason(e, path)} "
                + "The picture is still open and not saved.");
            // A file that may not be written can still be saved somewhere else.
            return e is UnauthorizedAccessException && await TrySave(tab, null, offer: offer);
        }

        var told = tab.Loss?.Path == path;
        tab.Path = path;
        tab.SaveOptions = options;
        tab.Name = System.IO.Path.GetFileName(path);
        tab.Loss = result == SaveResult.Complete ? null : (result, path, tab.Step);
        if (result == SaveResult.Complete) tab.Unsaved = false;
        Remember(tab);

        if (result != SaveResult.Complete && offer && !asked && !told)
        {
            string[] formats = result == SaveResult.TransparencyLost && tab.Document.Layers.Count == 1
                ? [".png", ".farba"]
                : [".farba"];
            var message = $"{tab.Name} was written. {LossNote(tab)}";
            if (await _dialogs.OfferKeeping(message, formats) is { } format)
                await TrySave(tab, null, System.IO.Path.GetFileNameWithoutExtension(tab.Name) + format);
        }
        return true;
    }

    /// <summary>What the file lacks, if the picture has not changed since it was written.</summary>
    private static string? LossNote(ImageTab tab)
    {
        if (tab.Loss is not { } loss || !ReferenceEquals(loss.Step, tab.Step)) return null;
        var file = System.IO.Path.GetFileName(loss.Path);
        return loss.Result == SaveResult.LayersLost
            ? $"The layers are not in {file}."
            : $"The see-through areas are white in {file}.";
    }

    private static string Reason(Exception e, string path)
    {
        // ENOSPC and EDQUOT on Linux, then the two Windows codes for a full disk. The system's
        // text names our temporary file, which means nothing to the person saving.
        if (e is IOException { HResult: 28 or 122 or unchecked((int)0x80070070) or unchecked((int)0x80070027) })
            return $"There is not enough space in {System.IO.Path.GetDirectoryName(path)}. "
                + "Free some space there or save somewhere else.";
        return e.Message.TrimEnd('.') + ".";
    }

    /// <summary>A name whose format keeps what the picture holds, or what the last save dropped.</summary>
    private static string SuggestedName(ImageTab tab)
    {
        var plain = tab.Document.Layers is [{ Visible: true, Opacity: 255, BlendMode: BlendMode.Normal }];
        var keeps = plain && tab.Loss?.Result != SaveResult.LayersLost ? ".png" : ".farba";
        return System.IO.Path.GetFileNameWithoutExtension(tab.Name) + keeps;
    }

    /// <summary>
    /// Takes no input while a file is read or written, so the document can't change under
    /// the writer. The window keeps repainting.
    /// </summary>
    private async Task<T> Blocking<T>(Func<Task<T>> work)
    {
        _busy = true;
        Cursor = new Cursor(StandardCursorType.Wait);
        ((Control)Content!).IsEnabled = false;
        try
        {
            return await work();
        }
        finally
        {
            _busy = false;
            Cursor = Cursor.Default;
            ((Control)Content!).IsEnabled = true;
        }
    }

    private Task Save(ImageTab tab) => TrySave(tab, tab.Path);

    private async Task SaveAs(ImageTab tab)
    {
        if (await _dialogs.PickSave(tab.Path is null ? SuggestedName(tab) : tab.Name) is { } path)
            await TrySave(tab, path);
    }

    private async Task SaveAll()
    {
        foreach (var tab in _tabs.Where(t => t.IsDirty).ToList())
        {
            Show(tab);
            if (!await TrySave(tab, tab.Path)) return;
        }
    }

    /// <summary>Returns true if the tab's work is saved or the user chose to drop it.</summary>
    private async Task<bool> MayClose(ImageTab tab)
    {
        // Asks again after a save that left something out, so nothing is dropped unsaid.
        while (tab.IsDirty)
        {
            Show(tab);
            var note = LossNote(tab);
            switch (await _dialogs.AskUnsaved(tab.Name, note))
            {
                case CloseChoice.Discard:
                    return true;
                case CloseChoice.Cancel:
                    return false;
            }
            var saved = note is null
                ? await TrySave(tab, tab.Path, offer: false)
                : await TrySave(tab, null, SuggestedName(tab), offer: false);
            if (!saved) return false;
        }
        return true;
    }

    private async Task CloseTab(ImageTab tab)
    {
        if (_asking || !_tabs.Contains(tab)) return;
        // A live edit counts as unsaved work only once it is committed.
        Canvas.FinishEdit();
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
        var document = ActiveDocument;
        if (await Fit(document, pixels.Width, pixels.Height) is not { } grown) return;
        // A picture the canvas was enlarged for starts at its corner, so that all of it shows.
        var (x, y) = grown ? (0, 0) : PasteCorner();
        if (newLayer) document.AddLayer($"Layer {document.Layers.Count + 1}", pixels, x, y);
        else document.Paste(pixels, x, y);
        SelectTool("move-pixels");
    }

    private async Task PasteAsImage()
    {
        if (await _clipboard.Get() is not { } pixels) return;
        AddTab(new Document(pixels.Width, pixels.Height, [new Layer("Background", pixels)]), null).Unsaved = true;
    }

    private async Task ImportLayer()
    {
        if (await _dialogs.PickOpen() is not { } path) return;
        var source = await Blocking(() => _backend.Load(path));
        var name = System.IO.Path.GetFileNameWithoutExtension(path);
        var document = ActiveDocument;
        if (await Fit(document, source.Width, source.Height) is null) return;
        document.AddLayer(name, source.CopySelection(merged: true), 0, 0);
    }

    /// <summary>
    /// Asks about the canvas when a picture is larger than it. Returns whether the canvas
    /// was enlarged, or null to add nothing.
    /// </summary>
    private async Task<bool?> Fit(Document document, int width, int height)
    {
        if (width <= document.Width && height <= document.Height) return false;
        var (w, h) = (Math.Max(width, document.Width), Math.Max(height, document.Height));
        var choice = await _dialogs.AskGrow(w, h);
        if (choice == GrowChoice.Keep) return false;
        if (choice == GrowChoice.Cancel || !await Allowed(w, h)) return null;
        await Busy(() => document.ResizeCanvas(w, h, Anchor.TopLeft, default));
        return true;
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
        if (await _dialogs.AskResize(document.Width, document.Height) is { } r && await Allowed(r.Width, r.Height))
            await Busy(() => document.Resize(r.Width, r.Height, r.Mode));
    }

    private async Task ResizeCanvas()
    {
        var document = ActiveDocument;
        if (await _dialogs.AskCanvas(document.Width, document.Height) is not { } c
            || !await Allowed(c.Width, c.Height)) return;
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
